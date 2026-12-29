"""The card of a new report. The model is a fake: these are the rules around it."""
import json

import httpx
import pytest
from fastapi.testclient import TestClient

from app.config import Settings
from app.llm import FakeLlmProvider, LlmError, make_photo_fallback
from app.llm.nvidia_provider import NvidiaProvider
from app.main import create_app
from app.services.report_checker import clean, confidence_of

from conftest import HEADERS, make_store
from test_check_thing import picture

LOOK = {"shows": "A deep hole in the lane beside the kerb.", "problem": "Pothole", "where": "outside", "danger": "real", "quality": "good"}
SAME = {"why": "The photo shows the hole the words describe.", "photos_and_words": "agree", "words": "clear", "kind": "Pothole", "urgency": "medium"}
CATEGORIES = [{"id": 4, "name": "Pothole", "keywords": "hole"}, {"id": 7, "name": "Street light", "keywords": "lamp"}]


def model_of(look=None, facts=None, raw=None):
    return FakeLlmProvider({"report-look": json.dumps(LOOK | (look or {})), "report-compare": json.dumps(SAME | (facts or {})), **(raw or {})})


def check(settings, look=None, facts=None, raw=None, headers=HEADERS, fallback=None, **body):
    model = model_of(look, facts, raw)
    client = TestClient(create_app(settings, llm=FakeLlmProvider(), local_llm=model, store=make_store(), photo_fallback=fallback))
    request = {"title": "Hole in the road", "description": "Cars go around it", "flags": [], "categoryId": 4, "categories": CATEGORIES, "pictures": [picture()]} | body
    return client.post("/check-report", json=request, headers=headers), model


def test_a_photo_that_fits(settings):
    reply, model = check(settings)
    assert reply.json() == {"shows": LOOK["shows"], "match": "agree", "words": "clear", "quality": "good", "danger": "real", "categoryId": 4, "priority": "high",
                            "advice": "accept", "explanation": SAME["why"], "confidence": 96, "model": "fake", "outside": False}
    assert [c[0] for c in model.calls] == ["report-look", "report-compare"] and model.images == [1, 0]
    # The photo is looked at without the words of the resident, so they cannot tell the model what to see.
    assert "Cars go around it" not in model.calls[0][1] + model.calls[0][2]


def test_every_photo_is_looked_at_alone(settings):
    reply, model = check(settings, pictures=[picture(), picture(), picture()])
    assert model.images == [1, 1, 1, 0] and reply.json()["shows"] == LOOK["shows"]
    assert check(settings, pictures=[picture()] * 4)[0].status_code == 422


@pytest.mark.parametrize("look, facts, advice", [
    ({}, {"photos_and_words": "different"}, "look"), ({"where": "inside"}, {}, "look"), ({}, {"photos_and_words": "cannot_tell"}, "photo"),
    ({"quality": "too_dark"}, {}, "photo"), ({"quality": "too_dark"}, {"photos_and_words": "different"}, "photo"), ({}, {"photos_and_words": "partly"}, "accept"),
    ({}, {"photos_and_words": "different", "words": "unclear"}, "accept"), ({"problem": "no problem"}, {"photos_and_words": "different", "words": "unclear"}, "look"), ({}, {"words": "unclear"}, "accept")])
def test_the_advice_follows_the_facts(settings, look, facts, advice):
    body = check(settings, look=look, facts=facts)[0].json()
    assert body["advice"] == advice and (advice == "accept" or body["confidence"] < 75)


@pytest.mark.parametrize("danger, said, match, title, flags, expected", [
    ("none", "low", "agree", "A small crack", [], "low"),
    ("life", "low", "agree", "A small crack", [], "critical"),
    ("life", "low", "different", "A small crack", [], "low"),            # the danger is in a photo of something else
    ("none", "critical", "agree", "A small crack", [], "high"),          # the model alone cannot call out an emergency
    ("none", "low", "agree", "A small crack", ["school"], "high"),
    ("none", "low", "agree", "Gas leak in the street", [], "critical")])
