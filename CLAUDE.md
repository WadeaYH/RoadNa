# RoadNa JO

Issue-reporting platform for Jordan's municipalities: residents report, the city assigns, crews fix, supervisors check.
ASP.NET Core MVC (.NET 10) on SQL Server, plus a Python AI service that uses a local model.

## Commands (PowerShell, from the `RoadNa` folder)
- Build: `dotnet build BackEnd/RoadNa.Tests -c Release`
- Test: `dotnet test BackEnd/RoadNa.Tests -c Release` (4 live AI tests are skipped)
- AI tests: `cd AIService; .\.venv\Scripts\python -m pytest -q`
- Website: `dotnet run -c Release --project BackEnd/RoadNa.Web --urls http://localhost:5180` (this opens the real `RoadNa` database; for tests set `DB_CONNECTION` to a copy first, see `.claude/HANDOFF.md`)
- AI service: `cd AIService; .\.venv\Scripts\python -m uvicorn app.main:app --port 8000` (Ollama must be running)
- New migration (unverified): `cd BackEnd/RoadNa.Web; dotnet ef migrations add <Name>`

The owner's own site runs from the Debug build on port 5197 and his AI service on 8000. Use Release and other ports, and leave his running.

## Working with the owner
- Call him SE.Wadea.
- He commits and pushes. Do no git actions and do not offer to commit; just say what is not committed. Never add co-author or attribution lines for Claude.
- Ask his choices with the question card: up to 4 questions, the recommended option first.
- Simple first, in simple words. Stop after each phase and wait for his OK.
- Notes: `.claude/HANDOFF.md` is the current state. Section 16 of `PROJECT-HANDOFF.md` is the history; add to it when a phase is finished. No other planning files.

## Conventions
- Controllers are thin, services hold the rules, and only repositories touch the `DbContext`.
- No inline CSS or JS in views. Colours come from the tokens in `wwwroot/css/base.css`, not hex values in pages.
- Sentence case. No em dashes in the interface text.
- Animations play once, then rest, and show the final state with reduced motion. One exception, his choice: the street lamps on the account pages go off and on all the time. A small button there stops them, and they hold still while somebody types.
- Staff pages have three looks (dark, light, glass); all other pages have dark and light.

## Gotchas
- A form that really posts needs `data-server`, or `wwwroot/js/ui.js` stops it silently.
- `RoadNa.ask({...})` needs a `work` function that returns a promise of `{ ok, error }`.
- In Razor, `word@Html.Raw(x)` is read as an email address. Write `word@(Html.Raw(x))`.
- Each city's data is kept apart by EF global query filters. Do not bypass them.
- What a resident or the public sees as status comes only from `Infrastructure/ReportStatus.cs`.
- CSS and JS changes are live; `.cs` and `.cshtml` changes need a rebuild. Stop your own running copy first, because it locks the files.
- Settings given as environment variables win over `BackEnd/RoadNa.Web/.env`. Use that to point tests at another database.

## Never
- Delete files: move them to an `archive/` folder. The owner wants the old versions kept.
- Edit `FrontEnd/`, except its `archive/`. It is the old static reference.
- Invent data. Names and numbers in the design pictures are samples; without real data, leave that part out.
- Show residents or the public crew names, or a promised repair time.
- Test on the `RoadNa` database. Use a copy, and never send real email from a test.
- Copy a password or key from `.env` or `README-QUICK-START.md` into another file or the chat.
- Add a package, table, migration, route or permission change without asking first.
