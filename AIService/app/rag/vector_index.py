"""A small in-memory vector index: brute-force cosine search. Fast enough for thousands of passages.
Swap for FAISS, pgvector or Qdrant when the document set grows; the `search` signature would stay the same."""
from collections.abc import Callable
from typing import Generic, TypeVar

T = TypeVar("T")


class VectorIndex(Generic[T]):
    def __init__(self):
        self._vectors: list[list[float]] = []
        self._items: list[T] = []

    def __len__(self) -> int:
        return len(self._items)

    def add(self, vector: list[float], item: T) -> None:
        self._vectors.append(vector)
        self._items.append(item)

    def search(self, vector: list[float], top_k: int, allowed: Callable[[T], bool]) -> list[tuple[float, T]]:
        """Best `top_k` items by cosine similarity. Items for which `allowed` is false are never even scored."""
        scored = []
        for stored, item in zip(self._vectors, self._items):
            if allowed(item):
                scored.append((sum(a * b for a, b in zip(vector, stored)), item))
        scored.sort(key=lambda pair: pair[0], reverse=True)
        return scored[:top_k]
