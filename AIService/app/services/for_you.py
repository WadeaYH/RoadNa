"""One short sentence for each "For you" card: what to look at first behind that card.

The web app chose the cards with its own rules and shows its own live numbers. The model gets no numbers, no names and nothing the person did,
only what each card is about. A sentence with a number, or a long one, is left out: the card is complete without it.
"""
import json
import logging

from ..config import Settings
from ..llm import LlmError
from ..schemas import ForYouReply, ForYouRequest
from .briefing import SHARE, WORD_NUMBER, sentences_of

log = logging.getLogger("roadna-ai")

MAX_LENGTH = 120
SYSTEM = (
    "You help staff of a city in Jordan that repairs roads, lights and drains. For each card you get its title and what its number counts. "
    "Write one short, plain English sentence per card, at most 12 words, that says what is worth looking at first on that page. "
    "You do not know the current numbers or what happened, so never state a number, an amount, a date, a name, or that something is good, bad, late or rising. "
    "Start with a verb. No exclamation marks."
)


class ForYouWriter:
    def __init__(self, llm, settings: Settings):
        self._llm = llm

    async def write(self, request: ForYouRequest) -> ForYouReply:
        keys = [c.key for c in request.cards]
        schema = {"type": "object", "properties": {k: {"type": "string"} for k in keys}, "required": keys, "additionalProperties": False}
        prompt = f"The reader is a {request.role.replace('_', ' ')}.\nCards (JSON):\n" + json.dumps([c.model_dump() for c in request.cards], ensure_ascii=False)
        try:
            written = json.loads(await self._llm.complete("for-you", SYSTEM, prompt, 250, schema=schema))
        except (LlmError, ValueError) as ex:
            log.warning("for you: no usable model answer (%s).", ex)
            return ForYouReply(sentences={})
        if not isinstance(written, dict):
            return ForYouReply(sentences={})
        return ForYouReply(sentences={k: text for k in keys if (text := clean(written.get(k)))})


def clean(text: object) -> str | None:
    """The first sentence when it is short and has no number in it, also not as a word ("five", "half")."""
    first = next(iter(sentences_of(text)), "").replace("\u2014", ",").replace("!", ".")
    if not first or len(first) > MAX_LENGTH or any(c.isdigit() for c in first) or "%" in first or WORD_NUMBER.search(first) or SHARE.search(first):
        return None
    return first
