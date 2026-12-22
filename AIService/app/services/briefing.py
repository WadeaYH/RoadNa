"""A city's daily analysis: one model call writes every card, so cards on different pages can never disagree.

The web app sends facts it worked out from its database, some with the step that is possible next. The model (always the
local one) explains the facts and picks the steps that matter most; it cannot invent a step. Everything it writes is checked here: a sentence with a number or a report code that is not in the facts is
dropped, a second model call looks for claims the facts do not support, money stays in the money section, and a section
left empty gets a plain sentence made from its facts.
"""
import json
import logging
import re

from ..config import Settings
from ..llm import LlmError
from ..schemas import BriefingAction, BriefingFact, BriefingPart, BriefingReply, BriefingRequest
from .briefing_prompt import REVIEW_SCHEMA, REVIEW_SYSTEM, SYSTEM, build_prompt, reply_schema, review_prompt

log = logging.getLogger("roadna-ai")

MAX_TOKENS = 1800
DRAFTS = 2
URGENCY = {"urgent": "today", "watch": "this_week"}
RANK = {"urgent": 0, "watch": 1, "good": 2, "info": 3}

CODE = re.compile(r"\b[A-Z]{1,4}-\d{4}-\d{2,6}\b")
NUMBER = re.compile(r"\d[\d,]*(?:\.\d+)?")
PERIOD = re.compile(r"\bwithin (?:the next )?\d+ (?:hours?|days?|weeks?)\b", re.IGNORECASE)
MONEY = re.compile(r"\b(?:JOD|dinars?|budgets?|spen[dt]\w*|costs?|money|funds?|funding)\b", re.IGNORECASE)
FACT_ID = re.compile(r"\s*[\[(](?:[A-Z]\d{1,2})(?:,\s*[A-Z]\d{1,2})*[\])]")
WEATHER = re.compile(r"\b(?:rain\w*|storms?|snow\w*|weather|heatwaves?)\b", re.IGNORECASE)
SHARE = re.compile(r"\b(?:half|third|quarter|twice|double|doubled|triple)\b", re.IGNORECASE)
WORDS = {w: str(n) for n, w in enumerate(
    "two three four five six seven eight nine ten eleven twelve thirteen fourteen fifteen sixteen seventeen eighteen nineteen twenty".split(), 2)}
WORD_NUMBER = re.compile(r"\b(" + "|".join(sorted(WORDS, key=len, reverse=True)) + r")\b", re.IGNORECASE)
SENTENCE_END = re.compile(r"(?<=[.!?])\s+(?=[A-Z\"“])")


def _numbers(text: str) -> set[str]:
    found = set()
    text = WORD_NUMBER.sub(lambda m: WORDS[m.group(1).lower()], CODE.sub(" ", text))   # "five jobs" counts as 5
    for raw in NUMBER.findall(text):
        value = float(raw.replace(",", "") or 0)
        found.add(f"{value:g}" if value < 1e6 else str(value))
    return found


class Checker:
    """Knows every number and code the facts contain, and lets through only sentences that stay inside them."""

    def __init__(self, request: BriefingRequest):
        everything = " ".join(f.text for s in request.sections for f in s.facts) + f" {request.date} {request.city}"
        self._numbers = _numbers(everything)
        self._codes = set(CODE.findall(everything))
        self._claims = self._claims_in(everything)
        self.wrong: set[str] = set()      # sentences the second call found misleading
        self.dropped: list[str] = []

    @staticmethod
    def _claims_in(text: str) -> set[str]:
        """Words that say something the text needs a fact for: shares ("half") and the weather, which the city has no data on."""
        return {w.lower() for w in SHARE.findall(text) + WEATHER.findall(text)}

    def is_true(self, text: str) -> bool:
        if text in self.wrong or not self._claims_in(text) <= self._claims:
            return False
        return set(CODE.findall(text)) <= self._codes and _numbers(PERIOD.sub(" ", text)) <= self._numbers

    def clean(self, text: str, money_allowed: bool) -> str:
        kept = []
        for sentence in sentences_of(text):
            if self.is_true(sentence) and (money_allowed or not MONEY.search(sentence)):
                kept.append(sentence.replace("—", ",").replace("!", "."))
            else:
                self.dropped.append(sentence)
        return " ".join(kept)


def sentences_of(text: object) -> list[str]:
    return [s for s in SENTENCE_END.split(FACT_ID.sub("", " ".join(str(text or "").split()))) if s]


def plain_part(facts: list[BriefingFact]) -> BriefingPart:
    """The section without a model: its most important facts, as they are."""
    top = sorted(facts, key=lambda f: RANK[f.level])[:2]
    headline = {"urgent": "Something here needs action", "watch": "Keep an eye on this", "good": "This is going well", "info": "Where things stand"}
    return BriefingPart(headline=headline[top[0].level] if top else "Nothing to show yet", analysis=" ".join(f.text for f in top))


