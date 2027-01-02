# AIService

The AI behind RoadNa JO: a small **FastAPI** app (Python) that the .NET web app calls over HTTP. It has **no database access**: everything it may use is in the request or in the document folder `data/`. The web app keeps working when this service is off (plain built-in text and keyword rules take over).

| Endpoint | Used for | In -> out (camelCase JSON) |
|---|---|---|
| `POST /analyze-report` | review card: suggested category and priority | `{title, description, flags[], categories[{id,name,keywords}]}` -> `{categoryId, priority, summary}` (priority `low\|medium\|high\|critical`, summary at most 200 chars, answers within 4 s) |
| `POST /summarize` | old summary cards; the web app no longer calls it since 2026-12-22 | `{municipalityId, topic: "dashboard"\|"finance", figures}` -> `{text}` |
| `POST /briefing` | the daily analysis behind every AI card. **Always the local model** (Ollama), whatever `AI_SERVICE_PROVIDER` says | `{city, date, sections[{key, facts[{id, level, text, next}]}]}` -> `{byModel, model, sections{key: {headline, analysis}}, actions[{title, why, urgency, facts[]}]}` |
| `POST /for-you` | one short sentence for each "For you" card on a dashboard. **Always the local model.** It gets no numbers and no names; a sentence with a number is left out | `{role, cards[{key, title, about}]}` (at most 3) -> `{sentences{key: text}}` |
| `POST /check-thing` | a thing a resident lends or gives, before the city sees it. **Always the local model**, also for the pictures; no name, phone or address is ever sent. The model says what it sees, the rules in `thing_checker.py` decide. 503 when the model is off or unreadable: the web app asks again later, it never counts as a yes | `{name, type, quantity, give, condition, note, explanation, unit, pictures[1..3 base64]}` -> `{result: "approved"\|"fix"\|"question"\|"refused", problems[], unit, otherUnit, shows, model}`. About 4 to 10 s |
| `POST /check-report` | the AI card of the reviewer: looks at each photo alone, without the words of the resident, and then compares what it saw with the report. **The local model first**; NVIDIA only when `AI_SERVICE_PHOTO_FALLBACK` is on and the local one failed. No name, phone or address is sent. The model says what it sees, the rules in `report_checker.py` decide the advice, the urgency and the confidence. 503 when no model answers: the web app asks again later | the words, flags, chosen kind, kinds and photos of the report -> what the photos show, the match, danger, kind, urgency, advice, explanation and confidence (all fields: `CheckReportRequest` and `CheckReportReply` in `app/schemas.py`) |
| `POST /fit-ad` | does a skill or a thing help with the work of a volunteer ad? **Always the local model.** It gets neutral labels and the words of the ad and of up to 8 skills or things; no name, place, day or hour. For work that needs a trained person (electricity, roofs, pipes, gas, repairs, machines, driving, teaching, health) the best answer is "check": the manager checks the training first. The order of the list and every sentence come from the web app. Behind the name of the model stands which rules made the answer; the web app asks again for answers of older rules. 503 when the model is off or unreadable: the list then works without it | `{kind, title, details, items[{key, type: "person"\|"thing", words}]}` -> `{fits{key: "helps"\|"check"\|"anyone"\|"no"}, model}` |
| `POST /read-vehicle` | looks at a photo of a vehicle and one of its plate, in two separate questions. **Always the local model.** It gets no typed plate, name or crew, so it cannot repeat what was typed; the web app compares. Only advice, nothing is changed by it. The website asks only with `AI_READS_VEHICLE_PHOTOS=true` (off until the owner has seen his photo test). 503 when the model is off | `{vehicle, plate}` as base64, one of them may be missing -> `{vehicle: "yes"\|"no"\|"unsure"\|"none", kind, plate, plateAsked, model}`. About 5 s for one photo |
| `POST /check-name` | could this text be a person's name? **Always the local model**, because it holds a name. The web app only asks "Is this your full name?"; it never stops anybody. 503 when the model is off | `{name}` -> `{isName}` |
| `POST /job-line` | one sentence for the crew: what is there. **Always the local model.** It gets the report and what the AI already saw in the photos. The care words and the order of the jobs come from fixed rules in the web app. 503 when the model is off: the page works without it | `{title, description, kind, shows}` -> `{line}` (empty = nothing that can be used) |
| `POST /chat` | staff chatbot: the documents (RAG) and live records | `{municipalityId, role, question, history, lists?, records?, card?}` -> `{text, sources: [{number, title, section, passage, documentId, fileName}], use, looksAtLists}`. `looksAtLists` is true: a service started before the live lists cannot say it, and the web app then tells the person instead of showing a wrong answer. `history` = the earlier questions and answers of this chat (at most 6). **Live answers** take two calls: with `lists` (`[{key, name, about}]`, what this person may ask about) the model chooses one place, and for a list the answer is only `use: {list, report, question}`; the web app reads that list itself and asks again with `records`, and the model writes from them. With `card: true` the person already sees the rows in a card under the answer, so the model writes one or two short sentences and never lists the rows. An empty `text` means "show the list itself". Choosing and writing live answers is **always the local model**. Without `lists` everything works as before |
| `GET /health` | check it is up (no key needed) | `{status, provider, passages}` |
| `GET /documents` | which uploaded documents the service holds (the web app compares this with its database) | `[{id, version}]` |
| `PUT /documents/{id}` | the web app pushes one active document | `{title, municipalityId\|null, roles[], text, version}` -> the stored document (422 when invalid) |
| `DELETE /documents/{id}` | the web app removes (blocks or deletes) one | 200, or 404 when it was not held |
| `POST /documents/sync` | the web app replaces everything uploaded in one call ("Sync now", app start) | `{documents:[...]}` -> `{count}` |
| `POST /documents/reload` | rebuild the index from `data/` and the uploaded copies (after hand-made files changed) | `{passages}` |

