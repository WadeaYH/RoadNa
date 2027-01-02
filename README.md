<p align="center">
  <picture>
    <source media="(prefers-color-scheme: dark)" srcset="docs/readme/hero-dark.svg">
    <img src="docs/readme/hero-light.svg" alt="RoadNa JO. Spot it. Snap it. Watch it get fixed. The letter o in the name is a pothole: a resident takes a photo of it, a pin drops, a truck comes and the letter is whole again." width="100%">
  </picture>
</p>

<h3 align="center">
  <a href="#-a-reports-road-trip">🚚&nbsp;The&nbsp;trip</a> &nbsp;
  <a href="#-meet-the-cast">🎭&nbsp;The&nbsp;cast</a> &nbsp;
  <a href="#-take-it-for-a-spin">🚀&nbsp;Run&nbsp;it</a> &nbsp;
  <a href="docs/RoadNa-documentation.pdf">📘&nbsp;Documentation</a> &nbsp;
  <a href="docs/RoadNa-presentation.html">🎬&nbsp;Presentation</a> &nbsp;
  <a href="docs/RoadNa-video.mp4">▶&nbsp;Video</a>
</h3>

**RoadNa JO helps residents of Jordan's cities get street problems fixed: take a photo, mark the place and follow it until a supervisor has checked the repair. The city sorts reports, sends crews and watches deadlines in one place, with a local AI that suggests and people who decide.**

<p align="center">
  <a href="docs/RoadNa-video.mp4"><img src="docs/readme/video.jpg" alt="Play the video: 36 seconds, no sound. A resident sends a photo of a pothole, a person picks a crew, the crew repairs it, a supervisor approves it and the resident reads that it is fixed." width="100%"></a>
  <br><sub>▶ <a href="docs/RoadNa-video.mp4">One report in 36 seconds</a>, without sound. Sample data.</sub>
</p>

That pothole you swerve around every morning? You know its shape by heart. Time to introduce it to a crew.

## 🚚 A report's road trip

<p>
<picture>
  <source media="(prefers-color-scheme: dark)" srcset="docs/readme/journey-dark.svg">
  <img src="docs/readme/journey-light.svg" alt="A truck follows one road past six photos: snap it, review, send a crew, repair, check, fixed. Three words are painted on the road: Received, In progress, Fixed." width="100%">
</picture>
</p>

The photos show what happens inside the city. **The words painted on the road are what the resident reads:** Received, In progress, Fixed. Nothing more to decode.

Real roads have detours. So do reports:

| 🚧 When this happens | ↪️ RoadNa does this |
|---|---|
| No crew is free | The report waits in a waiting list |
| Two people report the same hole | The reviewer joins them into one |
| It cannot be accepted | It is turned down, with a reason the resident can read |
| The crew cannot finish | The job goes back to the waiting list, with the reason |
| The work is not good enough | Sent back. The second time, the city manager hears about it |
| The repair did not hold | The resident can reopen it within 30 days |

## 📱 Two phones, one pothole

<p>
<picture>
  <source media="(prefers-color-scheme: dark)" srcset="docs/readme/pocket-dark.svg">
  <img src="docs/readme/pocket-light.svg" alt="Two phones side by side. The resident takes a photo, marks the place and sends it. The crew opens the job, repairs it and adds before and after photos. Then the resident sees that it is fixed." width="100%">
</picture>
</p>

## 🎭 Meet the cast

<p>
<picture>
  <source media="(prefers-color-scheme: dark)" srcset="docs/readme/cast-dark.svg">
  <img src="docs/readme/cast-light.svg" alt="The seven roles as 3D people. They pass one report on from head to head: resident, reviewer, team leader, team member, supervisor, and back to the resident as good news." width="100%">
</picture>
</p>

| Who | Their superpower |
|---|---|
| **Resident** | Reports, follows, rates, votes and volunteers |
| **Reviewer** | Reads new reports, asks for a better photo and picks a free crew |
| **Team member** | Sees the crew's jobs, adds photos and notes |
| **Team leader** | Moves the job forward: on my way, arrived, start work |
| **Supervisor** | Compares before and after, then approves or sends back |
| **Manager** | Sees the dashboard, plans the shifts, decides late jobs, invites volunteers, runs votes and the budget |
| **Super admin** | Opens cities, looks after staff accounts and the AI documents |

There is also a public map, open to everyone, with no account and no names.

<p><img src="docs/readme/road.svg" alt="" width="100%"></p>

## 👀 Peek inside

First, the city from above. Orange pins are problems, teal circles are crews on the way, green means fixed.

<p>
<picture>
  <source media="(prefers-color-scheme: dark)" srcset="docs/readme/city-dark.svg">
  <img src="docs/readme/city-light.svg" alt="A small 3D city from above. Orange pins mark street problems, crew trucks drive to them and the pins turn green." width="100%">
