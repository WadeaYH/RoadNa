<p align="center">
  <img src="docs/readme/hero.svg" alt="RoadNa JO: a pothole is reported, a crew drives in and fixes it" width="100%">
</p>

<h3 align="center">
  <a href="docs/RoadNa-documentation.pdf">📘 Documentation</a> &nbsp;·&nbsp;
  <a href="docs/RoadNa-presentation.html">🎬 Presentation</a> &nbsp;·&nbsp;
  <a href="#-take-it-for-a-spin">🚀 Run it</a> &nbsp;·&nbsp;
  <a href="#-under-the-hood">🔧 Under the hood</a>
</h3>

That pothole you swerve around every morning? **Take a photo of it.** RoadNa JO gives it to a real crew, a supervisor checks the repair, and you can follow it the whole way. It is made for Jordan's municipalities: residents report, the city assigns, crews fix, supervisors check.

<img src="docs/readme/road.svg" alt="" width="100%">

## 🛣️ A report's road trip

<img src="docs/readme/journey.svg" alt="A report goes from reported to reviewed, fixing, checked and fixed" width="100%">

Real roads have detours. So do reports:

| 🚦 When this happens | ↪️ RoadNa does this |
|---|---|
| No crew is free | The report waits in a waiting list |
| Two people report the same hole | The reviewer joins them into one |
| It cannot be accepted | It is turned down, with a reason the resident can read |
| The crew cannot finish | The job goes back to the waiting list, with the reason |
| The work is not good enough | Sent back. The second time, the city manager hears about it |
| The repair did not hold | The resident can reopen it within 30 days |

## 🎭 Meet the cast

| | Who | Their superpower |
|:-:|---|---|
| 🙋 | **Resident** | Reports, follows, rates, votes and volunteers |
| 🔎 | **Reviewer** | Reads new reports and picks a free crew |
| 👷 | **Team member** | Sees the crew's jobs, adds photos and notes |
| 🧢 | **Team leader** | Drives the job forward: on my way, arrived, start work |
| 🧐 | **Supervisor** | Compares before and after, then approves or sends back |
| 👔 | **Manager** | Sees the dashboard, decides late jobs, runs votes and the budget |
| 🦸 | **Super admin** | Looks after cities, staff accounts and the AI documents |

There is also a public map, open to everyone, with no account and no names.

## 👀 Peek inside

<img src="docs/readme/peek.svg" alt="Screens of RoadNa: home, dashboard, review, check work, 3D city and live map" width="100%">

### 📱 And in your pocket

<p align="center">
  <img src="docs/source/images/phone-home.jpg" alt="Resident home on a phone" width="19%">
  <img src="docs/source/images/phone-new.jpg" alt="Reporting a problem on a phone" width="19%">
  <img src="docs/source/images/phone-fixed.jpg" alt="A fixed report on a phone" width="19%">
  <img src="docs/source/images/phone-today.jpg" alt="The crew's day on a phone" width="19%">
  <img src="docs/source/images/phone-job.jpg" alt="A crew job on a phone" width="19%">
</p>

<p align="center"><sub>All names, reports and numbers in the pictures are sample data.</sub></p>

<img src="docs/readme/road.svg" alt="" width="100%">

## 🤖 The robot helper

The AI gives advice. **People make the decisions.**

- 🏷️ **Reads a new report** and suggests its kind and priority. If it is slow, plain keyword rules decide instead.
- 💬 **Answers staff questions** from the city's own documents, and names its source.
- ☀️ **Writes a daily card** at 6:00 am. The program works out the numbers, the model writes the words.

By default the models run on the computer that hosts the AI service (`qwen3.5:9B` through Ollama). If the AI service is off, the website keeps working with plain rules.

## 🔧 Under the hood

```mermaid
flowchart LR
    B["🌐 Browser<br/>Leaflet, MapLibre, Three.js"] --> W["🏛️ Website<br/>ASP.NET Core MVC, .NET 10"]
    W --> D[("🗄️ SQL Server")]
    W -->|shared key| A["🧠 AI service<br/>Python, FastAPI"]
    A --> O["🦙 Ollama<br/>local model"]
    O ~~~ S["　　　"]
    style S fill:none,stroke:none
```

Each city sees only its own people, crews and reports.

| Folder | What it holds |
|---|---|
| 🏛️ [BackEnd](BackEnd/) | The real website: ASP.NET Core MVC (.NET 10) on SQL Server |
| 🧠 [AIService](AIService/) | Python service: staff chat (RAG), summaries, report suggestions |
| 🗄️ [DataBase](DataBase/) | The database design site: ER diagram, schema diagram, table list, SQL script |
| 🎨 [FrontEnd](FrontEnd/) | The first clickable preview (HTML, CSS and JavaScript, sample data) |
| 📚 [docs](docs/) | The documentation and the presentation |

## 🚀 Take it for a spin

Two programs run together, each in its own terminal: the AI service and the website. Commands are PowerShell, from the `RoadNa` folder. You need .NET 10, SQL Server, Python 3.12 and Ollama.

<details>
<summary><b>🧰 First time only</b></summary>

1. Copy `BackEnd/RoadNa.Web/.env.example` to `BackEnd/RoadNa.Web/.env` and fill it in (database connection, AI settings, test password). More in [BackEnd/README.md](BackEnd/README.md).
2. Copy `AIService/.env.example` to `AIService/.env` and set the API key. The AI model runs on this computer: install Ollama and run `ollama pull qwen3.5:9B` once. More in [AIService/README.md](AIService/README.md).
3. Use the same `AI_SERVICE_API_KEY` in both `.env` files, and set `AI_SERVICE_BASE_URL=http://localhost:8000` in the website's file.
4. Install the AI service:

```powershell
cd AIService
py -3.12 -m venv .venv
.\.venv\Scripts\python -m pip install -r requirements.txt
```

</details>

<details>
<summary><b>▶️ Every time</b></summary>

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

</details>

<details>
<summary><b>🔑 Test accounts</b></summary>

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

</details>

<details>
<summary><b>🧪 Tests</b></summary>

```powershell
dotnet test BackEnd/RoadNa.Tests
```

```powershell
cd AIService
.\.venv\Scripts\python -m pytest -q
```

</details>

<details>
<summary><b>🎨 The preview front end</b></summary>

```powershell
cd FrontEnd
node tools/serve.mjs
```

Open http://127.0.0.1:4173. The database design site is at http://127.0.0.1:4173/database/ while the server runs, or open `DataBase/database.html` directly.

Check the front end: `cd FrontEnd` then `node tools/check.mjs`.

</details>

## 🚧 Still under construction

Like any good road: the screens are in English only for now, the vehicles on the live map are drawn (there is no vehicle GPS yet), and it has not been tried on a real phone, in Firefox or Safari, or with a screen reader.

<img src="docs/readme/road.svg" alt="" width="100%">

<p align="center">🕳️ ➜ 📸 ➜ 👷 ➜ ✨<br><sub>Fewer potholes, one photo at a time.</sub></p>