Every other endpoint needs the header `X-Api-Key` equal to `AI_SERVICE_API_KEY` (401 otherwise). `/chat` answers **staff roles only** (`reviewer, team_member, team_leader, supervisor, manager, admin`); `resident` and unknown roles get 403. Bad input gets 422. The role and the city must come from the .NET server (the signed-in account), never from the browser.

Where the AI appears in the app: **review and assign** (suggested type and priority, and the card about the photos), **check work** (reassessment when a supervisor sends work back), the **daily analysis cards** (dashboard, SLA & orders, finance, heatmap, community, volunteer work), the sentence on a **crew's job**, and the floating **RoadNa AI** chat for staff (never residents). The .NET side is in `BackEnd/RoadNa.Web/Services/Ai`.

## Run it

```powershell
cd AIService
py -3.12 -m venv .venv
.\.venv\Scripts\python -m pip install -r requirements.txt
copy .env.example .env          # then edit it (see below)
.\.venv\Scripts\python -m uvicorn app.main:app --port 8000
```

The first start downloads the two local models (about 1.7 GB) into `.models/` and takes a minute; later starts load them in a few seconds.

Open http://localhost:8000/docs to try the endpoints. Every model runs on this computer, so Ollama must be running with `qwen3.5:9B` installed. When it is off, reports get the rule-based check and the chat quotes the closest passage, so everything still answers.

Settings (environment variables or `.env`; the names match `BackEnd/RoadNa.Web/.env`):

| Name | Meaning |
|---|---|
| `AI_SERVICE_API_KEY` | shared secret, same value as in the .NET `.env`. Empty = no check (local development only; a warning is logged) |
| `AI_SERVICE_PROVIDER` | chat and report check: `ollama` (default, local). `anthropic` and `nvidia` send the texts to an online API; `fake` = no model |
| `OLLAMA_URL`, `AI_SERVICE_LOCAL_MODEL` | the local model for everything, default `http://localhost:11434` and `qwen3.5:9B` (`ollama pull qwen3.5:9B` once) |
| `AI_SERVICE_LOCAL_KEEP_ALIVE` | how long the model stays in memory after its last answer, default `2h` (about 6.5 GB). `-1` = always |
| `ANTHROPIC_API_KEY` | key for the Claude API, used when the provider is `anthropic` |
| `NVIDIA_API_KEY` | key for NVIDIA's hosted models (build.nvidia.com), used when the provider is `nvidia`. `NVIDIA_BASE_URL` can change the address |
| `AI_SERVICE_PHOTO_FALLBACK` | empty (default) = photos of reports are only read by the local model. `nvidia` = when that fails, photos and words of the report go to NVIDIA (`NVIDIA_PHOTO_MODEL`) |
| `AI_SERVICE_MODEL` | model name for an online provider (not used by `ollama`); empty = `claude-haiku-5-5` (small and fast: a new report waits for `/analyze-report`). With `nvidia` it must be an NVIDIA model: on 2026-12-21 `nvidia/nemotron-3-nano-omni-30b-a3b-reasoning` answered in 1.5 to 6 s (in use), while `qwen/qwen4-35b-a3b` (used until then), `z-ai/glm-5.3-flash` and `moonshotai/kimi-k3.1-pro` gave no answer in 25 s |
| `AI_SERVICE_EFFORT` | thinking depth sent to the model, default `low`; empty = not sent |
| `AI_SERVICE_DATA_DIR` | document folder, default `AIService/data` |
| `AI_SERVICE_EMBEDDER`, `AI_SERVICE_EMBED_MODEL` | `fastembed` (default, `Qwen/Qwen3-Embedding-0.6B-Q`), `nvidia` or `hashing` |
| `AI_SERVICE_RERANKER`, `AI_SERVICE_RERANK_MODEL` | `fastembed` (default, `BAAI/bge-reranker-v2-m3-int8`) or `none` |
| `AI_SERVICE_RERANK_MIN_SCORE`, `AI_SERVICE_EMBED_MIN_SCORE` | relevance cut-offs, -6.8 and 0.40 (the second only when the reranker is off) |
| `AI_SERVICE_MODELS_DIR`, `AI_SERVICE_INDEX_DIR`, `AI_SERVICE_MODEL_THREADS` | model files (`.models`), vector cache (`.index`), CPU threads (empty = all) |

