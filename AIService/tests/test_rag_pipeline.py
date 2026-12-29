"""The RAG pipeline piece by piece: chunking, text clean-up, the hybrid index, fusion, reranking, the vector cache,
the model factory and cited answers. All offline: the word-matching embedder and fake rerankers stand in for the models."""
import json

import httpx
import numpy as np
import pytest

from app.config import Settings
from app.llm import FakeLlmProvider
from app.rag import CachedEmbedder, DocumentStore, HashingEmbedder, NvidiaEmbedder, RetrievalSettings, Retriever, chunk
from app.rag import factory
from app.rag.text import normalize, tokens
from app.rag.vector_index import PassageIndex
from app.schemas import ChatRequest
from app.services.chat import ChatService

ALL = "reviewer, team_member, team_leader, supervisor, manager, admin"


def doc(title, body, roles="all"):
    return f"---\ntitle: {title}\nroles: {roles}\n---\n{body}"


# ---------- chunking ----------

def test_headings_start_passages_and_stay_with_them_as_a_trail():
    body = "Intro line.\n\n# Crew steps\n\nTap On my way.\n\n## Photos\n\nA before photo is needed.\n\n# Close\n\nThe supervisor checks."
    parts = chunk(body, max_chars=900)
    assert [(c.section, c.text) for c in parts] == [
        ("", "Intro line."),
        ("Crew steps", "Tap On my way."),
        ("Crew steps > Photos", "A before photo is needed."),
        ("Close", "The supervisor checks."),
    ]


def test_long_text_is_cut_at_sentence_ends_with_an_overlap_and_never_too_long():
    sentences = [f"Rule number {i} says crews must report on time." for i in range(40)]
    parts = chunk(" ".join(sentences), max_chars=300, overlap_chars=120)
    assert len(parts) > 3
    assert all(len(c.text) <= 300 for c in parts)
    for before, after in zip(parts, parts[1:]):
        last_sentence = before.text.split(". ")[-1]
        assert last_sentence.rstrip(".") in after.text[:130]          # the next passage repeats the end of the one before
    joined = " ".join(c.text for c in parts)
    assert all(s.rstrip(".") in joined for s in sentences)            # nothing is lost


def test_arabic_sentences_are_cut_at_arabic_question_marks_too():
    body = " ".join(["هل يجب على الفريق رفع صورة قبل العمل؟"] * 30)
    parts = chunk(body, max_chars=200, overlap_chars=0)
    assert len(parts) > 1 and all(c.text.endswith("؟") for c in parts)


def test_no_overlap_crosses_a_heading():
    parts = chunk("# A\n\nFirst rule. Second rule.\n\n# B\n\nThird rule.", max_chars=900, overlap_chars=200)
    assert parts[1].section == "B" and parts[1].text == "Third rule."


# ---------- text clean-up ----------

def test_arabic_forms_marks_and_digits_are_unified():
    assert normalize("إنارة") == normalize("انارة") == normalize("أنارة")
    assert normalize("مُعطّلة") == "معطله"
    assert normalize("٤٨ ساعة") == "48 ساعه"


def test_tokens_drop_stop_words_and_stem_lightly():
    assert tokens("How are the reports handled?") == ["report", "handl"]
    assert tokens("الشارع في المدينة") == tokens("شارع مدينه")


# ---------- hybrid index ----------

def test_permission_filter_runs_before_any_scoring():
    index = PassageIndex(4)
    index.add_many(["mine", "theirs"], np.eye(4, dtype=np.float32)[:2], [["manhole"], ["manhole"]])
    seen = []

    def allowed(item):
        seen.append(item)
        return item == "mine"

    found = index.search(np.array([1, 0, 0, 0], dtype=np.float32), ["manhole"], allowed, 5)
    assert [c.item for c in found] == ["mine"]
    assert sorted(seen) == ["mine", "theirs"]   # every item was checked, only the allowed one was scored


def test_keyword_search_finds_an_exact_rare_word_the_vectors_miss():
    index = PassageIndex(2)
    vectors = np.array([[1, 0], [0, 1]], dtype=np.float32)
    index.add_many(["manhole rule", "other rule"], vectors, [["manhole", "rule"], ["other", "rule"]])
    found = index.search(np.array([0, 1], dtype=np.float32), ["manhole"], lambda _: True, 5)   # the vector points at "other rule"
    by_item = {c.item: c for c in found}
    assert by_item["manhole rule"].keyword_rank == 1 and by_item["manhole rule"].keyword > 0
    assert by_item["other rule"].dense_rank == 1 and by_item["other rule"].keyword == 0


def test_removing_a_document_keeps_the_rest_searchable():
    index = PassageIndex(2)
    index.add_many([1, 2], np.eye(2, dtype=np.float32), [["a"], ["b"]])
    index.search(np.array([1, 0], dtype=np.float32), ["a"], lambda _: True, 5)   # builds the cached matrix
    assert index.remove_where(lambda item: item == 1) == 1
    assert [c.item for c in index.search(np.array([1, 0], dtype=np.float32), ["a"], lambda _: True, 5)] == [2]


