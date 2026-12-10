import asyncio
import logging

from ..llm import LlmError, LlmProvider

log = logging.getLogger("roadna-ai")


async def ask_model(llm: LlmProvider, task: str, system: str, prompt: str, max_tokens: int, timeout: float) -> str | None:
    """One model call that never raises: returns None when the model is off, slow or declines, so callers use plan B."""
    try:
        return await asyncio.wait_for(llm.complete(task, system, prompt, max_tokens), timeout)
    except (LlmError, TimeoutError) as ex:
        log.warning("%s: no model answer (%s). Using the plain answer.", task, ex or "timeout")
        return None