To connect the web app: `AI_SERVICE_BASE_URL=http://localhost:8000` and the same `AI_SERVICE_API_KEY` in `BackEnd/RoadNa.Web/.env`.

## The daily analysis

The web app sends one list of true facts per subject, already with a level (urgent, watch, good, info) and the next possible step. The model only explains them; it never decides a number, a level or a step.

1. `briefing_prompt.py` holds the system message: how to think across subjects, how to write a section, how to choose steps, hard rules.
2. The model writes one text for the whole city, so every card tells the same story.
3. `briefing.py` removes any sentence with a number, report code or money detail that is not in the facts. A second short model call looks for misleading sentences.
4. If something was removed, the model writes once more with the list of mistakes, and the better draft wins. Gaps are filled with the plain facts.

On an RTX 3070 laptop one city takes 20 to 50 seconds. Tests: `tests/test_briefing.py`, `tests/test_ollama_provider.py`.

## Tests

```powershell
.\.venv\Scripts\python -m pytest -q          # 420 tests, no network, no API key, no model download
.\.venv\Scripts\python -m app.rag.evaluate    # retrieval scores with the real models (add --show to see every question)
$env:RUN_MODEL_TESTS = "1"; .\.venv\Scripts\python -m pytest tests/test_rag_models.py   # the same as a test (about 1 minute)
```

The RAG tests (`tests/test_rag_pipeline.py`) cover chunking and overlap, Arabic normalisation, the permission filter running before scoring, BM25, fusion, reranker cut-offs and a broken reranker, the per-document limit, the vector cache, the NVIDIA embedder (mocked), model fallbacks, cited `Sources:` lines and the plan-B quote. They use the word-matching embedder and fake rerankers, so they run offline in seconds. The other tests cover the JSON shapes, role refusal, city filtering, role filtering, bad input, the key check, model failure and slow model fallbacks, and the Anthropic provider (network replaced by a mock). To prove the .NET client and this service agree, start the service and run `AI_SERVICE_LIVE_URL=http://localhost:8000 AI_SERVICE_LIVE_KEY=<key> dotnet test --filter AiServiceLive` in `BackEnd/RoadNa.Tests` (4 tests, skipped when the variable is not set).

## How it is built

```
app/
  main.py            create_app(): wires everything, the 17 routes
  config.py          Settings from environment variables
  security.py        X-Api-Key check
  roles.py           the staff roles
  schemas.py         request and reply models (pydantic, camelCase)
  llm/               LlmProvider interface + OllamaProvider (default) + AnthropicProvider + NvidiaProvider + FakeLlmProvider + factory
  rag/
    text.py            Arabic + English normal form, light stemming, stop words (for keyword search)
    chunker.py         heading-aware passages with sentence overlap
    embedder.py        Embedder interface + FastEmbedEmbedder (local) + NvidiaEmbedder (hosted) + HashingEmbedder (no model)
    embedding_cache.py passage vectors kept on disk (SQLite), recent questions in memory
    reranker.py        CrossEncoderReranker (local)
    vector_index.py    PassageIndex: dense (cosine) + keyword (BM25) search, permission filter before scoring
    store.py           DocumentStore: read files and pushed documents, cut, embed, index
    retriever.py       Retriever: fuse (RRF), rerank, cut-offs, at most 2 passages per document
    factory.py         builds the embedder and reranker from the settings, falls back if a model cannot load
    evaluate.py        retrieval scores on eval/retrieval.jsonl
    managed.py         ManagedDocuments (uploaded copies on disk)
  services/          one job each
    report_analyzer.py report_checker.py            a new report: its kind and priority, and its photos
    chat.py  live_chat.py                           the staff chat: the documents and the live records
    briefing.py  for_you.py  summarizer.py          the daily cards
    job_liner.py                                    one sentence for the crew
    thing_checker.py  fit_judge.py                  volunteer help
    name_checker.py  vehicle_reader.py              a name at sign up, a vehicle and its plate
    repair_checker.py                               the rules for looking at a repair. Not used yet: it has no address and waits for a test with real photos
data/<municipalityId>/   documents of one city      data/shared/   documents of every city
data/managed/<id>.json   uploaded documents pushed by the web app (one file each, written by the service)
eval/retrieval.jsonl     34 test questions (English and Arabic, off-topic, wrong role) for the retrieval scores
.models/   downloaded model files (git-ignored)        .index/   passage-vector cache (git-ignored, safe to delete)
```

