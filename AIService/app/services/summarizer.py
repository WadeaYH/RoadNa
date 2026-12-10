"""Summary cards for the dashboard and the finance analysis: numbers in, a few plain sentences out.

The plain text is always built first from the numbers (so the numbers in the answer are right even when the model is off).
The model, when available, writes a more readable version of the same facts.
"""
import json

from ..config import Settings
from ..llm import LlmProvider
from ..schemas import DashboardFigures, FinanceFigures, SummarizeRequest, TextReply
from .ask import ask_model

MAX_TEXT = 700
NEAR_LIMIT = 0.8

SYSTEM = (
    "You write a short briefing for a municipal manager in Jordan. Use only the numbers given. "
    "Write 2 to 4 plain sentences (no lists, no headings) about the most important things: what needs attention first, "
    "then what is going well. Money is in Jordanian dinars (JOD). Do not invent figures or causes."
)


class Summarizer:
    def __init__(self, llm: LlmProvider, settings: Settings):
        self._llm = llm
        self._timeout = settings.llm_timeout_seconds

    async def summarize(self, request: SummarizeRequest) -> TextReply:
        figures = request.parsed_figures()
        plain = plain_dashboard(figures) if isinstance(figures, DashboardFigures) else plain_finance(figures)

        prompt = f"Topic: {request.topic}\nFigures (JSON):\n{json.dumps(figures.model_dump(by_alias=True), ensure_ascii=False)}"
        answer = await ask_model(self._llm, "summary", SYSTEM, prompt, 500, self._timeout)
        text = " ".join(answer.split()) if answer else ""
        return TextReply(text=text[:MAX_TEXT] if text else plain)


def plain_dashboard(f: DashboardFigures) -> str:
    parts = []
    if f.overdue_jobs:
        parts.append(f"{f.overdue_jobs} job{'s are' if f.overdue_jobs != 1 else ' is'} overdue and need attention first.")
    else:
        parts.append("No job is overdue.")
    parts.append(f"{f.to_review} reports wait for review and {f.waiting} wait for a free crew; {f.in_progress} are in progress and {f.to_check} wait for the supervisor's check.")
    parts.append(f"{f.teams_free} crews are free and {f.teams_busy} are busy.")
    if f.on_time_percent is not None:
        parts.append(f"{f.on_time_percent:g}% of the jobs checked in the last 30 days were on time, and {f.closed_last30_days} reports were closed.")
    return " ".join(parts)


def plain_finance(f: FinanceFigures) -> str:
    if not f.departments:
        return f"No budget is set for {f.year} yet."
    budget = sum(d.budget for d in f.departments)
    spent = sum(d.spent for d in f.departments)
    share = f"{100 * spent / budget:.0f}%" if budget else "n/a"
    parts = [f"{spent:,.0f} of {budget:,.0f} JOD ({share}) is spent in {f.year}."]

    over = [d.name for d in f.departments if d.budget > 0 and d.spent > d.budget]
    near = [d.name for d in f.departments if d.budget > 0 and NEAR_LIMIT <= d.spent / d.budget <= 1]
    if over:
        parts.append(f"Over budget: {', '.join(over)}.")
    if near:
        parts.append(f"Close to the limit (80% or more used): {', '.join(near)}.")
    if not over and not near:
        parts.append("No department has used 80% of its budget.")
    return " ".join(parts)
