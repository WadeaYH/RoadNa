"""A model that runs on this computer through Ollama (http://localhost:11434). Nothing leaves the machine and no key is needed."""
import asyncio
import base64
import logging

import httpx

from .base import LlmError

log = logging.getLogger("roadna-ai.llm")

DEFAULT_OLLAMA_URL = "http://localhost:11434"
NUM_CTX = 8192


class OllamaProvider:
    name = "ollama"

    def __init__(self, model: str, base_url: str = DEFAULT_OLLAMA_URL, timeout: float = 170.0, keep_alive: str = "2h",
                 client: httpx.AsyncClient | None = None):
        self.model = model
        self._url = base_url.rstrip("/") + "/api/chat"
        self._loading: asyncio.Task | None = None
        self._keep_alive = keep_alive
        self._client = client or httpx.AsyncClient(timeout=timeout)

    def load_in_background(self) -> None:
        """Put the model in memory without making anybody wait. Does nothing while a load is already running."""
        if self._loading is None or self._loading.done():
            self._loading = asyncio.create_task(self._load())

    async def _load(self) -> None:
        try:      # no messages = Ollama only loads the model. Same num_ctx as complete(), or it would load twice.
            await self._client.post(self._url, json={"model": self.model, "messages": [], "keep_alive": self._keep_alive, "options": {"num_ctx": NUM_CTX}})
        except httpx.HTTPError as ex:
            log.warning("could not load %s: %s. Is Ollama running?", self.model, type(ex).__name__)

    async def complete(self, task: str, system: str, prompt: str, max_tokens: int = 600, schema: dict | None = None,
                       images: list[bytes] | None = None) -> str:
        """With `schema` (a JSON schema) the model can only write JSON of that shape. `images` are JPEG or PNG files the model looks at."""
        question = {"role": "user", "content": prompt}
        if images:
            question["images"] = [base64.b64encode(image).decode() for image in images]
        body = {
            "model": self.model,
            "messages": [{"role": "system", "content": system}, question],
            "stream": False,
            "think": False,          # thinking would only make the reader wait: the rules are in the prompt
            "keep_alive": self._keep_alive,
            # A fixed seed and a low temperature: the same figures give the same reading.
            "options": {"temperature": 0.2, "seed": 7, "num_predict": max_tokens, "num_ctx": NUM_CTX},
        }
        if schema is not None:
            body["format"] = schema
        try:
            response = await self._client.post(self._url, json=body)
        except asyncio.CancelledError:
            # The caller stopped waiting. If the model was still loading, that stopped too, so the next caller would be late as well.
            self.load_in_background()
            raise
        except httpx.HTTPError as ex:
            raise LlmError(f"cannot reach Ollama (is it running?): {type(ex).__name__}") from ex
        if response.status_code == 404:
            raise LlmError(f"the model '{self.model}' is not installed. Run: ollama pull {self.model}")
        if response.status_code != 200:
            raise LlmError(f"Ollama answered {response.status_code}")
        try:
            reply = response.json()
            text = (reply["message"].get("content") or "").strip()
        except (ValueError, KeyError, TypeError, AttributeError) as ex:
            raise LlmError("the model sent an answer we could not read") from ex
        if not text:
            raise LlmError("the model sent no text")
        log.info("%s: %s in=%s out=%s in %.1fs", task, self.model, reply.get("prompt_eval_count"), reply.get("eval_count"),
                 (reply.get("total_duration") or 0) / 1e9)
        return text
