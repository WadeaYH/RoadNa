"""Builds the embedder and the reranker from the settings, once, when the service starts.

A model that cannot be loaded (not installed, no internet for the first download, a broken file) never stops the service:
it logs a warning and falls back (embedder -> word matching, reranker -> none). /health says what is really running.
"""
import logging

from ..config import Settings
from .embedder import Embedder, FastEmbedEmbedder, HashingEmbedder, NvidiaEmbedder
from .embedding_cache import CachedEmbedder
from .reranker import CrossEncoderReranker, Reranker

log = logging.getLogger("roadna-ai.rag")


def build_embedder(settings: Settings) -> Embedder:
    kind = settings.embedder
    inner: Embedder | None = None
    try:
        if kind == "fastembed":
            inner = FastEmbedEmbedder(settings.embed_model, str(settings.models_dir), settings.embed_min_score, threads=settings.model_threads)
        elif kind == "nvidia":
            if not settings.nvidia_api_key:
                raise ValueError("NVIDIA_API_KEY is empty")
            inner = NvidiaEmbedder(settings.embed_model, settings.nvidia_api_key, settings.nvidia_base_url, settings.embed_min_score)
        elif kind != "hashing":
            raise ValueError(f"unknown AI_SERVICE_EMBEDDER '{kind}' (use fastembed, nvidia or hashing)")
    except Exception as error:   # noqa: BLE001 - any failure falls back, the reason is logged
        log.warning("Embedder '%s' (%s) could not start, using word matching instead: %s", kind, settings.embed_model, error)
        inner = None
    if inner is None:
        return HashingEmbedder()
    log.info("Embedder: %s (%d dimensions)", inner.name, inner.dimensions)
    return CachedEmbedder(inner, settings.index_dir / "embeddings.sqlite3")


def build_reranker(settings: Settings) -> Reranker | None:
    if settings.reranker in ("", "none"):
        return None
    try:
        if settings.reranker != "fastembed":
            raise ValueError(f"unknown AI_SERVICE_RERANKER '{settings.reranker}' (use fastembed or none)")
        reranker = CrossEncoderReranker(settings.rerank_model, str(settings.models_dir), threads=settings.model_threads)
    except Exception as error:   # noqa: BLE001
        log.warning("Reranker '%s' could not start, answering without it: %s", settings.rerank_model, error)
        return None
    log.info("Reranker: %s", reranker.name)
    return reranker
