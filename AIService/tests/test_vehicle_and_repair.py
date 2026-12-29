"""Photos of a city's vehicle, and the question of the repair test. The model is a fake: these are the rules around it."""
import asyncio
import base64
import io
import json

import pytest
from fastapi.testclient import TestClient
from PIL import Image

from app.llm import FakeLlmProvider
from app.main import create_app
from app.services.repair_checker import CLOSER, FIXED, MOST_LOOKS, SCHEMA, UNSURE, Photo, RepairChecker, choose, decide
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


class Street:
    """A model that knows the truth: which place each photo shows and how it looks there. It tells the photos apart by their colour."""
    name = model = "street"

    def __init__(self, **places):
        self.places, self.seen = places, []   # photo: (place, problem), problem: hole, partly, gone or dark

    async def complete(self, task, system, prompt, max_tokens, *, schema=None, images=None, **_):
        before, after = (min(self.places, key=lambda n: abs(COLOURS[n] - Image.open(io.BytesIO(i)).convert("L").getpixel((5, 5)))) for i in images)
        self.seen.append((before, after))
        (place, _), (other, now) = self.places[before], self.places[after]
        return json.dumps(CLEAR | {"same_place": "yes" if place == other else "no", "after_quality": "bad" if now == "dark" else "good",
                                   "problem_after": {"hole": "still_there", "dark": "unsure"}.get(now, now), "send_back": "Please fill the edge."})


NAMES = ["b1", "b2", "b3", "b4", "a1", "a2", "a3", "a4", "a5"]
COLOURS = {n: 20 + 25 * i for i, n in enumerate(NAMES)}


def flat(name):
    out = io.BytesIO(); Image.new("RGB", (40, 30), (COLOURS[name],) * 3).save(out, "PNG")
    return base64.b64encode(out.getvalue()).decode()


def job(before, after, sent_back=None, **places):
    """before and after: the photos in the order they were taken, 10 minutes apart. Answers what was said and the model."""
    street, taken = Street(**places), {n: 10 * (i + 1) for i, n in enumerate([*before, *after])}
    photos = lambda names: [Photo(NAMES.index(n), taken[n], flat(n)) for n in names]
    said = asyncio.run(RepairChecker(street).check(photos(before), photos(after), "Deep hole", None if sent_back is None else taken[sent_back] + 1))
    said["pair"] = tuple(NAMES[i] for i in (said["before"], said["after"])) if said["before"] is not None else None
    return said, street.seen


@pytest.mark.parametrize("now, answer, draft", [("gone", FIXED, ""), ("partly", CLOSER, "Please fill the edge."), ("hole", CLOSER, "Please fill the edge."), ("dark", UNSURE, "")])
def test_one_photo_before_and_one_after(now, answer, draft):
    said, seen = job(["b1"], ["a1"], b1=("street", "hole"), a1=("street", now))
    assert (said["answer"], said["send_back"], said["pair"], seen) == (answer, draft, ("b1", "a1"), [("b1", "a1")])


def test_an_old_bad_photo_of_a_job_that_was_sent_back_never_counts():
    said, seen = job(["b1"], ["a1", "a2"], sent_back="a1", b1=("street", "hole"), a1=("street", "hole"), a2=("street", "gone"))
    assert (said["answer"], said["pair"], said["left_out"], seen) == (FIXED, ("b1", "a2"), 0, [("b1", "a2")])
    # and an old good one does not help a new bad one
    assert job(["b1"], ["a1", "a2"], sent_back="a1", b1=("street", "hole"), a1=("street", "gone"), a2=("street", "partly"))[0]["answer"] == CLOSER
    # nothing new was sent: there is nothing to compare
    said, seen = job(["b1"], ["a1"], sent_back="a1", b1=("street", "hole"), a1=("street", "gone"))
    assert (said["answer"], seen) == (UNSURE, [])


def test_photos_in_another_order_find_their_own_place():
    places = dict(b1=("left", "hole"), b2=("right", "hole"))
    said, seen = job(["b1", "b2"], ["a1", "a2"], **places, a1=("right", "gone"), a2=("left", "gone"))
    assert said["answer"] == FIXED and seen[:2] == [("b1", "a1"), ("b2", "a2")] and set(seen[2:]) == {("b1", "a2"), ("b2", "a1")}
    said, _ = job(["b1", "b2"], ["a1", "a2"], **places, a1=("right", "partly"), a2=("left", "gone"))
    assert (said["answer"], said["pair"]) == (CLOSER, ("b2", "a1"))


