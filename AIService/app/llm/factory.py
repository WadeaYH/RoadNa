import logging

from ..config import Settings
from .anthropic_provider import AnthropicProvider
from .base import LlmError, LlmProvider
from .fake import FakeLlmProvider
from .nvidia_provider import NvidiaProvider
from .ollama_provider import OllamaProvider

log = logging.getLogger("roadna-ai.llm")


def make_photo_fallback(settings: Settings) -> LlmProvider | None:
    """The second model for the photos of a report, or None. Off unless AI_SERVICE_PHOTO_FALLBACK=nvidia: it sends photos of residents to the internet."""
    if settings.photo_fallback in ("", "off", "none"):
        return None
    if settings.photo_fallback != "nvidia":
        raise ValueError(f"Unknown AI_SERVICE_PHOTO_FALLBACK '{settings.photo_fallback}'. Use 'nvidia' or leave it empty.")
    try:
        provider = NvidiaProvider(settings.nvidia_api_key, settings.nvidia_photo_model, settings.nvidia_base_url, 60.0)
    except LlmError as ex:
        log.warning("%s The photos of reports have no second model.", ex)
        return None
    log.warning("AI_SERVICE_PHOTO_FALLBACK is on: when the local model fails, photos and words of reports are sent to NVIDIA.")
    return provider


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