# ---------- retrieval: fusion, rerank, variety ----------

def make_store():
    store = DocumentStore(HashingEmbedder())
    store.add_document(None, "a.md", doc("Pothole rules", "Potholes are patched within 48 hours.\n\n# Night\n\nNight crews patch potholes with lights."))
    store.add_document(None, "b.md", doc("Manhole rules", "An open manhole is a high priority danger for potholes and traffic."))
    store.add_document(None, "c.md", doc("Volunteer policy", "Volunteers sign the policy before helping."))
    store.add_document(2, "d.md", doc("Amman potholes", "In Amman potholes are patched within 24 hours."))
    return store


class FixedReranker:
    name = "fake"

    def __init__(self, scores_by_title):
        self.scores_by_title = scores_by_title
        self.calls = 0

    def score(self, question, passages):
        self.calls += 1
        return [next((v for k, v in self.scores_by_title.items() if k in p), -11.0) for p in passages]


def test_results_respect_city_and_role_and_come_back_fused():
    hits = Retriever(make_store(), None).search(1, "reviewer", "how fast are potholes patched")
    titles = [h.passage.title for h in hits]
    assert "Amman potholes" not in titles                     # another city's document is never even scored
    assert titles[0] == "Pothole rules" and hits[0].fused > 0


def test_unrelated_questions_find_nothing():
    assert Retriever(make_store(), None).search(1, "reviewer", "best pizza topping in town") == []


def test_the_reranker_reorders_and_drops_far_weaker_passages():
    reranker = FixedReranker({"Manhole rules": 3.0, "Pothole rules": -1.0, "Volunteer": -9.0})
    hits = Retriever(make_store(), reranker, RetrievalSettings(rerank_margin=6.0)).search(1, "reviewer", "potholes and manhole traffic danger")
    assert hits[0].passage.title == "Manhole rules" and hits[0].rerank == 3.0
    assert all(h.rerank >= 3.0 - 6.0 for h in hits)


def test_when_the_best_reranked_passage_is_still_weak_the_answer_is_not_found():
    reranker = FixedReranker({})   # everything scores -11
    assert Retriever(make_store(), reranker, RetrievalSettings(rerank_floor=-9.5)).search(1, "reviewer", "potholes patched") == []


def test_a_broken_reranker_falls_back_to_the_fused_order():
    class Broken:
        name = "broken"

        def score(self, question, passages):
            raise RuntimeError("model file missing")

    hits = Retriever(make_store(), Broken()).search(1, "reviewer", "how fast are potholes patched")
    assert hits and hits[0].rerank is None


def test_one_document_gives_at_most_per_document_passages():
    store = DocumentStore(HashingEmbedder())
    body = "\n\n".join(f"# Part {i}\n\nPotholes rule {i}: patch potholes quickly." for i in range(6))
    store.add_document(None, "long.md", doc("Long pothole manual", body))
    store.add_document(None, "short.md", doc("Short pothole note", "Potholes are patched quickly."))
    hits = Retriever(store, None, RetrievalSettings(per_document=2, top_k=5)).search(1, "reviewer", "patch potholes quickly")
    titles = [h.passage.title for h in hits]
    assert titles.count("Long pothole manual") == 2 and "Short pothole note" in titles


def test_arabic_question_finds_arabic_text_written_in_other_letter_forms():
    store = DocumentStore(HashingEmbedder())
    store.add_document(None, "ar.md", doc("انارة الشوارع", "يجب إصلاح إنارة الشارع المعطّلة خلال ٤٨ ساعة."))
    hits = Retriever(store, None).search(1, "reviewer", "متى يتم اصلاح انارة الشارع المعطلة؟")
    assert hits and hits[0].passage.title == "انارة الشوارع"


# ---------- vector cache ----------

class CountingEmbedder(HashingEmbedder):
    def __init__(self, name="counting"):
        super().__init__(16)
        self.name = name
        self.embedded = 0

    def embed_passages(self, texts):
        self.embedded += len(texts)
        return super().embed_passages(texts)


def test_the_cache_embeds_each_passage_once_and_never_mixes_models(tmp_path):
    inner = CountingEmbedder()
    cached = CachedEmbedder(inner, tmp_path / "cache.sqlite3")
    first = cached.embed_passages(["a pothole", "a manhole"])
    again = CachedEmbedder(inner, tmp_path / "cache.sqlite3").embed_passages(["a manhole", "a pothole", "new text"])   # a restart
    assert inner.embedded == 3
    assert np.allclose(first[0], again[1]) and np.allclose(first[1], again[0])
    other = CountingEmbedder("another-model")
    CachedEmbedder(other, tmp_path / "cache.sqlite3").embed_passages(["a pothole"])
    assert other.embedded == 1                                 # a different model never reuses these vectors


