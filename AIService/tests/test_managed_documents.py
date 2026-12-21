"""Documents the web app pushes (PUT/DELETE/sync/reload): filtered by city and role before scoring, kept on disk, hot reloaded."""
from dataclasses import replace

import pytest
from fastapi.testclient import TestClient

from app.llm import FakeLlmProvider
from app.main import create_app
from tests.conftest import HEADERS

TEXT = "# Pothole crews\n\nA night pothole crew in Zarqa must wear the green vest and carry two cones."
QUESTION = "What must the night pothole crew in Zarqa wear?"


def doc(title="Night crew rules", city=1, roles=("reviewer", "manager"), text=TEXT, version="1"):
    cities = [] if city is None else list(city) if isinstance(city, (list, tuple)) else [city]
    return {"title": title, "municipalityIds": cities, "roles": list(roles), "text": text, "version": version}


def ask(client, city=1, role="reviewer"):
    reply = client.post("/chat", json={"municipalityId": city, "role": role, "question": QUESTION})
    assert reply.status_code == 200
    return reply.json()["text"]


def test_a_pushed_document_answers_and_its_title_is_in_the_sources_line(client):
    assert client.put("/documents/7", json=doc()).status_code == 200
    answer = ask(client)
    assert "green vest" in answer
    assert "Night crew rules" in answer.split("Sources:")[1]


def test_other_city_and_wrong_role_never_see_it(client):
    client.put("/documents/7", json=doc(city=1, roles=["manager"]))
    assert "green vest" in ask(client, city=1, role="manager")
    assert "green vest" not in ask(client, city=2, role="manager")       # another city
    assert "green vest" not in ask(client, city=1, role="reviewer")      # a role that was not chosen
    assert "green vest" not in ask(client, city=0, role="admin")         # the super admin has no city: shared documents only


def test_a_document_for_all_cities_is_read_in_every_city(client):
    client.put("/documents/8", json=doc(city=None, roles=["reviewer"]))
    assert "green vest" in ask(client, city=1)
    assert "green vest" in ask(client, city=2)
    assert "green vest" in ask(client, city=0, role="reviewer")


def test_a_document_for_some_cities_is_read_only_in_those_cities(client):
    client.put("/documents/9", json=doc(city=[1, 3], roles=["reviewer"]))
    assert "green vest" in ask(client, city=1)
    assert "green vest" in ask(client, city=3)
    assert "green vest" not in ask(client, city=2)
    assert "green vest" not in ask(client, city=0)


def test_a_copy_saved_with_one_city_still_loads_as_that_city(settings, llm):
    folder = settings.data_dir / "managed"
    folder.mkdir(parents=True, exist_ok=True)
    old = {"id": 5, "title": "Night crew rules", "municipalityId": 1, "roles": ["reviewer"], "text": TEXT, "version": "1"}
    (folder / "5.json").write_text(__import__("json").dumps(old), encoding="utf-8")
    client = TestClient(create_app(settings, llm), headers=HEADERS)
    assert "green vest" in ask(client, city=1)
    assert "green vest" not in ask(client, city=2)


def test_deleting_or_blocking_means_the_ai_no_longer_has_it(client):
    client.put("/documents/7", json=doc())
    assert client.delete("/documents/7").status_code == 200
    assert "green vest" not in ask(client)
    assert client.delete("/documents/7").status_code == 404     # already gone


def test_putting_again_replaces_the_text_and_the_version(client):
    client.put("/documents/7", json=doc(version="1"))
    client.put("/documents/7", json=doc(text="# Pothole crews\n\nThe night crew in Zarqa now wears a blue helmet.", version="2"))
    answer = ask(client)
    assert "green vest" not in answer and "blue helmet" in answer
    assert client.get("/documents").json() == [{"id": 7, "title": "Night crew rules", "version": "2"}]


def test_sync_makes_the_service_hold_exactly_the_sent_documents(client, settings):
    client.put("/documents/1", json=doc(title="Old one"))
    body = {"documents": [{**doc(title="New two"), "id": 2}]}
    assert client.post("/documents/sync", json=body).status_code == 200
    assert [d["id"] for d in client.get("/documents").json()] == [2]
    assert not (settings.data_dir / "managed" / "1.json").exists()
    assert (settings.data_dir / "managed" / "2.json").exists()
    assert client.post("/documents/sync", json={"documents": []}).status_code == 200
    assert client.get("/documents").json() == []
    assert "green vest" not in ask(client)


def test_sync_with_the_same_id_twice_is_refused(client):
    body = {"documents": [{**doc(), "id": 3}, {**doc(), "id": 3}]}
    assert client.post("/documents/sync", json=body).status_code == 422


def test_documents_survive_a_restart(settings, llm):
    first = TestClient(create_app(settings, llm), headers=HEADERS)     # no store given: loads data_dir like production
    first.put("/documents/7", json=doc())
    second = TestClient(create_app(settings, FakeLlmProvider()), headers=HEADERS)   # a new process
    assert [d["id"] for d in second.get("/documents").json()] == [7]
    assert "green vest" in ask(second)


def test_hand_made_files_keep_working_next_to_managed_ones_and_reload_without_restart(settings, llm):
    shared = settings.data_dir / "shared"
    shared.mkdir(parents=True)
    (shared / "rule.md").write_text("---\ntitle: Hand rule\nroles: all\n---\n# Vests\n\nEvery night pothole crew must wear the green vest.", encoding="utf-8")
    client = TestClient(create_app(settings, llm), headers=HEADERS)
    assert "Hand rule" in ask(client)

    client.put("/documents/7", json=doc(title="Managed rule", text="# Cones\n\nThe night pothole crew in Zarqa carries two cones and a green vest."))
    (shared / "later.md").write_text("---\ntitle: Added later\nroles: all\n---\n# Torches\n\nThe night pothole crew in Zarqa carries a torch, a green vest and a whistle.", encoding="utf-8")
    assert "Added later" not in ask(client)                    # not seen until a reload
    assert client.post("/documents/reload").status_code == 200
    answer = ask(client)
    assert "Added later" in answer or "Managed rule" in answer
    assert [d["id"] for d in client.get("/documents").json()] == [7]    # the managed copy survived the reload


def test_the_managed_folder_is_not_mistaken_for_a_city(settings, llm, caplog):
    (settings.data_dir / "managed").mkdir(parents=True)
    TestClient(create_app(settings, llm), headers=HEADERS)
    assert "Skipping" not in caplog.text


@pytest.mark.parametrize("bad", [
    {**doc(), "roles": []},                       # nobody may read it
    {**doc(), "roles": ["resident"]},             # residents never use the chat
    {**doc(), "roles": ["wizard"]},
    {**doc(), "title": ""},
    {**doc(), "text": ""},
    {**doc(), "municipalityIds": [0]},
    {**doc(), "municipalityIds": [-2, 1]},
])
def test_bad_documents_are_refused(client, bad):
    assert client.put("/documents/7", json=bad).status_code == 422


def test_every_document_endpoint_checks_the_key(settings, llm):
    anonymous = TestClient(create_app(settings, llm))
    assert anonymous.get("/documents").status_code == 401
    assert anonymous.put("/documents/1", json=doc()).status_code == 401
    assert anonymous.delete("/documents/1").status_code == 401
    assert anonymous.post("/documents/sync", json={"documents": []}).status_code == 401
    assert anonymous.post("/documents/reload").status_code == 401
