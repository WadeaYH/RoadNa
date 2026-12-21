"""The document store: reads text files from data/<municipalityId>/ (one city) and data/shared/ (every city), takes the
documents the web app pushes (managed.py), cuts them into passages, embeds them and keeps them in the passage index.

A file may start with a small header to say who may read it (default: every staff role):

    ---
    title: Budget rules
    roles: manager, admin
    ---
    The text...

Each passage is embedded together with its document title and heading trail ("Budget rules, Greater Irbid / Transfers"),
so a short passage still carries what it is about. The chat shows only the passage text itself.
"""
import logging
import re
from dataclasses import dataclass
from pathlib import Path

from ..roles import STAFF_ROLES, normalize_role
from .chunker import chunk
from .embedder import Embedder
from .text import tokens
from .vector_index import Candidate, PassageIndex

log = logging.getLogger("roadna-ai.rag")

MAX_PASSAGE_CHARS = 900
OVERLAP_CHARS = 160
_FILE_TYPES = {".md", ".txt"}


@dataclass(frozen=True)
class Passage:
    cities: frozenset[int] | None   # the cities that may read it; None = shared by every city
    roles: frozenset[str]
    title: str
    text: str
    source: str                     # file name (or "managed:<id>"), for logs
    document_id: int | None = None  # set for documents the web app manages (see managed.py); None for hand-made files
    section: str = ""               # heading trail inside the document, "" before the first heading
    position: int = 0               # 0 = first passage of its document

    @property
    def document_key(self) -> str:
        """One key per document, to limit how many passages of the same document one answer uses."""
        return f"managed:{self.document_id}" if self.document_id is not None else f"{self.source}|{self.title}"

    @property
    def heading(self) -> str:
        return f"{self.title} / {self.section}" if self.section else self.title

    def embedding_text(self) -> str:
        return f"{self.heading}\n{self.text}"


class DocumentStore:
    def __init__(self, embedder: Embedder):
        self.embedder = embedder
        self._index: PassageIndex[Passage] = PassageIndex(embedder.dimensions)

    def __len__(self) -> int:
        return len(self._index)

    def passages(self) -> list[Passage]:
        return self._index.items()

    def load_folder(self, data_dir: Path) -> None:
        if not data_dir.is_dir():
            log.warning("Document folder %s does not exist: the chat will have nothing to read.", data_dir)
            return
        for folder in sorted(p for p in data_dir.iterdir() if p.is_dir()):
            if folder.name == "managed":
                continue   # documents the web app pushes: loaded by ManagedDocuments, not as files to read by hand
            if folder.name == "shared":
                city = None
            elif folder.name.isdigit() and int(folder.name) > 0:
                city = int(folder.name)
            else:
                log.warning("Skipping %s: folders must be named shared or a municipality id (1, 2, ...).", folder)
                continue
            for file in sorted(f for f in folder.rglob("*") if f.suffix.lower() in _FILE_TYPES):
                self.add_document(city, file.name, file.read_text(encoding="utf-8"))
        log.info("Document store ready: %d passages (embedder %s).", len(self), self.embedder.name)

    def add_document(self, municipality_id: int | None, source: str, content: str) -> int:
        header, body = _split_header(content)
        title = header.get("title") or Path(source).stem.replace("-", " ").replace("_", " ")
        roles = _parse_roles(header.get("roles"), source)
        cities = None if municipality_id is None else frozenset({municipality_id})
        return self._add([Passage(cities, roles, title, c.text, source, None, c.section, n) for n, c in enumerate(_chunks(body))])

    def add_managed(self, document_id: int, cities: frozenset[int] | None, roles: frozenset[str], title: str, text: str) -> int:
        """A document the web app manages, for some cities (None = every city). Its roles come from the web app (no file header is read). Returns the passage count."""
        source = f"managed:{document_id}"
        return self._add([Passage(cities, roles, title, c.text, source, document_id, c.section, n) for n, c in enumerate(_chunks(text))])

    def _add(self, passages: list[Passage]) -> int:
        if not passages:
            return 0
        texts = [p.embedding_text() for p in passages]
        self._index.add_many(passages, self.embedder.embed_passages(texts), [tokens(t) for t in texts])
        return len(passages)

    def remove_managed(self, document_id: int | None = None) -> int:
        """Takes one managed document out of the index (or all of them when no id is given). Returns the passages removed."""
        return self._index.remove_where(lambda p: p.document_id is not None and (document_id is None or p.document_id == document_id))

    def adopt(self, other: "DocumentStore") -> None:
        """Takes over everything `other` holds in one step (hot reload: build the new store aside, then swap)."""
        self._index = other._index

    def candidates(self, municipality_id: int, role: str, question: str, top_n: int) -> list[Candidate[Passage]]:
        """Passages this city and this role may read that match the question by meaning or by words.
        Everything else is filtered out BEFORE scoring."""
        role = normalize_role(role)

        def allowed(p: Passage) -> bool:
            return (p.cities is None or municipality_id in p.cities) and role in p.roles

        return self._index.search(self.embedder.embed_query(question), tokens(question), allowed, top_n)

    def search(self, municipality_id: int, role: str, question: str, top_k: int, min_score: float) -> list[tuple[float, Passage]]:
        """Simple search without the reranker: allowed passages whose meaning score is at least min_score, best first."""
        found = [c for c in self.candidates(municipality_id, role, question, max(top_k, 20)) if c.dense >= min_score]
        found.sort(key=lambda c: c.dense, reverse=True)
        return [(c.dense, c.item) for c in found[:top_k]]


def _chunks(body: str):
    return chunk(body, MAX_PASSAGE_CHARS, OVERLAP_CHARS)


def _split_header(content: str) -> tuple[dict[str, str], str]:
    match = re.match(r"\A---\s*\n(.*?)\n---\s*\n", content, re.DOTALL)
    if not match:
        return {}, content
    header = {}
    for line in match.group(1).splitlines():
        key, _, value = line.partition(":")
        if value:
            header[key.strip().lower()] = value.strip()
    return header, content[match.end():]


def _parse_roles(value: str | None, source: str) -> frozenset[str]:
    if not value or value.strip().lower() in ("all", "staff"):
        return frozenset(STAFF_ROLES)
    roles = frozenset(normalize_role(r) for r in value.split(",") if r.strip())
    unknown = roles - set(STAFF_ROLES)
    if unknown:
        raise ValueError(f"{source}: unknown role(s) {sorted(unknown)}. Allowed: {', '.join(STAFF_ROLES)}.")
    return roles
