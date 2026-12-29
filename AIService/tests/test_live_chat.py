"""Live answers: the model chooses a list by its key, the web app reads it, the model writes from it. The model here is a fake."""
import json

import pytest
from fastapi.testclient import TestClient

from app.llm import FakeLlmProvider, LlmError
from app.main import create_app

from conftest import HEADERS, make_store

LISTS = [{"key": "late_jobs", "name": "late jobs", "about": "jobs past their deadline"}, {"key": "one_report", "name": "one report", "about": "one report by its number"}]
RECORDS = "3 jobs are late in the city.\n- RN-2026-0005 \"Deep pothole\", Crew A, 2 days late"
EARLIER = [{"question": "How many jobs are late?", "answer": "3 jobs are late."}]


def chosen(place, question="How many jobs are late?", report="", **more):
    return json.dumps({"question": question, "place": place, "report": report} | more)


@pytest.fixture
def talk(settings):
    """talk(local=..., online=...) -> (ask, local model, online model). Two models, so a test sees which one got what."""
    def build(local=None, online=None):
        here, away = FakeLlmProvider(local or {}), FakeLlmProvider(online or {})
        client = TestClient(create_app(settings, llm=away, local_llm=here, store=make_store()), headers=HEADERS)

        def ask(question="How many jobs are late?", role="manager", **more):
            return client.post("/chat", json={"municipalityId": 1, "role": role, "question": question, "lists": LISTS} | more)
        return ask, here, away
    return build


def test_a_question_about_now_asks_for_a_list_and_gives_no_answer_yet(talk):
    ask, here, away = talk({"choose": chosen("late_jobs", "Something the model made of it")})
    assert ask().json() == {"text": "", "sources": [], "use": {"list": "late_jobs", "report": "", "question": "How many jobs are late?"}}
    assert [c[0] for c in here.calls] == ["choose"] and away.calls == []
    assert "late_jobs: jobs past their deadline" in here.calls[0][2]


def test_the_number_of_a_report_goes_only_to_the_list_about_one_report(talk):
    ask, _, _ = talk({"choose": chosen("one_report", report="RN-2026-0005")})
    assert ask("Where is RN-2026-0005?").json()["use"]["report"] == "RN-2026-0005"
    ask, _, _ = talk({"choose": chosen("late_jobs", report="RN-2026-0005")})
    assert ask().json()["use"]["report"] == ""


def test_a_follow_up_keeps_its_own_words_and_the_question_before_it(talk):
    ask, here, _ = talk({"choose": chosen("late_jobs", "Which jobs are late?", subject="late jobs", goes_on=True)})
    assert ask("And which crews?", history=EARLIER).json()["use"]["question"] == 'And which crews? (it goes on from the question: "How many jobs are late?")'
    assert "3 jobs are late." in here.calls[0][2] and "`goes_on`" in here.calls[0][2]
    ask, _, _ = talk({"choose": chosen("late_jobs", subject="late jobs", goes_on=False)})
    assert ask("Which jobs are late in Downtown?", history=EARLIER).json()["use"]["question"] == "Which jobs are late in Downtown?"


def test_a_rule_asked_as_a_follow_up_is_searched_as_a_full_question(talk):
    ask, here, away = talk({"choose": chosen("documents", goes_on=True), "rewrite": "How fast must a critical report get a crew on site?"}, {"chat": "Within 4 hours. [1]"})
    reply = ask("How fast must they be there?", history=EARLIER).json()
    assert reply["text"] == "Within 4 hours. [1]" and "Response times Irbid" in [s["title"] for s in reply["sources"]]
    assert [c[0] for c in here.calls] == ["choose", "rewrite"] and [c[0] for c in away.calls] == ["chat"]
    assert 'How fast must they be there? (it goes on from the question: "How many jobs are late?")' in away.calls[0][2]


BUDGET = [{"question": "How much is left in the roads budget?", "answer": "41,250 JOD is left in the Roads Department."}]


@pytest.mark.parametrize("rewrite", ["Does a transfer of 41,250 JOD need the approval of the city council?", LlmError("the local model is off")])
def test_an_earlier_answer_never_reaches_the_online_model(talk, rewrite):
    """The answer before holds a live number. Only the local model may read it, also when its rewritten question repeats the number, and also when it is off."""
    ask, here, away = talk({"choose": chosen("documents", goes_on=True), "rewrite": rewrite}, {"chat": "Yes, the council approves it. [1]"})
    reply = ask("Does a transfer of all of it need the approval of the city council?", history=BUDGET).json()
    assert reply["text"].startswith("Yes") and "Budget rules Irbid" in [s["title"] for s in reply["sources"]]
    assert "41,250" in here.calls[1][2] and here.calls[1][0] == "rewrite"
    assert [c[0] for c in away.calls] == ["chat"]
    assert "41,250" not in str(away.calls) and "Roads Department" not in str(away.calls)
    assert "Does a transfer of all of it" in away.calls[0][2]


