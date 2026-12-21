"""Measures retrieval on a fixed set of questions, so a change to chunking, models or thresholds can be checked with numbers.

    .venv\\Scripts\\python -m app.rag.evaluate                      # the setup in .env (local models by default)
    .venv\\Scripts\\python -m app.rag.evaluate --embedder hashing --reranker none
    .venv\\Scripts\\python -m app.rag.evaluate --show               # print every question with what it found

Each line of eval/retrieval.jsonl is {"question", "city", "role", "expect"}: `expect` is the document title that should
come first, or null when nothing should be found (off-topic, or a document this role may not read).

Reported:
- hit@1: the expected document is the first result.     hit@5: it is in the results at all (at most 5).
- MRR: average of 1 / position of the expected document (1.0 = always first).
- refusals: questions with expect null that correctly found nothing.
- leaks: questions with expect null that returned something (off-topic answers or, worse, a document the role may not read).
"""
import argparse
import json
import sys
import time
from dataclasses import replace
from pathlib import Path

from ..config import SERVICE_ROOT, load_settings
from .factory import build_embedder, build_reranker
from .retriever import RetrievalSettings, Retriever
from .store import DocumentStore


def run(settings, eval_file: Path, show: bool) -> dict:
    started = time.perf_counter()
    store = DocumentStore(build_embedder(settings))
    store.load_folder(settings.data_dir)
    retriever = Retriever(store, build_reranker(settings), RetrievalSettings(top_k=settings.chat_top_k, candidates=settings.chat_candidates, rerank_floor=settings.rerank_min_score))
    load_seconds = time.perf_counter() - started

    cases = [json.loads(line) for line in eval_file.read_text(encoding="utf-8").splitlines() if line.strip()]
    hit1 = hit5 = 0
    reciprocal = 0.0
    answerable = refusals = leaks = 0
    took = []
    for case in cases:
        t = time.perf_counter()
        hits = retriever.search(case["city"], case["role"], case["question"])
        took.append(time.perf_counter() - t)
        titles = [h.passage.title for h in hits]
        expect = case.get("expect")
        if expect is None:
            ok = not titles
            refusals += ok
            leaks += not ok
        else:
            answerable += 1
            position = titles.index(expect) + 1 if expect in titles else 0
            ok = position == 1
            hit1 += position == 1
            hit5 += position > 0
            reciprocal += 1 / position if position else 0
        if show or not ok:
            mark = "ok  " if ok else "MISS"
            print(f"{mark} [{case['city']}/{case['role']}] {case['question']}\n      expect: {expect}\n      got:    {titles[:3]}")

    took.sort()
    return {
        "embedder": store.embedder.name, "reranker": retriever.reranker_name, "passages": len(store),
        "hit@1": round(hit1 / answerable, 3), "hit@5": round(hit5 / answerable, 3), "mrr": round(reciprocal / answerable, 3),
        "refusals": f"{refusals}/{refusals + leaks}", "leaks": leaks,
        "load_seconds": round(load_seconds, 1), "median_query_ms": round(1000 * took[len(took) // 2]),
    }


def main(argv: list[str] | None = None) -> None:
    parser = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    parser.add_argument("--embedder", help="fastembed | nvidia | hashing (default: from .env)")
    parser.add_argument("--reranker", help="fastembed | none (default: from .env)")
    parser.add_argument("--file", type=Path, default=SERVICE_ROOT / "eval" / "retrieval.jsonl")
    parser.add_argument("--show", action="store_true", help="print every question, not only the misses")
    args = parser.parse_args(argv)

    settings = load_settings()
    if args.embedder:
        settings = replace(settings, embedder=args.embedder)
    if args.reranker:
        settings = replace(settings, reranker=args.reranker)
    print(json.dumps(run(settings, args.file, args.show), ensure_ascii=False, indent=2))


if __name__ == "__main__":
    sys.stdout.reconfigure(encoding="utf-8")
    main()
