"""Request and reply shapes (camelCase JSON, matching BackEnd/RoadNa.Web/Services/Ai/AiContracts.cs)."""
from typing import Any, Literal

from pydantic import BaseModel, ConfigDict, Field, model_validator
from pydantic.alias_generators import to_camel


class Camel(BaseModel):
    model_config = ConfigDict(alias_generator=to_camel, populate_by_name=True)


# ---------- /analyze-report ----------
class Category(Camel):
    id: int
    name: str = Field(max_length=200)
    keywords: str | None = Field(default="", max_length=2000)


class AnalyzeReportRequest(Camel):
    title: str = Field(min_length=1, max_length=300)
    description: str = Field(default="", max_length=5000)
    flags: list[str] = Field(default_factory=list, max_length=10)
    categories: list[Category] = Field(default_factory=list, max_length=100)


class AnalyzeReportReply(Camel):
    category_id: int | None
    priority: Literal["low", "medium", "high", "critical"]
    summary: str = Field(max_length=200)


# ---------- /check-report (the photos and words of a new report, for the card of the reviewer; no name, phone number or place) ----------
class CheckReportRequest(AnalyzeReportRequest):
    category_id: int                                                 # what the resident chose, or what the words said at sending
    categories: list[Category] = Field(min_length=1, max_length=100)
    pictures: list[str] = Field(min_length=1, max_length=3)          # base64, up to 10 MB each before that


class CheckReportReply(Camel):
    shows: str
    match: Literal["agree", "partly", "different", "cannot_tell"]
    words: Literal["clear", "partly", "unclear"]
    quality: Literal["good", "too_dark", "too_blurred", "too_far"]
    danger: Literal["none", "small", "real", "life"]
    category_id: int
    priority: Literal["low", "medium", "high", "critical"]
    advice: Literal["accept", "photo", "look"]
    explanation: str
    confidence: int = Field(ge=0, le=100)
    model: str
    outside: bool                                                    # true when a model on the internet answered


# ---------- /summarize ----------
class DashboardFigures(Camel):
    to_review: int = 0
    waiting: int = 0
    in_progress: int = 0
    to_check: int = 0
    closed_last30_days: int = 0
    overdue_jobs: int = 0
    on_time_percent: float | None = None
    average_fix_hours: float | None = None
    teams_free: int = 0
    teams_busy: int = 0


class Department(Camel):
    department_id: int
    name: str = Field(max_length=200)
    year: int
    budget: float = Field(ge=0)
    spent: float = Field(ge=0)


class FinanceFigures(Camel):
    year: int
    departments: list[Department] = Field(max_length=200)


class SummarizeRequest(Camel):
    municipality_id: int = Field(ge=0)
    topic: Literal["dashboard", "finance"]
    figures: dict[str, Any]

    @model_validator(mode="after")
    def figures_match_topic(self):
        self.parsed_figures()   # raises a validation error (HTTP 422) when the numbers do not fit the topic
        return self

    def parsed_figures(self) -> DashboardFigures | FinanceFigures:
        model = DashboardFigures if self.topic == "dashboard" else FinanceFigures
        return model.model_validate(self.figures)


class TextReply(Camel):
    text: str


# ---------- /briefing (a city's daily analysis) ----------
SectionKey = Literal["operations", "deadlines", "places", "money", "community", "volunteers"]


class BriefingFact(Camel):
    id: str = Field(pattern=r"^[A-Z]\d{1,2}$")
    level: Literal["urgent", "watch", "good", "info"]
    text: str = Field(min_length=1, max_length=400)
    next: str | None = Field(default=None, max_length=200)   # the step the web app allows here, from the real status


class BriefingSection(Camel):
    key: SectionKey
    facts: list[BriefingFact] = Field(min_length=1, max_length=14)


class BriefingRequest(Camel):
    city: str = Field(min_length=1, max_length=120)
    date: str = Field(min_length=1, max_length=40)
    sections: list[BriefingSection] = Field(min_length=1, max_length=6)


class BriefingPart(Camel):
    headline: str
    analysis: str


class BriefingAction(Camel):
    title: str
    why: str
    urgency: Literal["today", "this_week", "this_month"]
    facts: list[str]


class BriefingReply(Camel):
    by_model: bool          # False = the model was off and the plain text was used
    model: str
    sections: dict[str, BriefingPart]
    actions: list[BriefingAction]


# ---------- /chat ----------
class ChatTurn(Camel):
    """An earlier question of the same chat with its answer."""
    question: str = Field(min_length=1, max_length=1000)
    answer: str = Field(max_length=4000)


