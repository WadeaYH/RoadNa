"""Documents the web app manages (the super admin's AI documents page).

The web database is the source of truth. The web app pushes the ACTIVE documents here over HTTP and this service keeps a
copy as one small JSON file per document in data/managed/, so a restart still has them. This service never touches a database.
A blocked or deleted document is simply not here, so the chat can never read it.
"""
import json
import logging
import os
import threading
from pathlib import Path

from pydantic import BaseModel, Field, field_validator, model_validator

from ..roles import STAFF_ROLES, normalize_role
from .store import DocumentStore

log = logging.getLogger("roadna-ai.managed")

MAX_TEXT_CHARS = 2_000_000


class DocumentBody(BaseModel):
    """One document as the web app sends it. `version` changes whenever the document does; the web app compares it."""
    title: str = Field(min_length=1, max_length=200)
    municipality_ids: list[int] = Field(default_factory=list, alias="municipalityIds", max_length=500)   # empty = every city
    roles: list[str] = Field(min_length=1, max_length=len(STAFF_ROLES))
    text: str = Field(min_length=1, max_length=MAX_TEXT_CHARS)
    version: str = Field(min_length=1, max_length=40)

    model_config = {"populate_by_name": True}

    @model_validator(mode="before")
    @classmethod
    def one_city_copies(cls, data):
        """Copies saved before a document could have several cities have "municipalityId": one city, or null for every city."""
        if isinstance(data, dict) and "municipalityId" in data and "municipalityIds" not in data and "municipality_ids" not in data:
            one = data["municipalityId"]
            data = {k: v for k, v in data.items() if k != "municipalityId"} | {"municipalityIds": [] if one is None else [one]}
        return data

    @field_validator("municipality_ids")
    @classmethod
    def real_cities(cls, value: list[int]) -> list[int]:
        if any(city < 1 for city in value):
            raise ValueError("city ids start at 1.")
        return sorted(set(value))

    @field_validator("roles")
    @classmethod
    def only_staff_roles(cls, value: list[str]) -> list[str]:
        roles = sorted({normalize_role(r) for r in value})
        unknown = [r for r in roles if r not in STAFF_ROLES]
        if unknown:
            raise ValueError(f"unknown role(s) {unknown}. Allowed: {', '.join(STAFF_ROLES)}.")
        return roles


class ManagedDocument(DocumentBody):
    """A document with its id (the id is in the address when one document is sent, and in the body when many are)."""
    id: int = Field(ge=1)


class ManagedDocuments:
    def __init__(self, store: DocumentStore, folder: Path):
        self._store = store
        self._folder = folder
        self._lock = threading.Lock()   # one change at a time; searches never wait (see PassageIndex)
        self._held: dict[int, ManagedDocument] = {}

    def __len__(self) -> int:
        return len(self._held)

    def load(self) -> None:
        """Reads the saved copies at start-up. A broken file is skipped with a warning, never fatal."""
        if not self._folder.is_dir():
            return
        with self._lock:
            for file in sorted(self._folder.glob("*.json")):
                try:
                    document = ManagedDocument.model_validate_json(file.read_text(encoding="utf-8"))
                except Exception as error:   # noqa: BLE001 - any unreadable copy is skipped; the web app sends it again on sync
                    log.warning("Skipping %s: %s", file.name, error)
                    continue
                self._index(document)
        log.info("Managed documents loaded: %d.", len(self._held))

    def adopt(self, other: "ManagedDocuments") -> None:
        """Takes over what a freshly loaded copy holds (used by the hot reload, after the store itself was swapped)."""
        with self._lock:
            self._held = other._held

    def held(self) -> "list[dict]":
        return [{"id": d.id, "title": d.title, "version": d.version} for d in sorted(self._held.values(), key=lambda d: d.id)]

    def put(self, document: ManagedDocument) -> int:
        """Adds or replaces one document. Returns its passage count."""
        with self._lock:
            self._write(document)
            return self._index(document)

    def delete(self, document_id: int) -> bool:
        """Removes one document. False when it was not here."""
        with self._lock:
            existed = self._held.pop(document_id, None) is not None
            self._store.remove_managed(document_id)
            (self._folder / f"{document_id}.json").unlink(missing_ok=True)
            return existed

    def replace_all(self, documents: list[ManagedDocument]) -> int:
        """Makes this service hold exactly these documents. Returns the passage count."""
        ids = [d.id for d in documents]
        if len(ids) != len(set(ids)):
            raise ValueError("Two documents have the same id.")
        with self._lock:
            self._store.remove_managed()
            self._held.clear()
            for document in documents:
                self._write(document)
                self._index(document)
            for file in self._folder.glob("*.json"):
                if file.stem.isdigit() and int(file.stem) not in set(ids):
                    file.unlink(missing_ok=True)
            return sum(1 for _ in self._held)

    def _index(self, document: ManagedDocument) -> int:
        self._store.remove_managed(document.id)
        self._held[document.id] = document
        cities = frozenset(document.municipality_ids) or None   # no cities chosen = every city
        return self._store.add_managed(document.id, cities, frozenset(document.roles), document.title, document.text)

    def _write(self, document: ManagedDocument) -> None:
        """Saves the copy with a temporary file and a rename, so a crash never leaves a half-written file."""
        self._folder.mkdir(parents=True, exist_ok=True)
        target = self._folder / f"{document.id}.json"
        temp = target.with_suffix(".tmp")
        temp.write_text(json.dumps(document.model_dump(by_alias=True), ensure_ascii=False), encoding="utf-8")
        os.replace(temp, target)
