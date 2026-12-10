"""The real provider, with the network replaced by httpx's mock transport (no key, no cost)."""
import json

import anthropic
import httpx2
import pytest

from app.config import Settings
from app.llm import LlmError, make_provider
from app.llm.anthropic_provider import AnthropicProvider
from app.llm.fake import FakeLlmProvider


def provider_answering(status=200, body=None, seen=None, **kwargs):
    def handler(request: httpx2.Request) -> httpx2.Response:
        if seen is not None:
            seen.append(json.loads(request.content))
        return httpx2.Response(status, json=body or {})

    client = anthropic.AsyncAnthropic(api_key="k", max_retries=0, http_client=httpx2.AsyncClient(transport=httpx2.MockTransport(handler)))
    return AnthropicProvider("k", "claude-haiku-5-5", client=client, **kwargs)


def message(text="Hello", stop="end_turn"):
    return {"id": "msg_1", "type": "message", "role": "assistant", "model": "claude-haiku-5-5", "stop_reason": stop, "stop_sequence": None,
            "content": [{"type": "text", "text": text}], "usage": {"input_tokens": 5, "output_tokens": 3}}


async def test_sends_model_system_and_effort_and_returns_the_text():
    seen = []
    answer = await provider_answering(body=message("  Four hours.  "), seen=seen, effort="low").complete("chat", "Be brief.", "Question?", 300)
    assert answer == "Four hours."
    assert seen[0]["model"] == "claude-haiku-5-5" and seen[0]["system"] == "Be brief." and seen[0]["max_tokens"] == 300
    assert seen[0]["output_config"] == {"effort": "low"}
    assert seen[0]["messages"] == [{"role": "user", "content": "Question?"}]


async def test_empty_effort_is_not_sent():
    seen = []
    await provider_answering(body=message(), seen=seen, effort="").complete("chat", "s", "p")
    assert "output_config" not in seen[0]


@pytest.mark.parametrize("status", [401, 429, 500, 529])
async def test_http_errors_become_llm_errors(status):
    error = {"type": "error", "error": {"type": "api_error", "message": "no"}}
    with pytest.raises(LlmError):
        await provider_answering(status=status, body=error).complete("chat", "s", "p")


async def test_refusal_and_empty_answers_become_llm_errors():
    with pytest.raises(LlmError):
        await provider_answering(body=message("", stop="refusal")).complete("chat", "s", "p")
    with pytest.raises(LlmError):
        await provider_answering(body=message("")).complete("chat", "s", "p")


def test_factory_picks_a_provider_from_settings():
    assert isinstance(make_provider(Settings(provider="fake")), FakeLlmProvider)
    assert isinstance(make_provider(Settings(provider="anthropic", anthropic_api_key="k")), AnthropicProvider)
    assert isinstance(make_provider(Settings(provider="anthropic", anthropic_api_key="")), FakeLlmProvider)   # no key: still starts
    with pytest.raises(ValueError):
        make_provider(Settings(provider="gpt"))
