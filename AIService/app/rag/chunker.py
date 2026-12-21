"""Cuts a document into passages ("chunks") the search can return one by one.

Rules, in order:
- Headings (# to ######) start a new passage. The heading trail ("Crew steps > Photos") stays with every passage under it,
  so a passage still says what it is about when it is read alone.
- Paragraphs are packed together up to `max_chars`. A paragraph longer than that is split at sentence ends
  (English . ! ? and Arabic ؟ ۔). A single sentence longer than that is split at spaces.
- Inside one section, a new passage starts with the last sentence of the previous one (up to `overlap_chars`),
  so a rule that runs across the cut is still found whole in at least one passage. No overlap across headings.
"""
import re
from dataclasses import dataclass

_HEADING = re.compile(r"^(#{1,6})\s+(.+?)\s*#*\s*$")
_SENTENCE_END = re.compile(r"(?<=[.!?؟۔])\s+")


@dataclass(frozen=True)
class Chunk:
    section: str   # the heading trail, "" before the first heading
    text: str


def chunk(body: str, max_chars: int = 900, overlap_chars: int = 160) -> list[Chunk]:
    chunks: list[Chunk] = []
    trail: list[tuple[int, str]] = []          # (level, heading) from the top
    blocks: list[str] = []                     # the paragraphs of the current section

    def flush() -> None:
        section = " > ".join(h for _, h in trail)
        chunks.extend(Chunk(section, text) for text in _pack(blocks, max_chars, overlap_chars))
        blocks.clear()

    for paragraph in _paragraphs(body):
        heading = _HEADING.match(paragraph) if "\n" not in paragraph else None
        if heading:
            flush()
            level = len(heading.group(1))
            trail[:] = [(lv, h) for lv, h in trail if lv < level] + [(level, heading.group(2).strip())]
        else:
            blocks.append(paragraph)
    flush()
    return chunks


def _paragraphs(body: str) -> list[str]:
    """Blank lines separate paragraphs; a heading line is always its own paragraph."""
    out: list[str] = []
    for block in re.split(r"\n\s*\n", body.replace("\r\n", "\n")):
        lines = [line.rstrip() for line in block.strip().split("\n") if line.strip()]
        current: list[str] = []
        for line in lines:
            if _HEADING.match(line.strip()):
                if current:
                    out.append("\n".join(current))
                    current = []
                out.append(line.strip())
            else:
                current.append(line)
        if current:
            out.append("\n".join(current))
    return out


def _pieces(paragraph: str, max_chars: int) -> list[str]:
    """A paragraph as pieces no longer than max_chars: sentences, and words for a sentence that is still too long."""
    if len(paragraph) <= max_chars:
        return [paragraph]
    pieces: list[str] = []
    for sentence in _SENTENCE_END.split(paragraph):
        while len(sentence) > max_chars:
            cut = sentence.rfind(" ", 0, max_chars)
            cut = cut if cut > max_chars // 2 else max_chars
            pieces.append(sentence[:cut].strip())
            sentence = sentence[cut:].strip()
        if sentence:
            pieces.append(sentence)
    return pieces


def _tail(text: str, overlap_chars: int) -> str:
    """The last sentence(s) of a passage, at most overlap_chars long ("" when even the last sentence is longer)."""
    sentences = _SENTENCE_END.split(text.replace("\n\n", " "))
    tail = ""
    for sentence in reversed(sentences):
        candidate = f"{sentence} {tail}".strip()
        if len(candidate) > overlap_chars:
            break
        tail = candidate
    return tail


def _pack(paragraphs: list[str], max_chars: int, overlap_chars: int) -> list[str]:
    out: list[str] = []
    current = ""
    fresh = True                               # nothing new in `current` beyond the carried-over overlap
    for paragraph in paragraphs:
        for piece in _pieces(paragraph, max_chars):
            joiner = "\n\n" if piece is paragraph else " "
            if current and len(current) + len(joiner) + len(piece) > max_chars:
                out.append(current)
                current = _tail(current, overlap_chars)
                fresh = True
                joiner = " " if current else ""
            current = f"{current}{joiner}{piece}" if current else piece
            fresh = False
    if current and not fresh:
        out.append(current)
    return out
