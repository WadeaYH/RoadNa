"""The passage index: every passage with its vector (for meaning) and its words (for exact terms), searched both ways.

- Dense search: cosine similarity between the question vector and every passage vector (one numpy matrix product).
- Keyword search: BM25, the classic search-engine score. It rewards rare words the question and passage share, so a
  report number, a place name or an exact term like "manhole" is found even when the embedding blurs it.

Who may read what is checked FIRST: a passage for which `allowed` is false is never scored by either search.
Brute force is fine for tens of thousands of passages; FAISS, pgvector or Qdrant can replace this class later with the
same `search` method.

Changes build a new list and drop the cached matrix, so a search running at that moment keeps reading the old, complete
data and never sees a half-changed index.
"""
import math
import threading
from collections import Counter
from collections.abc import Callable
from dataclasses import dataclass
from typing import Generic, TypeVar

import numpy as np

T = TypeVar("T")


@dataclass(frozen=True)
class Candidate(Generic[T]):
    item: T
    dense: float            # cosine similarity, -1..1
    keyword: float          # BM25 score, 0 when no question word is in the passage
    dense_rank: int | None  # 1 = best among the allowed passages; None when not in that list's top
    keyword_rank: int | None


@dataclass(frozen=True)
class _Entry(Generic[T]):
    item: T
    vector: np.ndarray
    terms: Counter
    length: int


@dataclass(frozen=True)
class _Snapshot(Generic[T]):
    entries: tuple
    matrix: np.ndarray
    document_frequency: dict
    average_length: float


class PassageIndex(Generic[T]):
    def __init__(self, dimensions: int, k1: float = 1.5, b: float = 0.75):
        self._dimensions = dimensions
        self._k1, self._b = k1, b
        self._entries: list[_Entry] = []
        self._snapshot: _Snapshot | None = None
        self._lock = threading.Lock()

    def __len__(self) -> int:
        return len(self._entries)

    def add_many(self, items: list[T], vectors: np.ndarray, token_lists: list[list[str]]) -> None:
        new = [_Entry(item, np.asarray(v, dtype=np.float32), Counter(words), len(words))
               for item, v, words in zip(items, vectors, token_lists)]
        with self._lock:
            self._entries = self._entries + new
            self._snapshot = None

    def remove_where(self, matches: Callable[[T], bool]) -> int:
        """Drops every item for which `matches` is true. Returns how many were dropped."""
        with self._lock:
            kept = [e for e in self._entries if not matches(e.item)]
            dropped = len(self._entries) - len(kept)
            if dropped:
                self._entries = kept
                self._snapshot = None
            return dropped

    def items(self) -> list[T]:
        return [e.item for e in self._entries]

    def _current(self) -> _Snapshot:
        snapshot = self._snapshot
        if snapshot is not None:
            return snapshot
        with self._lock:
            if self._snapshot is None:
                entries = tuple(self._entries)
                matrix = np.stack([e.vector for e in entries]) if entries else np.zeros((0, self._dimensions), dtype=np.float32)
                frequency: Counter = Counter()
                for e in entries:
                    frequency.update(e.terms.keys())
                average = (sum(e.length for e in entries) / len(entries)) if entries else 0.0
                self._snapshot = _Snapshot(entries, matrix, dict(frequency), average)
            return self._snapshot

    def search(self, query_vector: np.ndarray, query_tokens: list[str], allowed: Callable[[T], bool], top_n: int) -> list[Candidate[T]]:
        """The best `top_n` allowed passages by meaning, plus the best `top_n` by exact words (both lists merged)."""
        snap = self._current()
        rows = [i for i, e in enumerate(snap.entries) if allowed(e.item)]   # permission filter before ANY scoring
        if not rows:
            return []
        dense = snap.matrix[rows] @ np.asarray(query_vector, dtype=np.float32)
        keyword = np.array([self._bm25(snap, snap.entries[i], query_tokens) for i in rows], dtype=np.float32)

        dense_order = list(np.argsort(-dense, kind="stable")[:top_n])
        keyword_order = [j for j in np.argsort(-keyword, kind="stable")[:top_n] if keyword[j] > 0]
        dense_rank = {j: r + 1 for r, j in enumerate(dense_order)}
        keyword_rank = {j: r + 1 for r, j in enumerate(keyword_order)}
        picked = list(dict.fromkeys(dense_order + keyword_order))
        return [Candidate(snap.entries[rows[j]].item, float(dense[j]), float(keyword[j]), dense_rank.get(j), keyword_rank.get(j))
                for j in picked]

    def _bm25(self, snap: _Snapshot, entry: _Entry, query_tokens: list[str]) -> float:
        if not query_tokens or not entry.length:
            return 0.0
        total = len(snap.entries)
        score = 0.0
        for word in set(query_tokens):
            tf = entry.terms.get(word, 0)
            if not tf:
                continue
            df = snap.document_frequency.get(word, 0)
            idf = math.log(1 + (total - df + 0.5) / (df + 0.5))
            norm = tf + self._k1 * (1 - self._b + self._b * entry.length / (snap.average_length or 1))
            score += idf * tf * (self._k1 + 1) / norm
        return score
