"""NVIDIA's hosted models (build.nvidia.com). The API speaks the same JSON as OpenAI's chat completions."""
import base64
import json
import logging
import re

import httpx

from .base import LlmError

log = logging.getLogger("roadna-ai.llm")

DEFAULT_BASE_URL = "https://integrate.api.nvidia.com/v1"


class NvidiaProvider:
    name = "nvidia"

    def __init__(self, api_key: str, model: str, base_url: str = DEFAULT_BASE_URL, timeout: float = 25.0, client: httpx.AsyncClient | None = None):
        if not api_key:
            raise LlmError("NVIDIA_API_KEY is not set.")
        self.model = model
        self._url = base_url.rstrip("/") + "/chat/completions"
        self._headers = {"Authorization": f"Bearer {api_key}", "Accept": "application/json"}
        self._client = client or httpx.AsyncClient(timeout=timeout)

    async def complete(self, task: str, system: str, prompt: str, max_tokens: int = 600, schema: dict | None = None,
                       images: list[bytes] | None = None) -> str:
        """`images` are JPEG files. With `schema` the model is asked for JSON of that shape, without thinking; the caller still checks the shape."""
        question: str | list[dict] = prompt
        if images:
            question = [{"type": "text", "text": prompt}]
            question += [{"type": "image_url", "image_url": {"url": "data:image/jpeg;base64," + base64.b64encode(image).decode()}} for image in images]
        if schema is not None:
            system += "\nAnswer with one JSON object of exactly this shape and nothing else:\n" + json.dumps(schema)
        body = {
            "model": self.model,
            "messages": [{"role": "system", "content": system}, {"role": "user", "content": question}],
            "max_tokens": max_tokens,
            "temperature": 0.2,
            "stream": False,
        }
        if schema is not None:
            body["chat_template_kwargs"] = {"enable_thinking": False}
        try:
            response = await self._client.post(self._url, json=body, headers=self._headers)
        except httpx.HTTPError as ex:                 # network, DNS, timeout
            raise LlmError(f"cannot reach the model: {type(ex).__name__}") from ex
        if response.status_code != 200:               # bad key, rate limit, overloaded...
            raise LlmError(f"model answered {response.status_code}")

        try:
            choice = response.json()["choices"][0]
            text = (choice["message"].get("content") or "").strip()
        except (ValueError, KeyError, IndexError, TypeError, AttributeError) as ex:
            raise LlmError("the model sent an answer we could not read") from ex
        if not text:
            raise LlmError("the model sent no text")
        log.info("%s: %s finish=%s", task, self.model, choice.get("finish_reason"))
        return _only_json(text) if schema is not None else text


def _only_json(text: str) -> str:
    """The object without the words or the code fence around it."""
    found = re.search(r"\{.*\}", text, re.DOTALL)
    return found.group(0) if found else text
