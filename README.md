# RoadNa JO

A municipal issue-reporting platform for Greater Irbid Municipality: residents report problems, the municipality reviews and assigns them, field teams fix them, supervisors check the work, and managers watch the money.

| Folder | What it holds | State |
|---|---|---|
| [FrontEnd](FrontEnd/) | The first clickable preview (HTML, CSS and JavaScript, sample data) | Built |
| [BackEnd](BackEnd/) | The real website: ASP.NET Core MVC (.NET 10) on SQL Server | Built |
| [AIService](AIService/) | Python service: staff chat (RAG), summaries, report suggestions | Built |
| [DataBase](DataBase/) | The database design site: ER diagram, schema diagram, table list, SQL script | Built |

## Run it

Two programs run together, each in its own terminal: the AI service and the website. Commands are PowerShell, from the `RoadNa` folder.

### First time only

1. Copy `BackEnd/RoadNa.Web/.env.example` to `BackEnd/RoadNa.Web/.env` and fill it in (database connection, AI settings, test password). More in [BackEnd/README.md](BackEnd/README.md).
2. Copy `AIService/.env.example` to `AIService/.env` and set the API key. The AI model runs on this computer: install Ollama and run `ollama pull qwen3.5:9B` once. More in [AIService/README.md](AIService/README.md).
3. Use the same `AI_SERVICE_API_KEY` in both `.env` files, and set `AI_SERVICE_BASE_URL=http://localhost:8000` in the website's file.
4. Install the AI service:

```powershell
cd AIService
py -3.12 -m venv .venv
.\.venv\Scripts\python -m pip install -r requirements.txt
```

### Every time

AI service (the first start downloads about 1.7 GB of models):

```powershell
cd AIService
.\.venv\Scripts\python -m uvicorn app.main:app --port 8000
```

Website:

```powershell
dotnet run --project BackEnd/RoadNa.Web --urls http://localhost:5180
```

Open http://localhost:5180. Visual Studio (`RoadNa.slnx`) uses http://localhost:5197 and https://localhost:7117 instead.

To check they are up: http://localhost:5180/health and http://localhost:8000/health. The second one also names the embedding model and reranker in use.

## Test accounts

Created when the website starts with `SEED_TEST_USERS=true` in `BackEnd/RoadNa.Web/.env`. All of them use one password: the value of `SEED_TEST_PASSWORD` in that file (it is not written here or in git).

| Email | Role | Name | City |
|---|---|---|---|
| `resident@roadna.test` | Resident | Lina Obeidat | Greater Irbid |
| `reviewer@roadna.test` | Reviewer | Hala Bani Yaseen | Greater Irbid |
| `member@roadna.test` | Team member | Khaled Al-Momani | Greater Irbid |
| `leader@roadna.test` | Team leader | Omar Haddad | Greater Irbid |
| `supervisor@roadna.test` | Supervisor | Eng. Rana Al-Khatib | Greater Irbid |
| `manager@roadna.test` | Manager | Eng. Sami Al-Zoubi | Greater Irbid |
| `admin@roadna.test` | Super admin | Dana Qasem | No city (picks one with "Working in") |

The list comes from [TestUserSeeder.cs](BackEnd/RoadNa.Web/Data/Seed/TestUserSeeder.cs). These accounts are for development: keep `SEED_TEST_USERS=false` anywhere public.

## Tests

```powershell
dotnet test BackEnd/RoadNa.Tests
```

```powershell
cd AIService
.\.venv\Scripts\python -m pytest -q
```

## The preview front end

```powershell
cd FrontEnd
node tools/serve.mjs
```

Open http://127.0.0.1:4173. The database design site is at http://127.0.0.1:4173/database/ while the server runs, or open `DataBase/database.html` directly.

Check the front end: `cd FrontEnd` then `node tools/check.mjs`.