</picture>
</p>

And these are the screens behind it:

<p>
<picture>
  <source media="(prefers-color-scheme: dark)" srcset="docs/readme/peek-dark.svg">
  <img src="docs/readme/peek-light.svg" alt="Real screens of RoadNa, one after another, while a small truck drives from stop to stop: a map, the manager's dashboard, a new report, before and after photos, and the city as a 3D town." width="100%">
</picture>
</p>

<p align="center"><sub>Real screens. All names, reports and numbers in them are sample data.</sub></p>

## 🤖 The robot helper

<p>
<picture>
  <source media="(prefers-color-scheme: dark)" srcset="docs/readme/ai-dark.svg">
  <img src="docs/readme/ai-light.svg" alt="A small robot reads two reports and suggests their kind and priority. A person stamps the first one, and changes the priority of the second. The AI suggests, a person decides." width="100%">
</picture>
</p>

- 🏷️ **Reads a new report** and suggests its kind and priority. If it is slow, plain keyword rules make the suggestion instead.
- 📷 **Looks at the photos** and tells the reviewer what they show, how sure it is, and what it would do. It never sends a crew.
- 💬 **Answers staff questions** from the city's own documents, and names its source. For "Which jobs are late now?" the program reads the live records.
- 👷 **Tells the crew what is there** in one short sentence. The order of the jobs comes from fixed rules, not from the AI.
- 🤝 **Says who could help** with a volunteer ad. Only the manager sends an invitation, and for trained work, such as electricity, the manager checks the training first.
- ☀️ **Writes a daily card** at 6:00 am. The program works out the numbers, the model writes the words.

By default the models run on the computer that hosts the AI service (`qwen3.5:9B` through Ollama). If the AI service is off, the website keeps working with plain rules.

## 🗺️ One road, twelve cities

<p>
<picture>
  <source media="(prefers-color-scheme: dark)" srcset="docs/readme/jordan-dark.svg">
  <img src="docs/readme/jordan-light.svg" alt="Jordan drawn as one road from Irbid to Aqaba with twelve cities. Irbid is open, the other eleven are getting ready. A road sign lists the five steps to open a city: city, areas, departments, people, check." width="100%">
</picture>
</p>

**Greater Irbid goes first.** The other eleven cities are in the project and getting ready. The order along the road is right, the distances are not.

The super admin opens a city in five steps: the city itself, its border and areas, its departments and hours, its first people, and one last check. Residents can only join after that last step, and the page says what is still missing. Each city sees only its own people, crews and reports.

A resident can also report in another open city. The report goes to the city they stand in, and RoadNa tells them before they send it.

## 🧩 Pop quiz

Three questions. No cheating with the source code.

<details>
<summary><b>Who can press "On my way" for a crew?</b></summary>
<br>

Only the **team leader**. Team members add photos and notes, the leader moves the job forward.

</details>

<details>
<summary><b>Can the AI close a report?</b></summary>
<br>

No. It suggests a kind and a priority. A **reviewer** gives the job out and a **supervisor** approves the repair.

</details>

<details>
<summary><b>Does the public map show who reported the pothole?</b></summary>
<br>

No. The map shows **problems, not people**.

</details>

## 🔧 Under the hood

<p>
<picture>
  <source media="(prefers-color-scheme: dark)" srcset="docs/readme/parts-dark.svg">
  <img src="docs/readme/parts-light.svg" alt="How the parts connect: the browser talks to the website (ASP.NET Core). The website keeps its data in SQL Server and asks the AI service (Python, FastAPI) with a shared key. The AI service uses a local model in Ollama. When the AI is off, plain rules take over." width="100%">
</picture>
</p>

| Folder | What it holds |
|---|---|
| 🏛️ [BackEnd](BackEnd/) | The website and its tests: ASP.NET Core MVC (.NET 10) on SQL Server, with SignalR for live messages, and Leaflet, MapLibre and Three.js in the browser |
| 🧠 [AIService](AIService/) | Python and FastAPI: report suggestions, a look at the photos, staff chat (RAG and live records) and the daily cards |
| 🗄️ [DataBase](DataBase/) | The database design site: ER diagram, schema diagram, table list, SQL script |
| 🎨 [FrontEnd](FrontEnd/) | The first clickable preview (HTML, CSS and JavaScript, sample data) |
| 📚 [docs](docs/) | The documentation, the presentation and the video |

<p><img src="docs/readme/road.svg" alt="" width="100%"></p>

## 🚀 Take it for a spin

Two programs run together, each in its own terminal: the AI service and the website. Commands are PowerShell, and each block starts in the `RoadNa` folder. You need Windows with Git, .NET 10, SQL Server (or LocalDB, which comes with Visual Studio), Python 3.12 and Ollama.

<details>
<summary><b>🧰 First time only</b></summary>
<br>