def test_a_repeated_question_is_embedded_once(tmp_path):
    class CountingQueries(HashingEmbedder):
        name = "q"
        asked = 0

        def embed_query(self, text):
            self.asked += 1
            return super().embed_query(text)

    inner = CountingQueries(16)
    cached = CachedEmbedder(inner, tmp_path / "cache.sqlite3")
    first = cached.embed_query("how fast are potholes patched")
    assert np.allclose(first, cached.embed_query("how fast are potholes patched"))
    assert inner.asked == 1


# ---------- NVIDIA embeddings ----------

def test_nvidia_embedder_sends_query_and_passage_kinds_and_scales_vectors():
    sent = []

    def handle(request: httpx.Request):
        body = json.loads(request.content)
        sent.append(body["input_type"])
        data = [{"index": i, "embedding": [3.0, 4.0]} for i in reversed(range(len(body["input"])))]
        return httpx.Response(200, json={"data": data})

    embedder = NvidiaEmbedder("m", "k", "https://example.test/v1", 0.3, transport=httpx.MockTransport(handle))
    vectors = embedder.embed_passages(["a", "b"])
    assert sent == ["query", "passage"] and embedder.dimensions == 2
    assert np.allclose(vectors, [[0.6, 0.8], [0.6, 0.8]])


# ---------- factory fallbacks ----------

def test_a_model_that_cannot_load_falls_back_and_says_so(monkeypatch, tmp_path, caplog):
    def broken(*args, **kwargs):
        raise OSError("no internet for the first download")

    monkeypatch.setattr(factory, "FastEmbedEmbedder", broken)
    monkeypatch.setattr(factory, "CrossEncoderReranker", broken)
    settings = Settings(embedder="fastembed", reranker="fastembed", index_dir=tmp_path)
    assert isinstance(factory.build_embedder(settings), HashingEmbedder)
    assert factory.build_reranker(settings) is None
    assert "could not start" in caplog.text


def test_unknown_names_and_none_are_handled():
    assert isinstance(factory.build_embedder(Settings(embedder="magic")), HashingEmbedder)
    assert factory.build_reranker(Settings(reranker="none")) is None


# ---------- cited answers ----------

async def chat(reply, question="How fast are potholes patched?"):
    service = ChatService(FakeLlmProvider({"chat": reply} if reply else {}), FakeLlmProvider(), Retriever(make_store(), None), Settings(llm_timeout_seconds=0.5))
    return (await service.answer(ChatRequest(municipalityId=1, role="reviewer", question=question)))


@pytest.mark.asyncio
async def test_the_sources_are_only_the_parts_the_answer_cites():
    reply = await chat("Within 48 hours [1].")
    assert reply.text == "Within 48 hours [1]."
    assert [(s.number, s.title) for s in reply.sources] == [(1, "Pothole rules")]


@pytest.mark.asyncio
async def test_an_answer_without_citations_lists_every_source_it_was_given():
    reply = await chat("Within 48 hours.")
    assert reply.sources[0].title == "Pothole rules" and [s.number for s in reply.sources] == list(range(1, len(reply.sources) + 1)) and len(reply.sources) > 1


@pytest.mark.asyncio
async def test_titles_with_commas_stay_whole():
    store = DocumentStore(HashingEmbedder())
    store.add_document(None, "x.md", doc("Budget rules, Greater Irbid", "Transfers above 20,000 JOD need the council."))
    service = ChatService(FakeLlmProvider({"chat": "The council [1]."}), FakeLlmProvider(), Retriever(store, None), Settings())
    reply = await service.answer(ChatRequest(municipalityId=1, role="manager", question="who approves transfers above 20,000 JOD"))
    assert [s.title for s in reply.sources] == ["Budget rules, Greater Irbid"]


@pytest.mark.asyncio
async def test_when_the_model_fails_the_quote_is_the_sentences_that_answer():
    store = DocumentStore(HashingEmbedder())
    body = ("Crews wear orange vests. Trucks are washed on Mondays. Rest days are Friday and Saturday. "
            "Paint is bought in spring. Old cones are recycled.")
    store.add_document(None, "w.md", doc("Crew week", body))
    service = ChatService(FakeLlmProvider({"chat": TimeoutError()}), FakeLlmProvider(), Retriever(store, None), Settings())
    text = (await service.answer(ChatRequest(municipalityId=1, role="reviewer", question="which days are rest days for crews"))).text
    quote = text.split("Crew week: ")[1].split("\n")[0]
    assert "Rest days are Friday and Saturday." in quote and "Paint is bought" not in quote
    assert quote.index("Crews wear") < quote.index("Rest days")        # original order is kept


def test_health_says_which_embedder_and_reranker_run(client):
    body = client.get("/health").json()
    assert body["embedder"] == "hashing" and body["reranker"] == "none"
