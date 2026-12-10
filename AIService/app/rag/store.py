"""The document store: reads text files from data/<municipalityId>/ (one city) and data/shared/ (every city),
cuts them into passages, embeds them and keeps them in a vector index.

A file may start with a small header to say who may read it (default: every staff role):

    ---
    title: Budget rules
    roles: manager, admin
    ---
    The text...
"""
import logging
import re
from dataclasses import dataclass
from pathlib import Path

from ..roles import STAFF_ROLES, normalize_role
from .embedder import Embedder
from .vector_index import VectorIndex

log = logging.getLogger("roadna-ai.rag")

MAX_PASSAGE_CHARS = 700
_FILE_TYPES = {".md", ".txt"}


@dataclass(frozen=True)
class Passage:
    municipality_id: int | None   # None = shared by every city
    roles: frozenset[str]
    title: str
    text: str
    source: str                   # file name, for the "Sources" line


class DocumentStore:
    def __init__(self, embedder: Embedder):
        self._embedder = embedder
        self._index: VectorIndex[Passage] = VectorIndex()

    def __len__(self) -> int:
        return len(self._index)

    def load_folder(self, data_dir: Path) -> None:
        if not data_dir.is_dir():
            log.warning("Document folder %s does not exist: the chat will have nothing to read.", data_dir)
            return
        for folder in sorted(p for p in data_dir.iterdir() if p.is_dir()):
            if folder.name == "shared":
                city = None
            elif folder.name.isdigit() and int(folder.name) > 0:
                city = int(folder.name)
            else:
                log.warning("Skipping %s: folders must be named shared or a municipality id (1, 2, ...).", folder)
                continue
            for file in sorted(f for f in folder.rglob("*") if f.suffix.lower() in _FILE_TYPES):
                self.add_document(city, file.name, file.read_text(encoding="utf-8"))
        log.info("Document store ready: %d passages.", len(self))

    def add_document(self, municipality_id: int | None, source: str, content: str) -> None:
        header, body = _split_header(content)
        title = header.get("title") or Path(source).stem.replace("-", " ").replace("_", " ")
        roles = _parse_roles(header.get("roles"), source)
        for chunk in _chunk(body):
            passage = Passage(municipality_id, roles, title, chunk, source)
            self._index.add(self._embedder.embed(f"{title}\n{chunk}"), passage)

    def search(self, municipality_id: int, role: str, question: str, top_k: int, min_score: float) -> list[tuple[float, Passage]]:
        """Passages this city and this role may read, best first. Everything else is filtered out BEFORE scoring."""
        role = normalize_role(role)

        def allowed(p: Passage) -> bool:
            return p.municipality_id in (None, municipality_id) and role in p.roles

        found = self._index.search(self._embedder.embed(question), top_k, allowed)
        return [(score, p) for score, p in found if score >= min_score]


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


def _chunk(body: str) -> list[str]:
    """Paragraphs are packed together up to MAX_PASSAGE_CHARS; a heading starts a new passage and stays on top of it."""
    chunks: list[str] = []
    heading, current = "", ""
    for paragraph in (p.strip() for p in re.split(r"\n\s*\n", body)):
        if not paragraph:
            continue
        if paragraph.startswith("#"):
            if current:
                chunks.append(current)
            heading, current = paragraph.lstrip("# ").strip(), ""
            continue
        if current and len(current) + len(paragraph) > MAX_PASSAGE_CHARS:
            chunks.append(current)
            current = ""
        current = f"{current}\n\n{paragraph}" if current else (f"{heading}: {paragraph}" if heading else paragraph)
    if current:
        chunks.append(current)
    return chunks
