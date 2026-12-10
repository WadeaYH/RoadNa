import logging

from ..config import Settings
from .anthropic_provider import AnthropicProvider
from .base import LlmError, LlmProvider
from .fake import FakeLlmProvider

log = logging.getLogger("roadna-ai.llm")


def make_provider(settings: Settings) -> LlmProvider:
    """Pick the model provider from settings. With no key the service still starts, on the fake provider."""
    if settings.provider == "fake":
        return FakeLlmProvider()
    if settings.provider == "anthropic":
        try:
            return AnthropicProvider(settings.anthropic_api_key, settings.model, settings.effort, settings.llm_timeout_seconds)
        except LlmError as ex:
            log.warning("%s Falling back to the fake provider: answers are plain rule-based text.", ex)
            return FakeLlmProvider()
    raise ValueError(f"Unknown AI_SERVICE_PROVIDER '{settings.provider}'. Use 'anthropic' or 'fake'.")
