from pathlib import Path

import pytest
from fastapi.testclient import TestClient

from app.config import Settings
from app.llm import FakeLlmProvider
from app.main import create_app
from app.rag import DocumentStore, HashingEmbedder
from tests.conftest import make_store

CHAT = {"municipalityId": 1, "role": "manager", "question": "How fast must a critical report get a crew?"}


def test_missing_or_wrong_key_is_refused(settings):
    client = TestClient(create_app(settings, FakeLlmProvider(), make_store()))
    assert client.post("/chat", json=CHAT).status_code == 401
    assert client.post("/chat", json=CHAT, headers={"X-Api-Key": "nope"}).status_code == 401
    assert client.post("/chat", json=CHAT, headers={"X-Api-Key": "test-key"}).status_code == 200


@pytest.mark.parametrize("path,payload", [
    ("/analyze-report", {"title": "x"}),
    ("/summarize", {"municipalityId": 1, "topic": "dashboard", "figures": {}}),
    ("/chat", CHAT),
])
def test_every_endpoint_checks_the_key(settings, path, payload):
    client = TestClient(create_app(settings, FakeLlmProvider(), make_store()))
    assert client.post(path, json=payload).status_code == 401


def test_health_needs_no_key(settings):
    client = TestClient(create_app(settings, FakeLlmProvider(), make_store()))
    reply = client.get("/health")
    assert reply.status_code == 200 and reply.json()["provider"] == "fake"


def test_empty_key_setting_means_open_for_local_development():
    client = TestClient(create_app(Settings(api_key=""), FakeLlmProvider(), make_store()))
    assert client.post("/chat", json=CHAT).status_code == 200


def test_embedder_is_deterministic_and_normalised():
    embedder = HashingEmbedder()
    a, b = embedder.embed_query("critical report crew"), embedder.embed_query("critical report crew")
    assert (a == b).all() and abs(float(sum(v * v for v in a)) - 1) < 1e-5
    assert sum(x * y for x, y in zip(a, embedder.embed_query("Critical reports"))) > 0.3     # same words, other form
    assert sum(x * y for x, y in zip(a, embedder.embed_query("pizza topping"))) < 0.05


def test_unknown_role_in_document_header_is_an_error():
    store = DocumentStore(HashingEmbedder())
    with pytest.raises(ValueError):
        store.add_document(1, "x.md", "---\nroles: wizard\n---\nText here for the store.")


def test_search_filters_before_scoring():
    store = make_store()
    hits = store.search(1, "reviewer", "approval of the city council transfer", 5, 0.0)
    assert all("budget" not in p.source for _, p in hits)
    hits = store.search(2, "manager", "response times critical", 5, 0.0)
    assert all(p.cities is None or p.cities == {2} for _, p in hits)


def test_the_real_data_folder_loads_and_answers():
    from app.config import SERVICE_ROOT
    store = DocumentStore(HashingEmbedder())
    store.load_folder(SERVICE_ROOT / "data")
    assert len(store) >= 8
    found = store.search(1, "reviewer", "How fast must a critical report get a crew on site?", 3, 0.1)
    assert found and "4 hours" in found[0][1].text
    assert not any(p.cities == {2} for _, p in found)
