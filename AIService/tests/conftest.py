import asyncio

import pytest
from fastapi.testclient import TestClient

from app.config import Settings
from app.llm import FakeLlmProvider
from app.main import create_app
from app.rag import DocumentStore, HashingEmbedder

KEY = "test-key"
HEADERS = {"X-Api-Key": KEY}

PRIORITY_GUIDE = "# Priority\n\nCritical means immediate danger to life, for example a sinkhole or an exposed live wire."
IRBID_TIMES = "# Times\n\nIn Irbid a critical report must have a crew on site within 4 hours."
AMMAN_TIMES = "# Times\n\nIn Amman a critical report must have a crew on site within 2 hours."
IRBID_BUDGET = "# Budget\n\nIn Irbid a transfer above 20,000 JOD needs the approval of the city council."


def make_store() -> DocumentStore:
    store = DocumentStore(HashingEmbedder())
    store.add_document(None, "priority.md", f"---\ntitle: Priority guide\nroles: all\n---\n{PRIORITY_GUIDE}")
    store.add_document(1, "times.md", f"---\ntitle: Response times Irbid\nroles: all\n---\n{IRBID_TIMES}")
    store.add_document(2, "times.md", f"---\ntitle: Response times Amman\nroles: all\n---\n{AMMAN_TIMES}")
    store.add_document(1, "budget.md", f"---\ntitle: Budget rules Irbid\nroles: manager, admin\n---\n{IRBID_BUDGET}")
    return store


class SlowProvider(FakeLlmProvider):
    async def complete(self, task, system, prompt, max_tokens=600):
        await asyncio.sleep(2)
        return "too late"


@pytest.fixture
def settings(tmp_path):
    # Its own empty data folder, so a test that pushes documents never writes into the real AIService/data/managed.
    return Settings(api_key=KEY, analyze_timeout_seconds=0.3, llm_timeout_seconds=0.5, data_dir=tmp_path / "data")


@pytest.fixture
def make_client(settings):
    """make_client(llm) -> TestClient that already sends the right X-Api-Key."""
    def build(llm=None, store=None, **setting_changes):
        from dataclasses import replace
        model = llm or FakeLlmProvider()
        app = create_app(replace(settings, **setting_changes), model, store or make_store(), local_llm=model)   # one model for both, as with Ollama
        return TestClient(app, headers=HEADERS)
    return build


@pytest.fixture
def llm():
    return FakeLlmProvider()


@pytest.fixture
def client(make_client, llm):
    return make_client(llm)
