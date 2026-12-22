"""The daily analysis: the model may explain, but it may never invent a number, a step or a money detail outside Finance."""
import json

import pytest

from app.llm import LlmError

REQUEST = {
    "city": "Test City", "date": "22 December 2026",
    "sections": [
        {"key": "deadlines", "facts": [
            {"id": "D1", "level": "urgent", "text": "4 of 5 open jobs are past the deadline."},
            {"id": "D2", "level": "urgent", "text": "The latest job is RN-2026-0005, 11 days late.", "next": "Finish RN-2026-0005"}]},
        {"key": "money", "facts": [
            {"id": "M1", "level": "watch", "text": "Roads has used 82% of its 2026 budget: 41,000 JOD of 50,000 JOD.", "next": "Check what Roads still plans to spend"}]},
        {"key": "volunteers", "facts": [{"id": "V1", "level": "info", "text": "No volunteer ad is open."}]},
    ],
}


def draft(**changes):
    written = {
        "picture": "Late work.",
        "sections": {
            "deadlines": {"headline": "Most jobs are late", "analysis": "4 of 5 jobs passed their deadline. Residents wait longer than promised."},
            "money": {"headline": "Roads spends fast", "analysis": "Roads used 41,000 JOD of 50,000 JOD."},
            "volunteers": {"headline": "No ad is open", "analysis": "Nothing is open for volunteers."},
        },
        "actions": [{"fact": "D2", "why": "The street stays unsafe until it is done."}, {"fact": "M1", "why": "New spending could pass the budget."}],
    }
    for key, value in changes.items():
        if key in written["sections"]:
            written["sections"][key] = {**written["sections"][key], **value}
        else:
            written[key] = value
    return written


class Scripted:
    """Answers with the given drafts in order (the last one again and again) and never finds a sentence misleading unless told to."""
    model = "scripted"

    def __init__(self, *drafts, wrong=()):
        self.drafts, self.wrong, self.prompts, self.reviews = list(drafts), list(wrong), [], 0

    async def complete(self, task, system, prompt, max_tokens=600, schema=None):
        if task == "review":
            self.reviews += 1
            return json.dumps({"wrong": self.wrong.pop(0) if self.wrong else []})
        self.prompts.append(prompt)
        item = self.drafts.pop(0) if len(self.drafts) > 1 else self.drafts[0]
        if isinstance(item, Exception):
            raise item
        return item if isinstance(item, str) else json.dumps(item)


@pytest.fixture
def ask(settings):
    from fastapi.testclient import TestClient

    from app.llm import FakeLlmProvider
    from app.main import create_app
    from conftest import HEADERS, make_store

    def send(model, body=REQUEST, headers=HEADERS):
        app = create_app(settings, FakeLlmProvider(), make_store(), local_llm=model)
        return TestClient(app, headers=headers).post("/briefing", json=body)
    return send


def test_a_good_draft_is_used_as_it_is(ask):
    model = Scripted(draft())
    reply = ask(model).json()
    assert reply["byModel"] is True and reply["model"] == "scripted"
    assert reply["sections"]["deadlines"]["headline"] == "Most jobs are late"
    assert [(a["title"], a["urgency"]) for a in reply["actions"]] == [("Finish RN-2026-0005", "today"), ("Check what Roads still plans to spend", "this_week")]
    assert len(model.prompts) == 1


@pytest.mark.parametrize("sentence", ["There are 9 late jobs.", "Seven jobs are late.", "Half of the jobs are late.", "RN-2026-0099 is the worst case.", "The budget is the reason.", "Finish them before the next rain."])
def test_a_sentence_outside_the_facts_is_removed(ask, sentence):
    text = f"4 of 5 jobs passed their deadline. {sentence}"
    reply = ask(Scripted(draft(deadlines={"analysis": text}))).json()
    assert reply["sections"]["deadlines"]["analysis"] == "4 of 5 jobs passed their deadline."


def test_numbers_in_words_that_match_the_facts_are_kept(ask):
    text = "Four of five jobs passed their deadline."
    assert ask(Scripted(draft(deadlines={"analysis": text}))).json()["sections"]["deadlines"]["analysis"] == text


def test_a_faulty_draft_is_written_again_with_the_reason(ask):
    model = Scripted(draft(deadlines={"headline": "All 9 jobs are late"}), draft())
    assert ask(model).json()["sections"]["deadlines"]["headline"] == "Most jobs are late"
    assert "All 9 jobs are late" in model.prompts[1]


def test_a_misleading_sentence_found_by_the_second_check_is_removed(ask):
    wrong = [{"because": "volunteers are not mentioned", "sentence": 1}]
    model = Scripted(draft(), wrong=[wrong, wrong])
    assert ask(model).json()["sections"]["deadlines"]["headline"] == "Something here needs action"
    assert model.reviews == 2


def test_a_step_cannot_be_invented_and_an_urgent_one_is_never_left_out(ask):
    reply = ask(Scripted(draft(actions=[{"fact": "D1", "why": "x"}, {"fact": "Z9", "why": "x"}, {"fact": "M1", "why": "x"}, {"fact": "M1", "why": "y"}]))).json()
    assert [a["facts"] for a in reply["actions"]] == [["D2"], ["M1"]]


@pytest.mark.parametrize("answer", [LlmError("off"), "not json"])
def test_without_the_model_the_facts_speak_for_themselves(ask, answer):
    reply = ask(Scripted(answer)).json()
    assert reply["byModel"] is False
    assert reply["sections"]["volunteers"]["analysis"] == "No volunteer ad is open."
    assert [a["title"] for a in reply["actions"]] == ["Finish RN-2026-0005", "Check what Roads still plans to spend"]


def test_the_key_is_needed_and_the_input_is_checked(ask):
    assert ask(Scripted(draft()), headers={}).status_code == 401
    assert ask(Scripted(draft()), body={**REQUEST, "sections": [{"key": "secrets", "facts": []}]}).status_code == 422