class ChatList(Camel):
    """A list of today's records the web app can read. It decides which ones a role gets; the model only chooses one by its key."""
    key: str = Field(pattern=r"^[a-z_]{1,40}$")
    name: str = Field(max_length=80)
    about: str = Field(max_length=300)


class ChatRequest(Camel):
    municipality_id: int = Field(ge=0)
    role: str = Field(min_length=1, max_length=40)
    question: str = Field(min_length=1, max_length=1000)
    history: list[ChatTurn] = Field(default_factory=list, max_length=6)   # oldest first; empty for the first question
    lists: list[ChatList] = Field(default_factory=list, max_length=30)    # the live lists this person may ask the web app for
    records: str | None = Field(default=None, max_length=4000)            # the list the web app read after `use`: write the answer from it
    card: bool = False                                                     # the rows of `records` stand in a card under the answer


class ChatSource(Camel):
    """The part of a document an answer used. `number` is the [n] in the answer."""
    number: int
    title: str
    section: str
    passage: str
    document_id: int | None   # a document the web app manages
    file_name: str | None     # or a hand-made file of this service


class ChatUse(Camel):
    """No answer yet: the web app must read this list and ask again with `records`."""
    list: str
    report: str      # the number of a report, only for a list about one report
    question: str    # the words of the person; after a follow-up also the question it goes on from


class ChatReply(Camel):
    text: str
    sources: list[ChatSource] = []
    use: ChatUse | None = None
    looks_at_lists: bool = False    # this service knows the live lists; one that was started before they existed never says so


# ---------- /for-you (one sentence for each card on one person's dashboard) ----------
class ForYouCard(Camel):
    key: str = Field(min_length=1, max_length=40)
    title: str = Field(max_length=100)
    about: str = Field(max_length=200)


class ForYouRequest(Camel):
    role: str = Field(max_length=20)
    cards: list[ForYouCard] = Field(min_length=1, max_length=3)


class ForYouReply(Camel):
    sentences: dict[str, str]


# ---------- /fit-ad (do these skills and things help with an ad? no name, place, day or hour is ever sent) ----------
class FitAdItem(Camel):
    key: str = Field(pattern="^[a-z][0-9]{1,2}$")          # a neutral label, "a1"
    type: Literal["person", "thing"]
    words: str = Field(default="", max_length=400)         # empty: the person said nothing about skills


class FitAdRequest(Camel):
    kind: Literal["work", "resources"]
    title: str = Field(min_length=1, max_length=200)
    details: str | None = Field(default=None, max_length=600)
    items: list[FitAdItem] = Field(min_length=1, max_length=8)


class FitAdReply(Camel):
    fits: dict[str, str]
    model: str


# ---------- /check-name (could this be a person's name? only for the model on this computer) ----------
class CheckNameRequest(Camel):
    name: str = Field(min_length=1, max_length=120)


class CheckNameReply(Camel):
    is_name: bool


# ---------- /job-line (what is there at a job, one sentence for its crew; only for the model on this computer) ----------
class JobLineRequest(Camel):
    title: str = Field(min_length=1, max_length=300)
    description: str = Field(default="", max_length=5000)
    kind: str = Field(default="", max_length=120)
    shows: str = Field(min_length=1, max_length=600)   # what the AI already saw in the photos


class JobLineReply(Camel):
    line: str                                          # empty: nothing that can be used


# ---------- /check-thing (a thing a resident lends or gives; no name, no phone, no address is ever sent) ----------
class ReadVehicleRequest(Camel):
    vehicle: str | None = None   # base64, a photo of the vehicle
    plate: str | None = None     # base64, the photo of its plate


class ReadVehicleReply(Camel):
    vehicle: Literal["yes", "no", "unsure", "none"]   # none: no photo of the vehicle was sent
    kind: Literal["patch", "bucket", "compactor", "jetter", "van"] | None
    plate: str | None            # null when it cannot be read
    plate_asked: bool
    model: str


class CheckThingRequest(Camel):
    name: str = Field(min_length=1, max_length=80)
    type: Literal["vehicle", "tools", "materials", "equipment", "space", "other"]
    quantity: int = Field(ge=1, le=10_000)
    give: bool
    condition: Literal["new", "good", "used"] | None = None
    note: str | None = Field(default=None, max_length=300)
    explanation: str | None = Field(default=None, max_length=300)   # what the resident answered to an earlier check
    unit: str | None = Field(default=None, pattern="^[a-z_]{2,12}$")   # the unit the resident chose when the check asked
    pictures: list[str] = Field(min_length=1, max_length=3)          # base64, up to 10 MB each before that


class CheckThingReply(Camel):
    result: Literal["approved", "fix", "question", "refused"]
    problems: list[str]
    unit: str | None
    other_unit: str | None
    shows: str
    model: str
