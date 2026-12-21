"""Remembers passage vectors on disk, so a restart or a reload does not embed every passage again.

The key is a hash of (embedder name, text): changing the model or the text simply misses the cache, it never returns a
vector from another model. The cache is one SQLite file (Python's own sqlite3, nothing to install). Deleting it is safe:
the next start embeds again. Questions are kept only in memory (the last 512), which helps the chat's starter questions.
"""
import hashlib
import logging
import sqlite3
import threading
from collections import OrderedDict
from pathlib import Path

import numpy as np

log = logging.getLogger("roadna-ai.embedder")


class CachedEmbedder:
    def __init__(self, inner, path: Path):
        self._inner = inner
        self.name = inner.name
        self.dimensions = inner.dimensions
        self.relevance_floor = inner.relevance_floor
        path.parent.mkdir(parents=True, exist_ok=True)
        self._lock = threading.Lock()
        self._db = sqlite3.connect(str(path), check_same_thread=False)
        self._db.execute("CREATE TABLE IF NOT EXISTS vector (key TEXT PRIMARY KEY, data BLOB NOT NULL)")
        self._db.commit()
        self.hits = 0
        self.misses = 0
        self._queries: OrderedDict[str, np.ndarray] = OrderedDict()
        self._query_limit = 512

    def _key(self, text: str) -> str:
        return hashlib.sha256(f"{self.name}\n{text}".encode()).hexdigest()

    def embed_passages(self, texts: list[str]) -> np.ndarray:
        if not texts:
            return np.zeros((0, self.dimensions), dtype=np.float32)
        keys = [self._key(t) for t in texts]
        with self._lock:
            found = {}
            for start in range(0, len(keys), 500):
                part = keys[start:start + 500]
                rows = self._db.execute(f"SELECT key, data FROM vector WHERE key IN ({','.join('?' * len(part))})", part)
                found.update({k: np.frombuffer(d, dtype=np.float32) for k, d in rows})
        missing = [i for i, k in enumerate(keys) if k not in found or found[k].shape[0] != self.dimensions]
        if missing:
            fresh = self._inner.embed_passages([texts[i] for i in missing])
            with self._lock:
                self._db.executemany("INSERT OR REPLACE INTO vector (key, data) VALUES (?, ?)",
                                     [(keys[i], fresh[n].astype(np.float32).tobytes()) for n, i in enumerate(missing)])
                self._db.commit()
            for n, i in enumerate(missing):
                found[keys[i]] = fresh[n]
        self.hits += len(texts) - len(missing)
        self.misses += len(missing)
        return np.stack([found[k] for k in keys]).astype(np.float32)

    def embed_query(self, text: str) -> np.ndarray:
        with self._lock:
            known = self._queries.get(text)
            if known is not None:
                self._queries.move_to_end(text)
                return known
        vector = self._inner.embed_query(text)
        with self._lock:
            self._queries[text] = vector
            if len(self._queries) > self._query_limit:
                self._queries.popitem(last=False)
        return vector
