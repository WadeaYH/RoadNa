"""One sentence for each "For you" card: never a number, and never a failure when the model is off."""
import json

from app.llm import FakeLlmProvider, LlmError

from conftest import HEADERS, make_store

CARDS = [{"key": "late", "title": "Late jobs", "about": "open jobs whose deadline has passed"},
         {"key": "money", "title": "Left in the budgets", "about": "money the departments can still spend"}]


def ask(settings, reply, cards=CARDS, headers=HEADERS):
    from fastapi.testclient import TestClient

    from app.main import create_app
    model = FakeLlmProvider({"for-you": reply})
    client = TestClient(create_app(settings, llm=model, local_llm=model, store=make_store()))
    return client.post("/for-you", json={"role": "manager", "cards": cards}, headers=headers), model


def test_one_sentence_for_each_card(settings):
    reply, model = ask(settings, json.dumps({"late": "Start with the oldest job. Then the rest.", "money": "Check the department with the least left!"}))
    assert reply.json() == {"sentences": {"late": "Start with the oldest job.", "money": "Check the department with the least left."}}
    assert "open jobs whose deadline has passed" in model.calls[0][2]


def test_a_sentence_with_a_number_is_left_out(settings):
    for wrong in ("Look at the 3 oldest jobs.", "Five jobs are late.", "Half of it is spent.", "", "Look " * 40):
        reply, _ = ask(settings, json.dumps({"late": wrong, "money": "Check where it goes."}))
        assert reply.json() == {"sentences": {"money": "Check where it goes."}}, wrong


def test_the_model_is_off_or_answers_badly(settings):
    for bad in (LlmError("off"), "not json", "[]", json.dumps({"late": None, "other": "Look here."})):
        reply, _ = ask(settings, bad)
        assert reply.status_code == 200 and reply.json() == {"sentences": {}}


def test_it_needs_the_key_and_at_most_three_cards(settings):
    assert ask(settings, "{}", headers={})[0].status_code == 401
    assert ask(settings, "{}", cards=CARDS * 2)[0].status_code == 422
