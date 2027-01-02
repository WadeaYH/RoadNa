"""Skills and things for an ad: one word for each label, only from the list, and nothing unreadable ever counts."""
import json

import pytest
from fastapi.testclient import TestClient

from app.llm import FakeLlmProvider, LlmError
from app.main import create_app
from app.services.fit_judge import ANSWERS, RULES, WORK

from conftest import HEADERS, make_store

AD = {"kind": "work", "title": "Plant 40 olive trees", "details": "Gloves and water", "items": [
    {"key": "a1", "type": "person", "words": "Gardener"}, {"key": "a2", "type": "person", "words": ""}, {"key": "a3", "type": "thing", "words": "Shovels (tools)"}]}
GOOD = {"a1_trade": "none", "a1": "helps", "a2": "no", "a3": "helps"}   # what the model says
FITS = {"a1": "helps", "a2": "anyone", "a3": "helps"}                  # what the web app gets


def ask(settings, answer=GOOD, headers=HEADERS, kinds=("planting",), **form):
    said = lambda a: a if isinstance(a, (str, Exception)) else json.dumps(a)
    model = FakeLlmProvider({"fit-ad-kinds": said({"kinds": list(kinds)} if isinstance(kinds, tuple) else kinds), "fit-ad": said({"work": kinds[0]} | answer if isinstance(answer, dict) and isinstance(kinds, tuple) and form.get("kind") != "resources" else answer)})
    client = TestClient(create_app(settings, llm=FakeLlmProvider(), local_llm=model, store=make_store()))
    return client.post("/fit-ad", json=AD | form, headers=headers), model


def test_every_label_gets_one_word_from_the_local_model(settings):
    reply, model = ask(settings)
    assert reply.json() == {"fits": FITS, "model": f"fake {RULES}"}
    assert [c[0] for c in model.calls] == ["fit-ad-kinds", "fit-ad"]
    assert json.loads(model.calls[0][2]) == {"title": "Plant 40 olive trees", "details": "Gloves and water", "asks_for": "work"}   # the job alone, so every question about one ad gets the same kind
    assert json.loads(model.calls[1][2]) == {"job": {"title": "Plant 40 olive trees", "details": "Gloves and water", "asks_for": "work"},
                                             "items": {"a1": {"skill": "Gardener"}, "a2": {"skill": "nothing said"}, "a3": {"thing": "Shovels (tools)"}}}


@pytest.mark.parametrize("answer", [
    {"a1_trade": "none", "a1": "helps", "a2": "no"}, FITS,   # a label or the trade is missing
    {k: v for k, v in GOOD.items() if k != "a1_trade"}, GOOD | {"a1_trade": "gardener"},   # no trade, or one of its own
    GOOD | {"a1": "perfect"}, GOOD | {"a3": "anyone"}, GOOD | {"a1": "check"}, GOOD | {"work": "cleaning"},     # a word of its own
    GOOD | {"a1": None}, ["helps"], "helps, all of them", LlmError("off"),
])
def test_an_answer_that_cannot_be_used_is_no_answer(settings, answer):
    assert ask(settings, answer)[0].status_code == 503


@pytest.mark.parametrize("kinds", [{"kinds": []}, {"kinds": ["magic"]}, {"kinds": "planting"}, {"kinds": [["planting"]]}, {}, ["planting"], "planting, I think", LlmError("off")])
def test_a_kind_of_work_that_cannot_be_used_is_no_answer(settings, kinds):
    assert ask(settings, kinds=kinds)[0].status_code == 503


def test_the_kind_of_work_counts_the_same_for_everybody(settings):
    unrelated = AD["items"] + [{"key": "a4", "type": "person", "words": "Teacher"}, {"key": "a5", "type": "thing", "words": "Chairs (equipment)"}]
    fits = lambda work: ask(settings, GOOD | {"a4_trade": "teaching", "a4": "no", "a5": "no"}, kinds=(work,), items=unrelated)[0].json()["fits"]
    assert fits("planting") == FITS | {"a4": "anyone", "a5": "no"}   # the teacher and the one who wrote nothing; a thing is never "anyone"
    assert fits("electricity_or_lights") == FITS | {"a1": "no", "a2": "no", "a4": "no", "a5": "no"}   # nobody has the trade; the shovels do not need one


def test_an_ad_for_things_has_no_anyone(settings):
    said = {k: v for k, v in GOOD.items() if k != "a1_trade"}
    reply, model = ask(settings, said, kind="resources")
    assert reply.json()["fits"]["a2"] == "no" and len(model.calls) == 1   # and nobody asks what kind of work it is