class BriefingWriter:
    def __init__(self, llm, settings: Settings):
        self._llm = llm
        self._settings = settings

    async def write(self, request: BriefingRequest) -> BriefingReply:
        best, prompt = None, build_prompt(request)
        for _ in range(DRAFTS):
            try:
                written = json.loads(await self._llm.complete("briefing", SYSTEM, prompt, MAX_TOKENS, schema=reply_schema(request)))
            except (LlmError, ValueError) as ex:
                log.warning("briefing for %s: no usable model answer (%s).", request.city, ex)
                break
            problems = await self._misleading(request, written)
            reply, dropped = self._checked(request, written, set(problems))
            if best is None or len(dropped) < best[0]:
                best = (len(dropped), reply)
            if not dropped:
                break
            # Removing a sentence can leave a hole, so the model writes it again and is told what was wrong.
            notes = "\n".join(f'- "{s}"' + (f" ({problems[s]})" if s in problems else " (a number, share or money detail that is not allowed there)") for s in dropped)
            prompt = f"{build_prompt(request)}\n\nYour last draft had these wrong sentences. Write the whole analysis again without these mistakes:\n{notes}"
        if best is not None:
            return best[1]
        return BriefingReply(by_model=False, model="", sections={s.key: plain_part(s.facts) for s in request.sections}, actions=self._actions(request, [], Checker(request)))

    async def _misleading(self, request: BriefingRequest, written: dict) -> dict[str, str]:
        """The second pair of eyes: the same model, asked only to find claims the facts do not support (sentence -> why)."""
        texts = [t for part in (written.get("sections") or {}).values() for t in (part.get("headline"), part.get("analysis"))]
        sentences = [s for t in texts for s in sentences_of(t)]
        if not sentences:
            return {}
        try:
            raw = await self._llm.complete("review", REVIEW_SYSTEM, review_prompt(request, sentences), 700, schema=REVIEW_SCHEMA)
            found = json.loads(raw).get("wrong") or []
        except (LlmError, ValueError, AttributeError) as ex:
            log.warning("briefing for %s: the second check did not run (%s).", request.city, ex)
            return {}
        return {sentences[item["sentence"] - 1]: str(item.get("because", ""))[:200] for item in found
                if isinstance(item.get("sentence"), int) and 0 < item["sentence"] <= len(sentences)}

    def _checked(self, request: BriefingRequest, written: dict, misleading: set[str]) -> tuple[BriefingReply, list[str]]:
        checker = Checker(request)
        checker.wrong = misleading
        sections, parts = {}, written.get("sections") or {}
        for section in request.sections:
            part, plain = parts.get(section.key) or {}, plain_part(section.facts)
            money = section.key == "money"
            headline = checker.clean(str(part.get("headline", "")), money).rstrip(".")
            draft = str(part.get("analysis", ""))
            analysis = checker.clean(draft, money)
            # The later sentences lean on the first one: without it they make no sense.
            if (first := sentences_of(draft)[:1]) and first[0] in checker.dropped:
                analysis = ""
            sections[section.key] = BriefingPart(headline=(headline or plain.headline)[:120], analysis=(analysis or plain.analysis)[:700])
        actions = self._actions(request, written.get("actions") or [], checker)
        if checker.dropped:
            log.info("briefing for %s: %d sentence(s) not backed by the facts: %s", request.city, len(checker.dropped), checker.dropped)
        return BriefingReply(by_model=True, model=self._llm.model, sections=sections, actions=actions), checker.dropped

    @staticmethod
    def _actions(request: BriefingRequest, written: list[dict], checker: Checker) -> list[BriefingAction]:
        facts = {f.id: (f, s.key) for s in request.sections for f in s.facts if f.next}
        chosen: dict[str, str] = {}
        for item in written:
            fact_id = item.get("fact")
            if fact_id in facts and fact_id not in chosen:
                chosen[fact_id] = checker.clean(str(item.get("why", "")), facts[fact_id][1] == "money")[:300]
        # An urgent step is never left out, also when the model forgot it or is switched off.
        for fact_id, (fact, _) in facts.items():
            if fact.level == "urgent" or (not written and fact.level == "watch"):
                chosen.setdefault(fact_id, "")
        actions = [BriefingAction(title=facts[i][0].next, why=why, urgency=URGENCY.get(facts[i][0].level, "this_month"), facts=[i])
                   for i, why in chosen.items()]
        order = ["today", "this_week", "this_month"]
        return sorted(actions, key=lambda a: order.index(a.urgency))
