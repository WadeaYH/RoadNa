"""Text clean-up shared by keyword search and the word-matching embedder: one normal form for English and Arabic.

Arabic is written in many forms that mean the same word (أ إ آ ا, ى ي, ة ه, with or without short-vowel marks),
so every form is mapped to one before words are compared. Light stemming then lets "reports" meet "report" and
"الشارع" meet "شارع". It is deliberately simple: the embedding model handles meaning; this handles exact words.
"""
import re

_WORD = re.compile(r"\w+", re.UNICODE)
_AR_MARKS = re.compile(r"[\u0610-\u061A\u064B-\u065F\u0670\u06D6-\u06ED\u0640]")   # short vowels, shadda, tatweel ...
_AR_FORMS = str.maketrans({"أ": "ا", "إ": "ا", "آ": "ا", "ٱ": "ا", "ى": "ي", "ة": "ه", "ؤ": "و", "ئ": "ي"})
_DIGITS = str.maketrans("٠١٢٣٤٥٦٧٨٩۰۱۲۳۴۵۶۷۸۹", "01234567890123456789")

STOP_WORDS = frozenset(
    # English
    "a an and are as at be by for from has have how i in is it of on or that the this to was what when where which who "
    "will with you your can do does we our if not no yes there their they them its than then so must should would could "
    "into about after before any all each per may also been being did done".split()
    # Arabic (already in normal form: no hamza on alef, ه for ة, ي for ى)
    + "في من علي الي عن ما ماذا هل كيف متي اين هو هي هذا هذه ذلك تلك التي الذي الذين ان او و لا لم لن مع كل عند ثم قد "
      "انا نحن انت هم كان كانت يكون به بها له لها لي فيه فيها".split()
)

_AR_PREFIXES = ("وبال", "وال", "بال", "كال", "فال", "لل", "ال")
_AR_SUFFIXES = ("ات", "ون", "ين", "ان", "ها", "ية", "يه")


def normalize(text: str) -> str:
    """Lower case, Arabic marks removed, Arabic letter forms and digits unified."""
    return _AR_MARKS.sub("", text.lower()).translate(_AR_FORMS).translate(_DIGITS)


def stem(word: str) -> str:
    """Very light stemming, enough for exact-word search to meet plurals and the Arabic article."""
    if word.isascii():
        if word.endswith("ies") and len(word) > 4:      # priorities -> priority
            return word[:-3] + "y"
        for suffix in ("ing", "ed", "es", "s"):
            if word.endswith(suffix) and len(word) - len(suffix) >= 3:
                return word[: -len(suffix)]
        return word
    for prefix in _AR_PREFIXES:
        if word.startswith(prefix) and len(word) - len(prefix) >= 3:
            word = word[len(prefix):]
            break
    for suffix in _AR_SUFFIXES:
        if word.endswith(suffix) and len(word) - len(suffix) >= 3:
            return word[: -len(suffix)]
    return word


def tokens(text: str) -> list[str]:
    """The words that matter, in normal form and stemmed. Stop words and single letters are dropped."""
    return [stem(w) for w in _WORD.findall(normalize(text)) if len(w) > 1 and w not in STOP_WORDS]
