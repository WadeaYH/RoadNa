"""The real local models on the evaluation set. Slow (loads about 1.7 GB of models), so it only runs when asked:

    $env:RUN_MODEL_TESTS = "1"; .venv\\Scripts\\python -m pytest tests/test_rag_models.py
"""
import os
from dataclasses import replace

import pytest

from app.config import SERVICE_ROOT, load_settings
from app.rag.evaluate import run

pytestmark = pytest.mark.skipif(
    os.environ.get("RUN_MODEL_TESTS") != "1" or not (SERVICE_ROOT / ".models").is_dir(),
    reason="set RUN_MODEL_TESTS=1 (needs the downloaded models in AIService/.models)",
)


def test_local_models_find_the_right_document_in_english_and_arabic_and_refuse_off_topic(tmp_path):
    settings = replace(load_settings(), embedder="fastembed", reranker="fastembed", index_dir=tmp_path)
    result = run(settings, SERVICE_ROOT / "eval" / "retrieval.jsonl", show=False)
    assert result["embedder"].startswith("fastembed:") and result["reranker"].startswith("fastembed:")
    assert result["hit@1"] >= 0.9 and result["hit@5"] == 1.0
    assert result["leaks"] == 0