def test_the_urgency_is_the_highest_that_has_a_reason(settings, danger, said, match, title, flags, expected):
    body = check(settings, look={"danger": danger}, facts={"urgency": said, "photos_and_words": match}, title=title, description="It is there", flags=flags)[0].json()
    assert body["priority"] == expected


def test_another_kind_needs_a_photo_that_fits(settings):
    other = {"kind": "Street light"}
    assert check(settings, facts=other)[0].json()["categoryId"] == 7
    assert check(settings, facts=other | {"photos_and_words": "different"})[0].json()["categoryId"] == 4
    assert check(settings, facts={"kind": "another problem"})[0].json()["categoryId"] == 4


@pytest.mark.parametrize("raw", [{"report-look": "{}"}, {"report-compare": "no"}, {"report-look": LlmError("off")}, {"report-look": json.dumps(LOOK | {"shows": "\u5757"})}])
def test_an_answer_that_cannot_be_used_is_no_card(settings, raw):
    assert check(settings, raw=raw)[0].status_code == 503


def test_key_and_photos_are_needed(settings):
    assert check(settings, headers={})[0].status_code == 401
    assert check(settings, pictures=[])[0].status_code == 422
    assert check(settings, pictures=["bm8gcGhvdG8="])[0].status_code == 503


def test_the_outside_model_is_only_asked_after_the_local_one_failed(settings):
    outside = model_of()
    assert check(settings, fallback=outside)[0].json()["outside"] is False and not outside.calls
    assert check(settings, raw={"report-look": LlmError("off")}, fallback=outside)[0].json()["outside"] is True


def test_the_outside_model_is_off_until_he_turns_it_on():
    assert make_photo_fallback(Settings(nvidia_api_key="k")) is None
    assert make_photo_fallback(Settings(photo_fallback="nvidia")) is None      # no key
    assert isinstance(make_photo_fallback(Settings(photo_fallback="nvidia", nvidia_api_key="k")), NvidiaProvider)
    with pytest.raises(ValueError):
        make_photo_fallback(Settings(photo_fallback="other"))


async def test_nvidia_gets_the_photo_and_the_shape():
    seen = {}

    def handler(request):
        seen.update(json.loads(request.read()))
        return httpx.Response(200, json={"choices": [{"message": {"content": "```json\n{\"a\": \"b\"}\n```"}}]})

    nvidia = NvidiaProvider("k", "some/model", client=httpx.AsyncClient(transport=httpx.MockTransport(handler)))
    assert await nvidia.complete("report-look", "s", "p", schema={"type": "object"}, images=[b"jpg"]) == '{"a": "b"}'
    text, image = seen["messages"][1]["content"]
    assert text["text"] == "p" and image["image_url"]["url"].startswith("data:image/jpeg;base64,") and seen["chat_template_kwargs"] == {"enable_thinking": False}


def test_confidence_is_worked_out():
    assert confidence_of("agree", "clear", "good", True, False) == 96
    assert confidence_of("different", "clear", "good", True, False) == 45
    assert confidence_of("different", "clear", "good", True, True) == 22
    assert confidence_of("cannot_tell", "unclear", "too_dark", False, False) < 25


@pytest.mark.parametrize("text, expected", [
    ("A hole in the road", "A hole in the road."), ("A hole. There are no ob\u5757", "A hole."), ("\u062d\u0641\u0631\u0629 \u0643\u0628\u064a\u0631\u0629.", "\u062d\u0641\u0631\u0629 \u0643\u0628\u064a\u0631\u0629."),
    ("A car with 24-83917 stands there. Call 079 555 1234.", "A car with a number stands there. Call a number."), ("A hole \u2014 deep.", "A hole, deep."), ("One. " + "x" * 300, "One."),
    ("A bin, not a lamp. photos_and_words: 'different', words: 'clear'}. It is green.", "A bin, not a lamp. It is green.")])
def test_only_clean_sentences_reach_the_card(text, expected):
    assert clean(text, 200) == expected


def test_two_sentences_are_enough():
    assert clean("One. Two. Three. This is best.", 200, 2) == "One. Two."