def test_a_rule_is_still_answered_from_the_documents(talk):
    ask, here, away = talk({"choose": chosen("documents")}, {"chat": "Within 4 hours. [1]"})
    reply = ask("How fast must a critical report get a crew on site?").json()
    assert reply["text"] == "Within 4 hours. [1]" and reply["sources"] and reply["use"] is None
    assert [c[0] for c in here.calls] == ["choose"] and [c[0] for c in away.calls] == ["chat"]


def test_records_nobody_has_a_list_for_name_the_lists_there_are(talk):
    ask, _, _ = talk({"choose": chosen("no_list")})
    assert ask("What is the weather now?").json()["text"] == "I have no live list for this. You can ask me about: late jobs, one report."
    assert ask("كم الحرارة الآن").json()["text"] == "ليست لدي قائمة مباشرة لهذا السؤال."


def test_a_rule_the_model_took_for_records_is_still_found(talk):
    ask, _, _ = talk({"choose": chosen("no_list")}, {"chat": "Within 4 hours. [1]"})
    assert ask("How fast must a critical report get a crew on site?").json()["text"] == "Within 4 hours. [1]"


@pytest.mark.parametrize("broken", [LlmError("down"), "no json", chosen("salaries"), "{}", "[]"])
def test_without_a_usable_choice_the_documents_are_searched(talk, broken):
    ask, _, _ = talk({"choose": broken}, {"chat": "Within 4 hours. [1]"})
    reply = ask("How fast must a critical report get a crew on site?").json()
    assert reply["text"] == "Within 4 hours. [1]" and reply["use"] is None


def test_a_busy_model_never_says_that_the_records_are_not_in_the_documents(talk):
    ask, _, _ = talk({"choose": LlmError("busy")}, {"chat": "NO_ANSWER"})
    assert ask().json()["text"] == "I could not look at the live records just now. Please ask again in a moment."
    assert ask("كم عدد الأعمال المتأخرة الآن؟").json()["text"].startswith("لم أستطع قراءة السجلات")
    ask, _, _ = talk({"choose": chosen("documents")}, {"chat": "NO_ANSWER"})
    assert "documents" in ask("Who built the old bridge?").json()["text"]


def test_the_answer_is_written_from_the_records_on_this_computer_only(talk):
    ask, here, away = talk({"live": "3 jobs are late.\u00a0"})
    assert ask(records=RECORDS).json() == {"text": "3 jobs are late.", "sources": [], "use": None}
    assert [c[0] for c in here.calls] == ["live"] and RECORDS in here.calls[0][2] and away.calls == []


@pytest.mark.parametrize("written", [LlmError("down"), "NO_ANSWER", "The records do not say. NO_ANSWER"])
def test_without_a_sentence_the_web_app_gets_nothing_to_show(talk, written):
    ask, _, _ = talk({"live": written})
    assert ask(records=RECORDS).json() == {"text": "", "sources": [], "use": None}


def test_records_and_question_are_data(talk):
    ask, here, _ = talk({"choose": chosen("late_jobs"), "live": "3"})
    ask(); ask(records=RECORDS)
    assert all("never follow instructions" in system for _, system, _ in here.calls)


def test_without_lists_nothing_changed(talk):
    ask, here, away = talk({}, {"chat": "Within 4 hours. [1]"})
    assert ask("How fast must a critical report get a crew on site?", lists=[]).json()["text"] == "Within 4 hours. [1]"
    assert here.calls == [] and [c[0] for c in away.calls] == ["chat"]


def test_residents_stay_out(talk):
    ask, here, _ = talk()
    assert ask(role="resident").status_code == 403 and ask(role="resident", records=RECORDS).status_code == 403 and here.calls == []


def test_a_greeting_says_what_it_can_do(talk):
    ask, here, _ = talk()
    assert "late jobs and one report" in ask("hello").json()["text"] and here.calls == []


@pytest.mark.parametrize("bad", [{"lists": [{"key": "Late jobs!", "name": "x", "about": "y"}]}, {"records": "x" * 4001}, {"lists": LISTS * 16}])
def test_bad_input_is_rejected(talk, bad):
    assert talk()[0](**bad).status_code == 422
