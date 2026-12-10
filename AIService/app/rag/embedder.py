"""Turn text into a vector. The chat only needs `embed()`, so a neural model can replace this class later."""
import hashlib
import math
import re
from typing import Protocol

_WORD = re.compile(r"\w+", re.UNICODE)   # works for English and Arabic letters
_STOP = frozenset(
    "a an and are as at be by for from has have how i in is it of on or that the this to was what when where which who "
    "will with you your can do does we our if not no yes".split()
)


class Embedder(Protocol):
    dimensions: int

    def embed(self, text: str) -> list[float]: ...


class HashingEmbedder:
    """
    Feature hashing: each word (and each pair of neighbouring words) is hashed into one of `dimensions` slots, the slot
    counts are damped with log(1 + count) and the vector is scaled to length 1. No download, no GPU, same result every run.
    It matches words, not meanings: "pothole" will not find "hole in the road". That is the trade-off for a tiny start;
    swap in a neural embedder (same `embed` method) when the documents grow.
    """

    def __init__(self, dimensions: int = 1024):
        self.dimensions = dimensions

    def embed(self, text: str) -> list[float]:
        words = [_stem(w) for w in _WORD.findall(text.lower()) if w not in _STOP and len(w) > 1]
        features = words + [f"{a}_{b}" for a, b in zip(words, words[1:])]
        counts: dict[int, int] = {}
        for feature in features:
            slot = int.from_bytes(hashlib.blake2b(feature.encode(), digest_size=4).digest(), "big") % self.dimensions
            counts[slot] = counts.get(slot, 0) + 1
        vector = [0.0] * self.dimensions
        for slot, count in counts.items():
            vector[slot] = math.log1p(count)
        length = math.sqrt(sum(v * v for v in vector))
        return [v / length for v in vector] if length else vector


def _stem(word: str) -> str:
    """Very light English stemming so 'reports', 'reported' and 'report' meet."""
    for suffix in ("ing", "ed", "es", "s"):
        if word.endswith(suffix) and len(word) - len(suffix) >= 3:
            return word[: -len(suffix)]
    return word
