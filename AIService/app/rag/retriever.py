"""Retrieval: from a question to the few passages the model may answer from.

1. Candidates: the allowed passages (city + role, checked before scoring) that are best by meaning and best by words.
2. Relevance gate (only when there is no reranker): a candidate must be close enough in meaning (the embedder's own
   floor) or share real words with the question (BM25 at least `keyword_floor`). With a reranker, step 4 decides instead:
   it is far better at it, and an Arabic question about an English document can have a low meaning score but still match.
3. Fusion: the two rankings are merged with Reciprocal Rank Fusion (1 / (60 + rank) from each list): a passage high in
   both lists wins, and neither score scale has to be tuned against the other.
4. Rerank: a cross-encoder re-reads the question with each of the top candidates and re-orders them. A candidate below
   `rerank_floor`, or far below the best one (more than `rerank_margin`), is dropped. Nothing left = "not found", and the
   model is not called at all. The floor was set from eval/retrieval.jsonl: real answers scored -6.2 and up, off-topic
   questions -7.2 and down, with bge-reranker-v2-m3.
5. Variety: at most `per_document` passages from one document, then the top `top_k`.
"""
import logging
import re
from dataclasses import dataclass

import numpy as np

from .reranker import Reranker
from .store import DocumentStore, Passage

log = logging.getLogger("roadna-ai.retriever")

_SENTENCE_END = re.compile(r"(?<=[.!?؟۔])\s+")


@dataclass(frozen=True)
class Hit:
    passage: Passage
    dense: float
    keyword: float
    fused: float
    rerank: float | None = None


@dataclass(frozen=True)
class RetrievalSettings:
    top_k: int = 5
    candidates: int = 20
    per_document: int = 2
    rrf_k: int = 60
    keyword_floor: float = 1.5
    rerank_margin: float = 6.0
    rerank_floor: float = -6.8


class Retriever:
    def __init__(self, store: DocumentStore, reranker: Reranker | None, settings: RetrievalSettings | None = None):
        self._store = store
        self._reranker = reranker
        self._s = settings or RetrievalSettings()

    @property
    def reranker_name(self) -> str:
        return self._reranker.name if self._reranker else "none"

    def best_sentences(self, question: str, passage: Passage, count: int = 3) -> str:
        """The sentences of one passage that answer the question best, kept in their original order.
        Used when the model cannot answer: a short exact quote is better than the first lines of a long passage."""
        sentences = [s.strip() for s in _SENTENCE_END.split(" ".join(passage.text.split())) if len(s.strip()) > 3]
        if len(sentences) <= count:
            return " ".join(sentences)
        try:
            if self._reranker is not None:
                scores = self._reranker.score(question, sentences)
            else:
                embedder = self._store.embedder
                scores = list(embedder.embed_passages(sentences) @ embedder.embed_query(question))
        except Exception as error:   # noqa: BLE001 - fall back to the start of the passage
            log.warning("Could not pick sentences, quoting the start instead: %s", error)
            return " ".join(sentences[:count])
        keep = sorted(int(i) for i in np.argsort(-np.asarray(scores, dtype=np.float32), kind="stable")[:count])
        return " ".join(sentences[i] for i in keep)

    def search(self, municipality_id: int, role: str, question: str) -> list[Hit]:
        s = self._s
        floor = self._store.embedder.relevance_floor
        candidates = self._store.candidates(municipality_id, role, question, s.candidates)
        if self._reranker is None:
            candidates = [c for c in candidates if c.dense >= floor or c.keyword >= s.keyword_floor]
        relevant = candidates
        if not relevant:
            return []

        hits = [Hit(c.item, c.dense, c.keyword,
                    (1 / (s.rrf_k + c.dense_rank) if c.dense_rank else 0.0) + (1 / (s.rrf_k + c.keyword_rank) if c.keyword_rank else 0.0))
                for c in relevant]
        hits.sort(key=lambda h: h.fused, reverse=True)
        hits = hits[: s.candidates]

        if self._reranker is not None:
            try:
                scores = self._reranker.score(question, [h.passage.embedding_text() for h in hits])
            except Exception as error:   # noqa: BLE001 - a broken reranker must never break the chat: keep the fused order
                log.warning("Reranker failed, using the fused order: %s", error)
            else:
                hits = sorted((Hit(h.passage, h.dense, h.keyword, h.fused, r) for h, r in zip(hits, scores)),
                              key=lambda h: h.rerank, reverse=True)
                cut = max(s.rerank_floor, hits[0].rerank - s.rerank_margin)
                hits = [h for h in hits if h.rerank >= cut]
                if not hits:
                    return []

        picked: list[Hit] = []
        per_document: dict[str, int] = {}
        for hit in hits:
            key = hit.passage.document_key
            if per_document.get(key, 0) >= s.per_document:
                continue
            per_document[key] = per_document.get(key, 0) + 1
            picked.append(hit)
            if len(picked) == s.top_k:
                break
        return picked
