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


# ---------- /chat ----------
class ChatRequest(Camel):
    municipality_id: int = Field(ge=0)
    role: str = Field(min_length=1, max_length=40)
    question: str = Field(min_length=3, max_length=1000)
