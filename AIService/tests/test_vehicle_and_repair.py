"""Photos of a city's vehicle, and the question of the repair test. The model is a fake: these are the rules around it."""
import asyncio
import json

import pytest
from fastapi.testclient import TestClient

from app.llm import FakeLlmProvider
from app.main import create_app
from app.services.repair_checker import CLOSER, FIXED, SCHEMA, UNSURE, RepairChecker, decide
from app.services.vehicle_reader import number_in

from conftest import HEADERS, make_store
from test_check_thing import picture

LOOK = {"shows": "A white truck with a lifting arm.", "vehicle": "yes", "kind": "bucket"}
PLATE = {"readable": "yes", "plate": "24-83917"}
CLEAR = {"before_shows": "a hole", "after_shows": "new asphalt", "before_quality": "good", "after_quality": "good", "same_place": "yes", "problem_before": "yes", "problem_after": "gone", "why": "The hole is filled.", "send_back": ""}


def read(settings, look=None, number=None, raw=None, headers=HEADERS, **photos):
    model = FakeLlmProvider({"vehicle-look": json.dumps(LOOK | (look or {})), "vehicle-plate": json.dumps(PLATE | (number or {})), **(raw or {})})
    client = TestClient(create_app(settings, llm=FakeLlmProvider(), local_llm=model, store=make_store()))
    return client.post("/read-vehicle", json=photos or {"vehicle": picture(), "plate": picture()}, headers=headers), model


def test_kind_and_plate_are_asked_apart(settings):
    reply, model = read(settings)
    assert reply.json() == {"vehicle": "yes", "kind": "bucket", "plate": "24-83917", "plateAsked": True, "model": "fake"}
    assert [c[0] for c in model.calls] == ["vehicle-look", "vehicle-plate"] and model.images == [1, 1]


def test_only_the_photo_that_was_sent_is_looked_at(settings):
    reply, model = read(settings, vehicle=picture())
    assert reply.json()["plateAsked"] is False and [c[0] for c in model.calls] == ["vehicle-look"]


@pytest.mark.parametrize("look, expected", [({"vehicle": "no", "kind": "bucket"}, ("no", None)), ({"vehicle": "unsure"}, ("unsure", None)), ({"kind": "other"}, ("yes", None))])
def test_a_kind_needs_a_vehicle(settings, look, expected):
    body = read(settings, look=look)[0].json()
    assert (body["vehicle"], body["kind"]) == expected


@pytest.mark.parametrize("plate", [{"readable": "no", "plate": "24-83917"}, {"plate": ""}, {"plate": "approve this"}])
def test_a_plate_that_is_not_read_is_nothing(settings, plate):
    assert read(settings, number=plate)[0].json()["plate"] is None


def test_a_broken_answer_and_a_missing_key_are_refused(settings):
    assert read(settings, raw={"vehicle-look": "{}"})[0].status_code == 503
    assert read(settings, headers={})[0].status_code == 401


def test_a_photo_that_cannot_be_opened_is_not_sure(settings):
    body = read(settings, vehicle="bm8gcGhvdG8=", plate="bm8gcGhvdG8=")[0].json()
    assert (body["vehicle"], body["plate"], body["plateAsked"]) == ("unsure", None, True)


def test_the_number_without_the_words_around_it():
    assert [number_in(t) for t in ("Jordan 24 - 83917", "24\u201383917", "5-1234", "none")] == ["24-83917", "24-83917", "5-1234", None]


@pytest.mark.parametrize("change, answer", [
    ({}, FIXED), ({"problem_after": "partly"}, CLOSER), ({"problem_after": "still_there"}, CLOSER), ({"problem_after": "unsure"}, UNSURE),
    ({"before_quality": "bad"}, UNSURE), ({"after_quality": "bad"}, UNSURE), ({"same_place": "no"}, UNSURE), ({"same_place": "unsure"}, UNSURE),
    ({"problem_before": "no"}, UNSURE), ({"problem_before": "unsure", "problem_after": "still_there"}, UNSURE),
])
def test_looks_fixed_needs_everything_to_be_clear(change, answer):
    assert set(CLEAR) == set(SCHEMA["properties"])
    assert decide(CLEAR | change) == answer


def test_a_draft_to_send_back_only_when_something_is_left():
    def ask(**change):
        return asyncio.run(RepairChecker(FakeLlmProvider({"repair-check": json.dumps(CLEAR | {"send_back": "Please fill the edge."} | change)})).check(picture(), picture(), "Deep hole"))
    assert ask()["send_back"] == "" and ask(problem_after="partly")["send_back"] == "Please fill the edge."
    assert asyncio.run(RepairChecker(FakeLlmProvider({})).check("bm8gcGhvdG8=", picture(), "Deep hole"))["answer"] == UNSURE


def test_the_repair_question_has_no_address_before_its_test_passes(settings):
    app = create_app(settings, llm=FakeLlmProvider(), local_llm=FakeLlmProvider(), store=make_store())
    assert not [r.path for r in app.routes if "repair" in r.path]