**1. Get the code.** It is a big download, because the pictures and the film are in it. `--depth 1` leaves out the old versions.

```powershell
git clone --depth 1 https://github.com/WadeaYH/RoadNa.git
cd RoadNa
```

**2. Make the two settings files.** Git ignores them, so your passwords stay on your computer.

```powershell
Copy-Item BackEnd/RoadNa.Web/.env.example BackEnd/RoadNa.Web/.env
Copy-Item AIService/.env.example AIService/.env
```

**3. Make two secret keys.** Run this twice. Each time it prints a new one.

```powershell
$b = New-Object byte[] 32; [Security.Cryptography.RandomNumberGenerator]::Create().GetBytes($b); [BitConverter]::ToString($b) -replace '-'
```

**4. Fill in the settings.**

| File | Setting | What to write |
|---|---|---|
| both | `AI_SERVICE_API_KEY` | The first key, the same in both files |
| `BackEnd/RoadNa.Web/.env` | `DB_CONNECTION` | Ready for LocalDB. For another SQL Server, use one of the other examples in the file. The database does not have to exist |
| `BackEnd/RoadNa.Web/.env` | `SIGN_UP_CODE_KEY` | The second key. Without it, nobody can create an account |
| `BackEnd/RoadNa.Web/.env` | `SEED_TEST_PASSWORD` | Your own password for the test accounts: 8 characters or more, with a capital letter, a small letter, a digit and a symbol. With the example word, or a weaker one, the site starts but makes no accounts |

Email can wait. While `SMTP_ENABLED=false`, the site shows the 6-digit code of sign up on the page itself. That happens only in Development: a public site needs the `SMTP_*` settings.

**5. Get the AI model** (6.6 GB) and install the AI service:

```powershell
ollama pull qwen3.5:9B
cd AIService
py -3.12 -m venv .venv
.\.venv\Scripts\python -m pip install -r requirements.txt
```

More about the settings: [BackEnd/README.md](BackEnd/README.md) and [AIService/README.md](AIService/README.md).

</details>

<details>
<summary><b>▶️ Every time</b></summary>
<br>

Start the AI service first. Ollama must be running, and the first start downloads about 1.7 GB of models. It is ready when it says "Application startup complete":

```powershell
cd AIService
.\.venv\Scripts\python -m uvicorn app.main:app --port 8000
```

Then the website, in a second terminal. The first start makes the database, the 12 cities, the test accounts and a few sample reports:

```powershell
dotnet run -c Release --project BackEnd/RoadNa.Web --urls http://localhost:5180
```

Open http://localhost:5180. **Ctrl+C** stops a program. Visual Studio (`RoadNa.slnx`) uses http://localhost:5197 and https://localhost:7117 instead.

To check they are up: http://localhost:5180/health and http://localhost:8000/health. The second one also names the embedding model and reranker in use.

</details>

<details>
<summary><b>🔑 Test accounts</b></summary>
<br>

Set `SEED_TEST_USERS=true` and choose your own `SEED_TEST_PASSWORD` in `BackEnd/RoadNa.Web/.env`. The website then creates one account for each role when it starts in Development, and all of them use that password. It is not written here or in git. A later change of this setting does not change accounts that exist already.

No account works? Look for "was not created" in the website's terminal: the password is too weak. Correct it and start the website again.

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
<br>

Stop the website first, or the build may say that a file is locked. The website's tests make their own `RoadNa_Tests` database on the SQL Server at `localhost`, about a minute and a half in all. Four tests are skipped, because they need a running AI service:

```powershell
dotnet test BackEnd/RoadNa.Tests -c Release
```

With LocalDB, or another server, say it first in the same terminal:

```powershell
$env:TEST_DB_CONNECTION = "Server=(localdb)\MSSQLLocalDB;Database=RoadNa_Tests;Trusted_Connection=True;TrustServerCertificate=True;MultipleActiveResultSets=true"
```

The AI service:

```powershell
cd AIService
.\.venv\Scripts\python -m pytest -q
```

</details>

<details>
<summary><b>🎨 The first preview</b></summary>
<br>

It needs Node.js.

```powershell
cd FrontEnd
node tools/serve.mjs
```

Open http://127.0.0.1:4173. The database design site is at http://127.0.0.1:4173/database/ while the server runs, or open `DataBase/database.html` directly.

Check the preview: `cd FrontEnd`, then `node tools/check.mjs`.

</details>

## 🚧 Still under construction

Like any good road: the screens are in English only for now, the vehicles on the live map are drawn (there is no vehicle GPS yet), and it has not been tried on a real phone, in Firefox or Safari, or with a screen reader. The care words that crews read on a job were written for this project: a safety officer must read them before a real city uses them.

<p align="center">🕳️ ➜ 📸 ➜ 👷 ➜ ✨<br><sub>Fewer potholes, one photo at a time.</sub></p>
