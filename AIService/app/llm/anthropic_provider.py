"""Claude through the official Anthropic SDK."""
import logging

import anthropic

from .base import LlmError

log = logging.getLogger("roadna-ai.llm")


class AnthropicProvider:
    name = "anthropic"

    def __init__(self, api_key: str, model: str, effort: str = "low", timeout: float = 25.0, client: anthropic.AsyncAnthropic | None = None):
        if not api_key:
            raise LlmError("ANTHROPIC_API_KEY is not set.")
        self._client = client or anthropic.AsyncAnthropic(api_key=api_key, timeout=timeout, max_retries=1)
        self._model = model
        self._effort = effort

    async def complete(self, task: str, system: str, prompt: str, max_tokens: int = 600) -> str:
        options = {"output_config": {"effort": self._effort}} if self._effort else {}
        try:
            reply = await self._client.messages.create(
                model=self._model,
                max_tokens=max_tokens,
                system=system,
                messages=[{"role": "user", "content": prompt}],
                **options,
            )
        except anthropic.APIConnectionError as ex:   # network, DNS, timeout (a subclass of APIError: keep first)
            raise LlmError(f"cannot reach the model: {ex}") from ex
        except anthropic.APIStatusError as ex:       # 4xx and 5xx answers (bad key, rate limit, overloaded...)
            raise LlmError(f"model answered {ex.status_code}") from ex

        if reply.stop_reason == "refusal":
            raise LlmError("the model declined this request")
        text = "".join(block.text for block in reply.content if block.type == "text").strip()
        if not text:
            raise LlmError("the model sent no text")
        log.info("%s: %s in=%s out=%s", task, self._model, reply.usage.input_tokens, reply.usage.output_tokens)
        return text
