import logging

from ..config import Settings
from .anthropic_provider import AnthropicProvider
from .base import LlmError, LlmProvider
from .fake import FakeLlmProvider
from .nvidia_provider import NvidiaProvider
from .ollama_provider import OllamaProvider

log = logging.getLogger("roadna-ai.llm")


def make_provider(settings: Settings) -> LlmProvider:
    """Pick the model provider from settings. With no key the service still starts, on the fake provider."""
    if settings.provider == "fake":
        return FakeLlmProvider()
    if settings.provider == "ollama":
        return OllamaProvider(settings.local_model, settings.ollama_url, settings.briefing_timeout_seconds, settings.local_keep_alive)
    if settings.provider == "anthropic":
        try:
            return AnthropicProvider(settings.anthropic_api_key, settings.model, settings.effort, settings.llm_timeout_seconds)
        except LlmError as ex:
            log.warning("%s Falling back to the fake provider: answers are plain rule-based text.", ex)
            return FakeLlmProvider()
    if settings.provider == "nvidia":
        try:
            return NvidiaProvider(settings.nvidia_api_key, settings.model, settings.nvidia_base_url, settings.llm_timeout_seconds)
        except LlmError as ex:
            log.warning("%s Falling back to the fake provider: answers are plain rule-based text.", ex)
            return FakeLlmProvider()
    raise ValueError(f"Unknown AI_SERVICE_PROVIDER '{settings.provider}'. Use 'ollama', 'anthropic', 'nvidia' or 'fake'.")
