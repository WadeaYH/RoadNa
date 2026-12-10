# AIService

The AI behind RoadNa JO: a small **FastAPI** app (Python) that the .NET web app calls over HTTP. It has **no database access**: everything it may use is in the request or in the document folder `data/`. The web app keeps working when this service is off (plain built-in text and keyword rules take over).

| Endpoint | Used for | In -> out (camelCase JSON) |
|---|---|---|
| `POST /analyze-report` | review card: suggested category and priority | `{title, description, flags[], categories[{id,name,keywords}]}` -> `{categoryId, priority, summary}` (priority `low\|medium\|high\|critical`, summary at most 200 chars, answers within 4 s) |
| `POST /summarize` | dashboard and finance summary cards | `{municipalityId, topic: "dashboard"\|"finance", figures}` -> `{text}` |
| `POST /chat` | staff RAG chatbot | `{municipalityId, role, question}` -> `{text}` (ends with a `Sources:` line) |
| `GET /health` | check it is up (no key needed) | `{status, provider, passages}` |

Every other endpoint needs the header `X-Api-Key` equal to `AI_SERVICE_API_KEY` (401 otherwise). `/chat` answers **staff roles only** (`reviewer, team_member, team_leader, supervisor, manager, admin`); `resident` and unknown roles get 403. Bad input gets 422. The role and the city must come from the .NET server (the signed-in account), never from the browser.

Where the AI appears in the app: **review and assign** (suggested type and priority), **check work** (reassessment when a supervisor sends work back), the **dashboard** summary, the **finance** analysis, and the floating **RoadNa AI** chat for staff (never residents). The .NET side is in `BackEnd/RoadNa.Web/Services/Ai`.

## Run it

```powershell
cd AIService
py -3.12 -m venv .venv
.\.venv\Scripts\python -m pip install -r requirements.txt
copy .env.example .env          # then edit it (see below)
.\.venv\Scripts\python -m uvicorn app.main:app --port 8000
```

Open http://localhost:8000/docs to try the endpoints. With no `ANTHROPIC_API_KEY` the service starts on the **fake provider** (rules and quoted passages, no model), so everything still answers.

Settings (environment variables or `.env`; the names match `BackEnd/RoadNa.Web/.env`):

| Name | Meaning |
|---|---|
| `AI_SERVICE_API_KEY` | shared secret, same value as in the .NET `.env`. Empty = no check (local development only; a warning is logged) |
| `AI_SERVICE_PROVIDER` | `anthropic` (default) or `fake` |
| `ANTHROPIC_API_KEY` | key for the Claude API |
| `AI_SERVICE_MODEL` | model name; empty = `claude-haiku-5-5` (small and fast: a new report waits for `/analyze-report`) |
| `AI_SERVICE_EFFORT` | thinking depth sent to the model, default `low`; empty = not sent |
| `AI_SERVICE_DATA_DIR` | document folder, default `AIService/data` |

To connect the web app: `AI_SERVICE_BASE_URL=http://localhost:8000` and the same `AI_SERVICE_API_KEY` in `BackEnd/RoadNa.Web/.env`.

## Tests

```powershell
.\.venv\Scripts\python -m pytest -q          # 83 tests, no network, no API key
```

They cover the JSON shapes, role refusal, city filtering, role filtering, bad input, the key check, model failure and slow model fallbacks, and the Anthropic provider (network replaced by a mock). To prove the .NET client and this service agree, start the service and run `AI_SERVICE_LIVE_URL=http://localhost:8000 AI_SERVICE_LIVE_KEY=<key> dotnet test --filter AiServiceLive` in `BackEnd/RoadNa.Tests` (4 tests, skipped when the variable is not set).

## How it is built

```
app/
  main.py            create_app(): wires everything, the 4 routes
  config.py          Settings from environment variables
  security.py        X-Api-Key check
  roles.py           the staff roles
  schemas.py         request and reply models (pydantic, camelCase)
  llm/               LlmProvider interface + AnthropicProvider + FakeLlmProvider + factory
  rag/               Embedder, VectorIndex, DocumentStore (load, chunk, filter, search)
  services/          ReportAnalyzer, Summarizer, ChatService (one job each)
data/<municipalityId>/   documents of one city      data/shared/   documents of every city
```

**Plan A / plan B.** Each service first builds a plain answer with rules (keywords and flags for reports, text from the figures for summaries). The model's answer replaces it only when it is valid (a real category id, a real priority, non-empty text). A model that is off, slow (`/analyze-report` waits at most 4 s) or declines never causes an error.

**The chat (RAG).**
1. Documents are text or Markdown files. A file may start with `---`, `title: ...`, `roles: manager, admin`, `---` (default: every staff role). They are cut into passages of up to 700 characters (a heading starts a new passage), embedded and put in an in-memory vector index at start-up.
2. Per question, the passages are filtered **before scoring** by city (`data/<municipalityId>/` plus `data/shared/`; a request with city 0 sees `shared` only) and by role. A document the person may not read is never scored, never sent to the model.
3. The best passages (top 4, cosine score at least 0.12) go to the model with the question; the model answers from them only. If nothing readable matches, the service answers "I could not find this..." and does not call the model.
4. If the model fails, the closest passage is quoted instead.

The documents under `data/` are **samples** (response times and budget rules differ between city 1 and city 2 on purpose, to show the filtering). Replace them with each city's real policies. Add a city by adding `data/<id>/`. Restart the service to reload documents.

**Embeddings.** The default `HashingEmbedder` hashes words and word pairs into a 1024-slot vector: no download, no GPU, same result on every run, easy to read. It matches **words, not meanings** ("pothole" will not find "hole in the road"). When the documents grow, write another class with the same `embed(text)` method (a neural model such as `fastembed` or a hosted embeddings API) and pass it to `DocumentStore`; nothing else changes. The `VectorIndex` is brute force (fine up to tens of thousands of passages); swap it for FAISS, pgvector or Qdrant behind the same `add` and `search` when needed.

**Safety notes.** Report text, questions and passages are marked as data in the prompts and the system prompts say never to follow instructions inside them. The model's JSON for a report is validated field by field. The service holds no database credentials. Keep `AI_SERVICE_API_KEY` set and the port closed to the internet.

## Where later tools would fit (not added yet)

- **Docker:** one `Dockerfile` for this service (and a compose file with the web app and SQL Server for a test environment).
- **RabbitMQ or a background worker:** the web app could queue a new report and call `/analyze-report` afterwards, so saving a report never waits for the AI; this service would then consume jobs instead of waiting for HTTP.
- **Nginx:** in front of the web app and this service for HTTPS, rate limits and request size limits.
- **A real vector database:** when documents come from uploads and are many.

[AI-Models](AI-Models/) holds the older prototype (`smart-city-ai`, a photo and report validator on NVIDIA models). It is not connected; ideas to reuse later: the deterministic confidence calibrator and the category and highway priority floors.