def test_two_places_in_one_job_must_both_be_fixed():
    places = dict(b1=("left", "hole"), b2=("right", "hole"))
    assert job(["b1", "b2"], ["a1", "a2"], **places, a1=("left", "gone"), a2=("right", "gone"))[0]["answer"] == FIXED
    assert job(["b1", "b2"], ["a1", "a2"], **places, a1=("left", "gone"), a2=("right", "hole"))[0]["answer"] == CLOSER
    assert job(["b1", "b2"], ["a1", "a2"], **places, a1=("left", "gone"), a2=("right", "dark"))[0]["answer"] == UNSURE


def test_more_photos_before_than_after():
    # Both photos before show the same place from two sides: one photo after is enough.
    said, _ = job(["b1", "b2"], ["a1"], b1=("street", "hole"), b2=("street", "hole"), a1=("street", "gone"))
    assert said["answer"] == FIXED
    # The second place has no photo after the repair. Nobody knows how it is there.
    said, seen = job(["b1", "b2"], ["a1"], b1=("left", "hole"), b2=("right", "hole"), a1=("left", "gone"))
    assert (said["answer"], len(seen)) == (UNSURE, 2) and "no photo of the same place" in said["why"]


def test_a_photo_after_that_fits_nothing():
    assert job(["b1"], ["a1", "a2"], b1=("street", "hole"), a1=("street", "gone"), a2=("close", "gone"))[0]["answer"] == FIXED
    assert job(["b1"], ["a1", "a2"], b1=("street", "hole"), a1=("street", "gone"), a2=("corner", "hole"))[0]["answer"] == UNSURE
    assert job(["b1"], ["a1"], b1=("street", "hole"), a1=("corner", "gone"))[0]["answer"] == UNSURE


def test_never_more_than_three_of_each_and_what_it_did_not_see_is_never_fixed():
    here = {n: ("street", "hole" if n[0] == "b" else "gone") for n in NAMES}
    said, seen = job(["b1", "b2", "b3"], ["a1", "a2", "a3"], **here)
    assert (said["answer"], said["left_out"], len(seen)) == (FIXED, 0, 3)
    said, seen = job(["b1", "b2", "b3", "b4"], ["a1", "a2", "a3", "a4", "a5"], **here)
    assert (said["answer"], said["left_out"], said["why"]) == (UNSURE, 3, "It did not look at 3 photos.") and not {"b1", "a1", "a2"} & {n for pair in seen for n in pair}
    # a problem in one of the newest is still said
    assert job(["b1", "b2", "b3", "b4"], ["a1"], **here | {"a1": ("street", "partly")})[0]["answer"] == CLOSER


def test_never_more_than_six_looks():
    said, seen = job(["b1", "b2", "b3"], ["a1", "a2", "a3"], **{n: (n, "hole" if n[0] == "b" else "gone") for n in NAMES[:3] + NAMES[4:7]})
    assert (said["answer"], len(seen), len(set(seen))) == (UNSURE, MOST_LOOKS, MOST_LOOKS)


def test_a_photo_that_cannot_be_opened_is_a_photo_it_did_not_look_at():
    good, broken = Photo(1, 1, flat("b1")), Photo(2, 2, "bm8gcGhvdG8=")
    said = asyncio.run(RepairChecker(FakeLlmProvider({})).check([good], [broken], "Deep hole"))
    assert (said["answer"], said["left_out"], said["looks"]) == (UNSURE, 1, [])


def test_the_pairs_of_the_page_are_the_first_guess():
    photos = lambda *ids: [Photo(i, i, "") for i in ids]
    assert choose(photos(1, 2), photos(11, 12, 13), None)[2] == [(1, 11), (2, 12), (2, 13)]
    assert choose(photos(1), photos(11, 12), 11.5)[2:] == ([(1, 12)], 0)
    assert choose(photos(1, 2, 3, 4), photos(11), None)[2:] == ([(2, 11), (3, 11), (4, 11)], 1)


def test_the_repair_question_has_no_address_before_its_test_passes(settings):
    app = create_app(settings, llm=FakeLlmProvider(), local_llm=FakeLlmProvider(), store=make_store())
    assert not [r.path for r in app.routes if "repair" in r.path]
