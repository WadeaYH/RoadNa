"""Settings, read once from environment variables (and a local .env file when there is one).

The defaults in the Settings class are the offline ones (word-matching embedder, no reranker), so tests and scripts that
build Settings() by hand never load a model. load_settings(), which the running service uses, defaults to the local models.
"""
import os
from dataclasses import dataclass
from pathlib import Path

from dotenv import load_dotenv

SERVICE_ROOT = Path(__file__).resolve().parent.parent

DEFAULT_EMBED_MODEL = "Qwen/Qwen3-Embedding-0.6B-Q"
DEFAULT_RERANK_MODEL = "BAAI/bge-reranker-v2-m3-int8"


@dataclass(frozen=True)
class Settings:
    api_key: str = ""                      # AI_SERVICE_API_KEY. Empty = no key check (local development only).
    provider: str = "ollama"               # AI_SERVICE_PROVIDER: "ollama" (local), "anthropic", "nvidia" or "fake"
    anthropic_api_key: str = ""            # ANTHROPIC_API_KEY
    nvidia_api_key: str = ""               # NVIDIA_API_KEY
    nvidia_base_url: str = "https://integrate.api.nvidia.com/v1"   # NVIDIA_BASE_URL
    # When the local model cannot look at the photos of a report: "" = off (nothing leaves this computer), "nvidia" = ask NVIDIA instead.
    photo_fallback: str = ""               # AI_SERVICE_PHOTO_FALLBACK
    nvidia_photo_model: str = "nvidia/nemotron-3-nano-omni-30b-a3b-reasoning"   # NVIDIA_PHOTO_MODEL: must be able to see
    model: str = "claude-haiku-5-5"        # AI_SERVICE_MODEL (small and fast: reports wait for the answer)
    # ---- The local model (Ollama). The daily analysis always uses it, whatever the provider above is. ----
    ollama_url: str = "http://127.0.0.1:11434"   # OLLAMA_URL ("localhost" is slower on Windows: it tries ::1 first)
    local_model: str = "qwen3.5:9B"        # AI_SERVICE_LOCAL_MODEL
    local_keep_alive: str = "2h"           # AI_SERVICE_LOCAL_KEEP_ALIVE: how long the model stays in memory after its last answer
    briefing_timeout_seconds: float = 170.0   # one analysis of a whole city, written in the background
    effort: str = "low"                    # AI_SERVICE_EFFORT: low | medium | high ... ; empty = do not send it
    data_dir: Path = SERVICE_ROOT / "data"  # AI_SERVICE_DATA_DIR: data/<municipalityId>/ and data/shared/
    llm_timeout_seconds: float = 25.0      # chat and summaries
    analyze_timeout_seconds: float = 4.0   # the .NET side waits 5 s for a new report, so stay below that
    # ---- RAG: embedding, reranking, retrieval ----
    embedder: str = "hashing"              # AI_SERVICE_EMBEDDER: fastembed (local model) | nvidia (hosted) | hashing (word matching)
    embed_model: str = DEFAULT_EMBED_MODEL  # AI_SERVICE_EMBED_MODEL
    embed_min_score: float = 0.40          # AI_SERVICE_EMBED_MIN_SCORE: cosine floor for the model, used only when no reranker runs (hashing uses its own 0.10)
    reranker: str = "none"                 # AI_SERVICE_RERANKER: fastembed | none
    rerank_model: str = DEFAULT_RERANK_MODEL  # AI_SERVICE_RERANK_MODEL
    rerank_min_score: float = -6.8         # AI_SERVICE_RERANK_MIN_SCORE: below this the reranker says "not about the question"
    models_dir: Path = SERVICE_ROOT / ".models"   # AI_SERVICE_MODELS_DIR: downloaded model files
    index_dir: Path = SERVICE_ROOT / ".index"     # AI_SERVICE_INDEX_DIR: the passage-vector cache
    model_threads: int | None = None       # AI_SERVICE_MODEL_THREADS: CPU threads for the local models (empty = all)
    chat_top_k: int = 5                    # passages handed to the model per question
    chat_candidates: int = 20              # passages looked at (and reranked) before the top 5 are picked
    chat_per_document: int = 2             # at most this many passages from one document per answer


def load_settings() -> Settings:
    load_dotenv(SERVICE_ROOT / ".env")
    env = os.environ.get
    threads = env("AI_SERVICE_MODEL_THREADS", "").strip()
    return Settings(
        api_key=env("AI_SERVICE_API_KEY", "").strip(),
        provider=env("AI_SERVICE_PROVIDER", "").strip().lower() or Settings.provider,
        anthropic_api_key=env("ANTHROPIC_API_KEY", "").strip(),
        nvidia_api_key=env("NVIDIA_API_KEY", "").strip(),
        nvidia_base_url=env("NVIDIA_BASE_URL", "").strip() or Settings.nvidia_base_url,
        photo_fallback=env("AI_SERVICE_PHOTO_FALLBACK", "").strip().lower(),
        nvidia_photo_model=env("NVIDIA_PHOTO_MODEL", "").strip() or Settings.nvidia_photo_model,
        model=env("AI_SERVICE_MODEL", "").strip() or Settings.model,
        ollama_url=env("OLLAMA_URL", "").strip() or Settings.ollama_url,
        local_model=env("AI_SERVICE_LOCAL_MODEL", "").strip() or Settings.local_model,
        local_keep_alive=env("AI_SERVICE_LOCAL_KEEP_ALIVE", "").strip() or Settings.local_keep_alive,
        effort=env("AI_SERVICE_EFFORT", Settings.effort).strip(),
        data_dir=Path(env("AI_SERVICE_DATA_DIR", "") or Settings.data_dir),
        embedder=env("AI_SERVICE_EMBEDDER", "fastembed").strip().lower() or "fastembed",
        embed_model=env("AI_SERVICE_EMBED_MODEL", "").strip() or DEFAULT_EMBED_MODEL,
        embed_min_score=float(env("AI_SERVICE_EMBED_MIN_SCORE", "") or Settings.embed_min_score),
        reranker=env("AI_SERVICE_RERANKER", "fastembed").strip().lower() or "fastembed",
        rerank_model=env("AI_SERVICE_RERANK_MODEL", "").strip() or DEFAULT_RERANK_MODEL,
        rerank_min_score=float(env("AI_SERVICE_RERANK_MIN_SCORE", "") or Settings.rerank_min_score),
        models_dir=Path(env("AI_SERVICE_MODELS_DIR", "") or Settings.models_dir),
        index_dir=Path(env("AI_SERVICE_INDEX_DIR", "") or Settings.index_dir),
        model_threads=int(threads) if threads.isdigit() and int(threads) > 0 else None,
    )
