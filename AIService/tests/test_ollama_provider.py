import asyncio
import json

import httpx
import pytest

from app.llm import LlmError
from app.llm.ollama_provider import OllamaProvider


def ask(handler, **kw):
    async def go():
        async with httpx.AsyncClient(transport=httpx.MockTransport(handler)) as client:
            return await OllamaProvider("qwen", client=client).complete("briefing", "system", "prompt", 50, **kw)
    return asyncio.run(go())


def test_it_asks_the_local_model_with_the_reply_shape():
    seen = {}

    def handler(request):
        seen.update(json.loads(request.content), host=request.url.host)
        return httpx.Response(200, json={"message": {"content": " {} "}})

    assert ask(handler, schema={"type": "object"}).strip() == "{}"
    assert seen["host"] in ("localhost", "127.0.0.1")
    assert seen["model"] == "qwen" and seen["format"] == {"type": "object"} and seen["stream"] is False and seen["think"] is False


def test_a_caller_that_gives_up_leaves_the_model_loading():
    """A report waits 4 seconds. Without this the load would be cancelled every time and the model would never be ready."""
    loads = []

    async def handler(request):
        body = json.loads(request.content)
        if body["messages"]:
            await asyncio.sleep(5)
        loads.append(body)
        return httpx.Response(200, json={})

    async def go():
        async with httpx.AsyncClient(transport=httpx.MockTransport(handler)) as client:
            provider = OllamaProvider("qwen", client=client)
            with pytest.raises(TimeoutError):
                await asyncio.wait_for(provider.complete("report", "system", "prompt"), 0.05)
            await provider._loading

    asyncio.run(go())
    assert [b["messages"] for b in loads] == [[]] and loads[0]["model"] == "qwen"


@pytest.mark.parametrize("handler", [
    lambda r: httpx.Response(404, json={"error": "model not found"}),
    lambda r: httpx.Response(500),
    lambda r: httpx.Response(200, json={"message": {"content": ""}}),
])
def test_a_bad_answer_is_an_llm_error(handler):
    with pytest.raises(LlmError):
        ask(handler)
