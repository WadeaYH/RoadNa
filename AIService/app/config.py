"""Settings, read once from environment variables (and a local .env file when there is one)."""
import os
from dataclasses import dataclass
from pathlib import Path

from dotenv import load_dotenv

SERVICE_ROOT = Path(__file__).resolve().parent.parent


@dataclass(frozen=True)
class Settings:
    api_key: str = ""                      # AI_SERVICE_API_KEY. Empty = no key check (local development only).
    provider: str = "anthropic"            # AI_SERVICE_PROVIDER: "anthropic" or "fake"
    anthropic_api_key: str = ""            # ANTHROPIC_API_KEY
    model: str = "claude-haiku-5-5"        # AI_SERVICE_MODEL (small and fast: reports wait for the answer)
    effort: str = "low"                    # AI_SERVICE_EFFORT: low | medium | high ... ; empty = do not send it
    data_dir: Path = SERVICE_ROOT / "data"  # AI_SERVICE_DATA_DIR: data/<municipalityId>/ and data/shared/
    llm_timeout_seconds: float = 25.0      # chat and summaries
    analyze_timeout_seconds: float = 4.0   # the .NET side waits 5 s for a new report, so stay below that
    chat_top_k: int = 4                    # passages handed to the model per question
    chat_min_score: float = 0.12           # below this a passage is not related enough to use


def load_settings() -> Settings:
    load_dotenv(SERVICE_ROOT / ".env")
    env = os.environ.get
    return Settings(
        api_key=env("AI_SERVICE_API_KEY", "").strip(),
        provider=env("AI_SERVICE_PROVIDER", "anthropic").strip().lower() or "anthropic",
        anthropic_api_key=env("ANTHROPIC_API_KEY", "").strip(),
        model=env("AI_SERVICE_MODEL", "").strip() or Settings.model,
        effort=env("AI_SERVICE_EFFORT", Settings.effort).strip(),
        data_dir=Path(env("AI_SERVICE_DATA_DIR", "") or Settings.data_dir),
    )