**Live check (2026-12-22, `ollama` + `qwen3.5:9B`, RTX 3070 laptop):** 8 of 8 test reports (English and Arabic) got the right category and a sensible priority in about 1 s each; chat answers took 2 to 4 s, in the question's language. After the model was unloaded, the first report got the rule-based check and the next one the model's.

**Live check (2026-12-20, `nvidia` + `qwen/qwen4-35b-a3b`):** `/chat` answered from the documents in about 2 s with a `Sources:` line, `/analyze-report` gave model answers in 2 to 2.5 s, and a resident was refused (403). The first `/analyze-report` after a start took 4.2 s, over the 4 s limit, so the plain answer was used (by design); later calls were fast.

**Plan A / plan B.** Each service first builds a plain answer with rules (keywords and flags for reports, text from the figures for summaries). The model's answer replaces it only when it is valid (a real category id, a real priority, non-empty text). A model that is off, slow (`/analyze-report` waits at most 4 s) or declines never causes an error.

**The chat (RAG), step by step.**
1. **Documents.** Text or Markdown files, plus the documents the super admin uploads in the web app. A file may start with `---`, `title: ...`, `roles: manager, admin`, `---` (default: every staff role).
2. **Chunking** (`chunker.py`). Each heading starts a new passage and its heading trail ("Crew steps > Photos") stays with it. Paragraphs are packed up to 900 characters, long ones are cut at sentence ends (English and Arabic punctuation), and a new passage inside the same section repeats the last sentence or two of the one before (up to 160 characters), so a rule that runs across a cut is still found whole.
3. **Embedding** (`embedder.py`). Each passage is embedded together with its title and heading trail, using **Qwen3-Embedding-0.6B** run locally with fastembed (ONNX on the CPU, 1024 numbers per passage). It matches by meaning and across languages: an Arabic question finds an English policy. Passage vectors are cached on disk in `.index/`, so a restart or reload only embeds new text.
4. **Permission filter, then two searches** (`vector_index.py`). Passages are filtered **before any scoring** by city (`data/<id>/`, `data/shared/`, or the cities chosen in the web app) and by role: a document the person may not read is never scored and never sent to the model. The allowed passages are then searched twice: by meaning (cosine similarity) and by exact words (BM25, with Arabic letter forms, short vowels and digits unified), so exact terms such as an amount or "manhole" are not lost.
5. **Fusion and reranking** (`retriever.py`). The two result lists are merged with Reciprocal Rank Fusion. The **bge-reranker-v2-m3** cross-encoder then reads the question with each of the top 20 candidates and re-orders them. A candidate scoring below -6.8, or far below the best one, is dropped; if nothing is left, the answer is "I could not find this..." and the model is not called. At most 2 passages come from one document, and the best 5 go to the model.
6. **Answer** (`services/chat.py`). The passages are numbered [1]..[5] with their titles and headings. The model answers only from them, in the question's language, and puts the source number after each fact. `sources` lists only the parts the answer cites, each with its text, which the web app saves and shows when a source is pressed. A follow-up ("and if it is sent back?") is first written as a full question by the model, and the search uses that; code decides what a follow-up is (`needs_the_chat` in `live_chat.py`: one or two words, or a word that points back), and a clear question is never rewritten. When the documents have no answer, the live lists get a second look; without the model, the question before is put in front of it. Closing the request stops the model. Greetings and thanks get a fixed reply. If the model fails or is slow, the service quotes the sentences of the best passage that answer the question (picked by the reranker) with its title.

