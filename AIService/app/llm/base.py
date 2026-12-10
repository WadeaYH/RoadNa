"""The one small door to a language model. Everything else in the service talks to this, never to a vendor SDK."""
from typing import Protocol


class LlmError(Exception):
    """The model could not answer (no key, network, refusal, too slow). Callers use their plain fallback."""


class LlmProvider(Protocol):
    name: str

    async def complete(self, task: str, system: str, prompt: str, max_tokens: int = 600) -> str:
        """Return the model's text. `task` is "report", "summary" or "chat" (used for logs and by the fake)."""
        ...