def test_who_wrote_nothing_never_helps(settings):
    assert ask(settings, GOOD | {"a2": "helps"})[0].json()["fits"]["a2"] == "anyone"
    assert ask(settings, GOOD | {"a2": "helps"}, kinds=("teaching",))[0].json()["fits"]["a2"] == "no"


def test_an_ad_for_things_has_its_own_question(settings):
    _, work = ask(settings)
    _, things = ask(settings, kind="resources")
    assert work.calls[1][1] != things.calls[0][1]
    assert json.loads(things.calls[0][2])["items"]["a1"] == {"says": "Gardener"}


def test_for_trained_work_only_the_same_trade_helps(settings):
    line = "only that same trade \"helps\". A ladder, a tool, a truck or friends do not make somebody trained"
    assert line in ask(settings)[1].calls[1][1]
    assert line not in ask(settings, kind="resources")[1].calls[0][1]   # an ad for a ladder does want the ladder


@pytest.mark.parametrize("work, trade, said, answer", [
    ("electricity_or_lights", "electricity_or_lights", "helps", "check"),
    ("electricity_or_lights", "electricity_or_lights", "no", "check"),   # the trade decides
    ("electricity_or_lights", "none", "helps", "no"),                    # "I am not an electrician, but I have a ladder"
    ("building_or_roof", "electricity_or_lights", "helps", "no"),        # trained, but in something else
    ("repairing", "machines_or_cars", "helps", "check"), ("repairing", "machines_or_cars", "no", "no"), ("repairing", "none", "helps", "no"),
    ("painting", "none", "helps", "helps"), ("painting", "plumbing", "no", "anyone"),   # work for everybody asks for no trade
])
def test_the_code_compares_the_trade_with_the_work(settings, work, trade, said, answer):
    assert ask(settings, GOOD | {"a1_trade": trade, "a1": said}, kinds=(work,))[0].json()["fits"]["a1"] == answer


@pytest.mark.parametrize("work", [kind for kind, trained in WORK.items() if trained])
def test_work_for_trained_people_never_gets_a_plain_yes(settings, work):
    for trade in [kind for kind, trained in WORK.items() if trained] + ["none"]:
        for said in ("helps", "no"):
            for kinds in ((work,), ("planting", work), (work, "painting")):
                fits = ask(settings, GOOD | {"a1_trade": trade, "a1": said, "a2": "helps"}, kinds=kinds)[0].json()["fits"]
                assert fits["a1"] in ("check", "no") and fits["a2"] == "no", (trade, said, kinds)
                assert fits["a3"] == "helps"   # the shovels need no training


def test_a_job_with_two_parts_is_looked_at_by_the_manager(settings):
    both = ("planting", "electricity_or_lights")   # "Plant trees and repair the garden lamps"
    assert ask(settings, kinds=both)[0].json()["fits"]["a1"] == "check"   # the gardener helps with the trees
    assert ask(settings, GOOD | {"a1": "no"}, kinds=both)[0].json()["fits"]["a1"] == "no"
    assert ask(settings, GOOD | {"a1": "no", "a1_trade": "electricity_or_lights"}, kinds=both)[0].json()["fits"]["a1"] == "check"


def test_only_the_labels_we_asked_for_come_back(settings):
    assert ask(settings, GOOD | {"z9": "helps"})[0].json()["fits"] == FITS


def test_bad_forms_and_the_key(settings):
    assert ask(settings, headers={})[0].status_code == 401
    item = AD["items"][0]
    for wrong in ({"items": []}, {"items": [item] * 9}, {"kind": "money"}, {"title": ""}, {"items": [item | {"key": "Lina Odeh"}]}, {"items": [item | {"type": "vehicle"}]}, {"items": [item | {"words": "x" * 401}]}):
        assert ask(settings, **wrong)[0].status_code == 422, wrong


def test_the_words_are_the_ones_the_web_app_knows():
    from pathlib import Path
    text = (Path(__file__).resolve().parents[2] / "BackEnd/RoadNa.Web/Infrastructure/Statuses.Values.cs").read_text(encoding="utf-8")
    block = text[text.index("class VolunteerFit\n"):]
    assert [f'"{a}"' for a in ANSWERS if f'"{a}"' not in block[:block.index("\n    }")]] == []


def test_the_web_app_knows_the_rules_of_these_answers():
    from pathlib import Path
    text = (Path(__file__).resolve().parents[2] / "BackEnd/RoadNa.Web/Services/Volunteers/FitWords.cs").read_text(encoding="utf-8")
    assert f'Rules = " {RULES}"' in text   # another word here and there would refuse every answer