If a model cannot load (not downloaded and no internet, a broken file), the service still starts: the embedder falls back to word matching and the reranker is skipped. `/health` says which embedder and reranker are really running.

**Measured** with `python -m app.rag.evaluate` on `eval/retrieval.jsonl` (30 answerable questions, 10 of them in Arabic, plus 4 that must find nothing: off-topic or a document the role may not read):

| Setup | hit@1 | hit@5 | MRR | correctly found nothing | time per question |
|---|---|---|---|---|---|
| word matching only (the old setup) | 0.63 | 0.67 | 0.64 | 1 of 4 | under 10 ms |
| Qwen3 embedding + BM25 + bge reranker (default) | 1.00 | 1.00 | 1.00 | 4 of 4 | about 1.8 s |

On this machine's CPU, embedding a question takes about 0.8 s and reranking 20 passages about 1 s; recent questions are remembered, so a repeated question skips the first part. Indexing takes about 0.4 s a passage, so a very large upload can take minutes (the web app waits up to 10 minutes for indexing).

**Live check (2026-12-21, `nvidia` + `nvidia/nemotron-3-nano-omni-30b-a3b-reasoning`):** English and Arabic questions answered correctly in the question's language with numbered sources, in about 6 s; a question needing two documents cited both; an off-topic question was refused in under 4 s without calling the model; a resident got 403. `qwen/qwen4-35b-a3b` no longer answered on NVIDIA (no reply in 45 s), so the model in `.env` was changed.

The documents under `data/` are **samples** (response times and budget rules differ between city 1 and city 2 on purpose, to show the filtering). Replace them with each city's real policies. Add a city by adding `data/<id>/`. Restart the service (or call `POST /documents/reload`) to reload hand-made files.

**Add documents (two ways, both work together).**
1. *By hand:* put a `.md` or `.txt` file in `data/<municipalityId>/` or `data/shared/` as described above.
2. *From the website (the way to use):* the super admin opens **AI documents** (`/admin/ai-documents`) in the web app, uploads a file or pastes text, and chooses the city (or all cities), the staff roles that may read it and active or blocked. The web app keeps the original and the extracted text in its database (the web database is the source of truth) and **pushes** every active document here with `PUT /documents/{id}`; a blocked or deleted one is removed with `DELETE`. This service writes each pushed document to `data/managed/<id>.json`, so a restart keeps them without asking the web app, and puts it in the same index with the same rules: filtered by city and role before scoring, so a blocked, other-city or wrong-role document is never scored and never sent to the model. The `Sources:` line shows the document's title. The service never reads the web database and never reads the uploaded file: text extraction (txt, md, csv, json, html, pdf, docx, xlsx, pptx) happens in the web app, which keeps this service small. If this service is off, saving in the web app still works and the page says the document is waiting; the web app pushes it later (every 30 s, at app start, or with the **Sync now** button, which replaces everything held here with what the database says).

**Changing the models.** Set `AI_SERVICE_EMBEDDER` / `AI_SERVICE_EMBED_MODEL` and `AI_SERVICE_RERANKER` / `AI_SERVICE_RERANK_MODEL` (see `.env.example`). Any model fastembed lists works; `nvidia` uses NVIDIA's hosted embeddings when your key has one available. After a change, run the evaluation again and adjust `AI_SERVICE_RERANK_MIN_SCORE` if the scores move. The index is brute force in memory (fine up to tens of thousands of passages); FAISS, pgvector or Qdrant can replace `PassageIndex` behind the same `search` method when needed.

**Safety notes.** Report text, questions and passages are marked as data in the prompts and the system prompts say never to follow instructions inside them. The model's JSON for a report is validated field by field. The service holds no database credentials. Keep `AI_SERVICE_API_KEY` set and the port closed to the internet.

## Where later tools would fit (not added yet)

- **Docker:** one `Dockerfile` for this service (and a compose file with the web app and SQL Server for a test environment).
- **RabbitMQ or a background worker:** the web app could queue a new report and call `/analyze-report` afterwards, so saving a report never waits for the AI; this service would then consume jobs instead of waiting for HTTP.
- **Nginx:** in front of the web app and this service for HTTPS, rate limits and request size limits.
- **A real vector database:** when documents come from uploads and are many.

[AI-Models](AI-Models/) holds the older prototype (`smart-city-ai`, a photo and report validator on NVIDIA models). It is not connected; ideas to reuse later: the deterministic confidence calibrator and the category and highway priority floors.
