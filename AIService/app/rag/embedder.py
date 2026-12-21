"""Turn text into a vector (an "embedding"): texts that mean the same thing get vectors that point the same way.

Three embedders share one small interface, so the rest of the RAG never knows which one runs:
- FastEmbedEmbedder: a local multilingual model (default Qwen3-Embedding-0.6B, ONNX on the CPU). Matches by meaning,
  in Arabic and English together ("حفرة في الشارع" finds "pothole").
- NvidiaEmbedder: NVIDIA's hosted embedding API, for when a model is available on the account.
- HashingEmbedder: word matching with no model at all. The fallback when no model can be loaded, and what the tests use.

Every vector comes back scaled to length 1, so a dot product is the cosine similarity.
Questions and passages are embedded differently (`embed_query` / `embed_passages`): retrieval models are trained that way.
"""
import hashlib
import logging
import math
from typing import Protocol

import httpx
import numpy as np

from .text import tokens

log = logging.getLogger("roadna-ai.embedder")


class Embedder(Protocol):
    name: str
    dimensions: int
    relevance_floor: float   # a cosine below this is "not about the question" for this embedder

    def embed_passages(self, texts: list[str]) -> np.ndarray: ...   # shape (len(texts), dimensions), rows of length 1
    def embed_query(self, text: str) -> np.ndarray: ...             # shape (dimensions,), length 1


def _unit(matrix: np.ndarray) -> np.ndarray:
    matrix = np.asarray(matrix, dtype=np.float32)
    norms = np.linalg.norm(matrix, axis=-1, keepdims=True)
    return matrix / np.where(norms == 0, 1, norms)


class HashingEmbedder:
    """
    Feature hashing: each word (and each pair of neighbouring words) is hashed into one of `dimensions` slots, the slot
    counts are damped with log(1 + count) and the vector is scaled to length 1. No download, same result every run.
    It matches words, not meanings: "pothole" will not find "hole in the road".
    """
    name = "hashing"
    relevance_floor = 0.10

    def __init__(self, dimensions: int = 1024):
        self.dimensions = dimensions

    def _one(self, text: str) -> np.ndarray:
        words = tokens(text)
        vector = np.zeros(self.dimensions, dtype=np.float32)
        for feature in words + [f"{a}_{b}" for a, b in zip(words, words[1:])]:
            slot = int.from_bytes(hashlib.blake2b(feature.encode(), digest_size=4).digest(), "big") % self.dimensions
            vector[slot] += 1
        vector = np.log1p(vector)
        length = float(np.linalg.norm(vector))
        return vector / length if length else vector

    def embed_passages(self, texts: list[str]) -> np.ndarray:
        return np.stack([self._one(t) for t in texts]) if texts else np.zeros((0, self.dimensions), dtype=np.float32)

    def embed_query(self, text: str) -> np.ndarray:
        return self._one(text)


class FastEmbedEmbedder:
    """A local embedding model run with fastembed (ONNX Runtime, CPU). Downloaded once into `cache_dir`."""

    def __init__(self, model: str, cache_dir: str, relevance_floor: float, batch_size: int = 16, threads: int | None = None):
        from fastembed import TextEmbedding   # imported here: the package is only needed when this embedder is used

        self._model = TextEmbedding(model, cache_dir=cache_dir, threads=threads)
        self._batch_size = batch_size
        self.name = f"fastembed:{model}"
        self.relevance_floor = relevance_floor
        self.dimensions = len(next(iter(self._model.query_embed(["dimension check"]))))

    def embed_passages(self, texts: list[str]) -> np.ndarray:
        if not texts:
            return np.zeros((0, self.dimensions), dtype=np.float32)
        return _unit(np.stack(list(self._model.passage_embed(texts, batch_size=self._batch_size))))

    def embed_query(self, text: str) -> np.ndarray:
        return _unit(next(iter(self._model.query_embed([text]))))


class NvidiaEmbedder:
    """NVIDIA's hosted embeddings (OpenAI-style /embeddings with input_type query/passage)."""

    def __init__(self, model: str, api_key: str, base_url: str, relevance_floor: float, timeout: float = 30.0,
                 transport: httpx.BaseTransport | None = None):
        self._client = httpx.Client(base_url=base_url.rstrip("/") + "/", timeout=timeout, transport=transport,
                                    headers={"Authorization": f"Bearer {api_key}", "Accept": "application/json"})
        self._model = model
        self.name = f"nvidia:{model}"
        self.relevance_floor = relevance_floor
        self.dimensions = len(self.embed_query("dimension check"))   # also proves the model answers, before we rely on it

    def _call(self, texts: list[str], kind: str) -> np.ndarray:
        vectors = []
        for start in range(0, len(texts), 32):
            body = {"model": self._model, "input": texts[start:start + 32], "input_type": kind, "encoding_format": "float", "truncate": "END"}
            response = self._client.post("embeddings", json=body)
            response.raise_for_status()
            vectors.extend(d["embedding"] for d in sorted(response.json()["data"], key=lambda d: d["index"]))
        return _unit(np.array(vectors, dtype=np.float32))

    def embed_passages(self, texts: list[str]) -> np.ndarray:
        return self._call(texts, "passage") if texts else np.zeros((0, self.dimensions), dtype=np.float32)

    def embed_query(self, text: str) -> np.ndarray:
        return self._call([text], "query")[0]


def cosine(a: np.ndarray, b: np.ndarray) -> float:
    """For callers holding two vectors of length 1."""
    value = float(np.dot(a, b))
    return value if math.isfinite(value) else 0.0
