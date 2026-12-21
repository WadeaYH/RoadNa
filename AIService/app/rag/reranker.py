"""Second opinion on the best passages: a cross-encoder reads the question and each passage TOGETHER and scores how well
the passage answers it. Slower than the embedding search, so it only re-orders the top few candidates.

Default: BAAI/bge-reranker-v2-m3 (int8 ONNX, multilingual), run locally with fastembed.
Scores are raw model scores (higher = better). They are only compared with each other for one question.
"""
from typing import Protocol


class Reranker(Protocol):
    name: str

    def score(self, question: str, passages: list[str]) -> list[float]: ...


class CrossEncoderReranker:
    def __init__(self, model: str, cache_dir: str, threads: int | None = None):
        from fastembed.rerank.cross_encoder import TextCrossEncoder   # only needed when a reranker is used

        self._model = TextCrossEncoder(model, cache_dir=cache_dir, threads=threads)
        self.name = f"fastembed:{model}"

    def score(self, question: str, passages: list[str]) -> list[float]:
        return [float(s) for s in self._model.rerank(question, passages)] if passages else []
