import httpx
import pytest

from app.config import Settings
from app.llm import LlmError, make_provider
from app.llm.fake import FakeLlmProvider
from app.llm.nvidia_provider import NvidiaProvider


def provider(handler, **kwargs):
    client = httpx.AsyncClient(transport=httpx.MockTransport(handler))
    return NvidiaProvider("k", "some/model", client=client, **kwargs)


def ok(text):
    return lambda request: httpx.Response(200, json={"choices": [{"message": {"content": text}, "finish_reason": "stop"}]})


async def test_sends_the_key_the_model_and_both_messages():
    seen = {}

    def handler(request):
        seen["auth"] = request.headers["Authorization"]
        seen["url"] = str(request.url)
        seen["body"] = request.read().decode()
        return ok("hello")(request)

    assert await provider(handler).complete("chat", "be brief", "hi?") == "hello"
    assert seen["auth"] == "Bearer k"
    assert seen["url"] == "https://integrate.api.nvidia.com/v1/chat/completions"
    assert "some/model" in seen["body"] and "be brief" in seen["body"] and "hi?" in seen["body"]


@pytest.mark.parametrize("response", [
    httpx.Response(401), httpx.Response(429), httpx.Response(500),
    httpx.Response(200, text="not json"),
    httpx.Response(200, json={"choices": []}),
    httpx.Response(200, json={"choices": [{"message": {"content": None}}]}),
    httpx.Response(200, json={"choices": [{"message": {"content": "   "}}]}),
])
async def test_bad_answers_become_llm_errors(response):
    with pytest.raises(LlmError):
        await provider(lambda request: response).complete("chat", "s", "p")


async def test_network_failure_becomes_llm_error():
    def handler(request):
        raise httpx.ConnectError("down")

    with pytest.raises(LlmError):
        await provider(handler).complete("chat", "s", "p")


def test_factory_builds_nvidia_and_falls_back_without_a_key():
    assert isinstance(make_provider(Settings(provider="nvidia", nvidia_api_key="k", model="m")), NvidiaProvider)
    assert isinstance(make_provider(Settings(provider="nvidia", nvidia_api_key="")), FakeLlmProvider)
