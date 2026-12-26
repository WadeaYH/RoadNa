"""A deterministic stand-in for a real model: used by the tests and for running the service with no API key.

By default it has no opinion for "report" and "summary" (it raises, so the plain rule-based answer is used) and for
"chat" it quotes the retrieved passages, which still proves the whole retrieval path end to end.
Tests can script it: FakeLlmProvider({"report": '{"categoryId": 2, ...}'}) or a function of the prompt.
"""
from collections.abc import Callable

from .base import LlmError

Reply = str | Callable[[str], str] | Exception


class FakeLlmProvider:
    name = "fake"
    model = "fake"

    def __init__(self, replies: dict[str, Reply] | None = None):
        self.replies = replies or {}
        self.images: list[int] = []                    # how many pictures each call had
        self.calls: list[tuple[str, str, str]] = []   # (task, system, prompt): tests look at what was sent

    async def complete(self, task: str, system: str, prompt: str, max_tokens: int = 600, schema: dict | None = None, images: list[bytes] | None = None) -> str:
        self.calls.append((task, system, prompt))
        self.images.append(len(images or []))
        reply = self.replies.get(task)
        if isinstance(reply, Exception):
            raise reply
        if callable(reply):
            return reply(prompt)
        if reply is not None:
            return reply
        if task == "chat":
            return _quote_passages(prompt)
        raise LlmError("the fake model has no scripted answer for this task")


def _quote_passages(prompt: str) -> str:
    """Chat prompts hold the passages between 'Passages:' and 'Question:'. Answer with the best (first) one."""
    body = prompt.split("Passages:", 1)[-1].split("Question:", 1)[0].strip()
    first = body.split("\n\n", 1)[0].strip()
    return first or "I could not find this in the documents."
