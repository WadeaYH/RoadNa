"""The words of the project report. report.py turns them into the Word file. [[text]] is for the owner to fill in."""

ME = "Wadea Belal Mohammad Saeed Yawanseh"


def write(r):
    h1, h2, p, label, bullets, numbered, table, figure = r.h1, r.h2, r.p, r.label, r.bullets, r.numbered, r.table, r.figure

    # ---- Cover ----
    r.para(r.run("GRADUATION PROJECT", bold=True, colour="142B4A", size=60), None, '<w:spacing w:before="120" w:after="0" w:line="240" w:lineRule="auto"/>')
    r.para(r.run("DOCUMENTATION", bold=True, colour="13A6A0", size=44), None, '<w:spacing w:after="120" w:line="240" w:lineRule="auto"/>')
    r.para(r.picture("images/hall.jpg", 9994, "A model city with a pothole reported in front of the city hall"), None, '<w:spacing w:after="160"/>')
    r.para(r.run("RoadNa JO", bold=True, colour="142B4A", size=44), None, '<w:spacing w:after="20" w:line="240" w:lineRule="auto"/>')
    r.para(r.run("Residents report street problems. Their city fixes them.", size=24), None, '<w:spacing w:after="160"/>')
    table(None, "", [35, 65], ("PROJECT INFORMATION", "DETAILS"), ("Project title", "RoadNa JO"), ("Team name", "[[Team name]]"), ("Team members", ME), ("Main technical trainer / Supervisor", "[[Trainer's name]]"),
          ("Academy / Location", "Orange Coding Academy, [[Amman / Irbid / Zarqa / Balqa / Aqaba]]"), ("Cohort", "[[Cohort number]]"), ("Submission date", "[[DD Month YYYY]]"), ("Project version", "1.0"))
    r.para(r.run("Build • Document • Demonstrate", bold=True, colour="F58220", size=26), None, '<w:spacing w:before="80"/>')

    r.para(r.run("Contents", bold=True, colour="142B4A", size=42), None, '<w:pageBreakBefore/><w:spacing w:after="160"/>')
    r.contents()
    r.para(r.run("Document Control", bold=True, colour="13A6A0", size=28), None, '<w:keepNext/><w:spacing w:before="320"/>')
    table(None, "", [12, 24, 34, 30], ("Version", "Date", "Prepared by", "Change summary"), ("0.1", "24 December 2026", ME, "First documentation"), ("1.0", "[[Submission date]]", ME, "Final submission, in the academy's format"))

    # ---- 1 ----
    h1("1. Project Overview")
    h2("1.1 Project Summary")
    label("Project summary", "RoadNa JO is a website for reporting street problems in Jordan's municipalities, such as potholes, broken street lights, full bins and blocked drains. A resident sends a photo from the place of the problem. The municipality reviews it, gives it to a maintenance crew, and checks the repair before the report closes. The resident can follow it until it is fixed.")
    p("It also gives each city a dashboard, maps, deadlines, community votes, volunteer work, a budget page, and an AI helper that runs on the city's own computer.")
    h2("1.2 Problem Statement")
    label("Problem", "When people see a damaged road or a dark street, they often do not know which office is responsible, or what happened after they told someone. The city, for its part, needs one place that shows what is broken, where it is, and who is fixing it.")
    label("Current challenges", "A phone call or a social media post usually has no exact place and no proof of the repair. The same problem can be reported many times, and nobody can easily see which jobs are late. These points come from the project's own analysis; no survey was done.")
    h2("1.3 Proposed Solution")
    label("Solution", "One report follows one path, from the first photo to the checked repair. Every step has one responsible person, and each move is saved with who did it and when. A repair needs a before photo and an after photo, and a supervisor compares them before the resident reads \"Fixed\".")
    h2("1.4 Project Objectives")
    bullets("Let a resident report a street problem from a phone in four short steps.", "Give every report an owner, a deadline and a history.", "Close a report only after a supervisor has compared the before and after photos.",
            "Show each city its own work on a dashboard and on maps, apart from every other city.", "Use AI to help staff, while people make every decision.")
    h2("1.5 Target Users")
    table("Target users", "What each role needs, and what it gets.", [18, 36, 46], ("User type", "Needs / goals", "How the system supports them"),
          ("Resident", "Report a problem and know what happened", "Four-step report, status, messages, rating, votes, volunteer work"),
          ("Reviewer", "Sort new reports quickly", "Photo, map, suggested kind and priority, duplicate warning, free crews"),
          ("Team leader", "Know the next job and move it on", "One main button for the next step, directions, photos, notes"),
          ("Team member", "See the crew's jobs and help", "The same jobs, with photos and notes"),
          ("Supervisor", "Make sure that work is good and on time", "Before and after comparison, approval, send back, deadlines"),
          ("Manager", "See the whole city and decide", "Dashboard, late jobs, maps, votes, volunteers, budget"),
          ("Super admin", "Run the platform for all cities", "Cities, staff accounts, AI documents"))
    h2("1.6 Project Scope")
    label("In scope", "resident reporting, review and assignment, crew work, supervisor checks, deadlines, dashboard, five maps, community votes, volunteer work, budget and costs, staff accounts, messages, and the AI helper.")
    label("Out of scope", "online payment, vehicle GPS devices, a phone app from an app store, Arabic screens, and work outside Jordan.")
    h2("1.7 Expected Value / Impact")
    label("Expected value", "Residents get an answer instead of silence. Crews get an exact place and a photo before they drive. Managers see late work early. The city keeps a history with proof for every repair. These benefits are expected; they have not been measured with a real city yet.")
    h2("1.8 Business Model")
    label("Who pays", "the municipality. It subscribes to one yearly plan. Residents never pay.")
    label("Price", "agreed with each city, because cities differ in size and needs.")
    table("Subscription plans", "A proposal. Every plan has the whole platform; larger cities get more support.", [22, 39, 39], ("Plan", "What the city gets", "Support"),
          ("Small city", "The whole platform", "Setup and training"), ("Medium city", "The whole platform", "Setup, training and faster support"), ("Large city", "The whole platform on its own server", "All of that, and a named contact"))
    p("**How a city starts:** one month of setup, then a free two-month pilot. The yearly plan starts only if the city wants to go on. No municipality has signed yet.")

    # ---- 2 ----
    h1("2. Requirements & Analysis")
    h2("2.1 Stakeholders")
    table("Stakeholders", "Who is affected by the system.", [26, 44, 30], ("Stakeholder", "Role / interest", "Involvement"), ("Residents", "Want problems fixed and an honest answer", "User"), ("Municipality managers", "Responsible for the service and its cost", "User and future customer"),
          ("Reviewers and supervisors", "Run the work each day", "User"), ("Maintenance crews", "Do the repairs", "User"), ("Trainer and evaluation panel", "Check the quality of the project", "Approver"))
    h2("2.2 User Stories")
    table("User stories", "The main needs, with how each one is checked.", [9, 47, 11, 33], ("ID", "User story", "Priority", "Acceptance criteria"),
          ("US-01", "As a resident, I want to send a photo with the place, so that the city finds the problem.", "High", "The report gets a number and appears in the review list"),
          ("US-02", "As a resident, I want to follow my report, so that I know what is happening.", "High", "Status and dates show on the report, and a message arrives"),
          ("US-03", "As a resident, I want to reopen a bad repair, so that it is fixed properly.", "Medium", "\"It broke again\" works for 30 days after closing"),
          ("US-04", "As a reviewer, I want to give a report to a free crew, so that work starts.", "High", "The crew sees the job, and the resident sees In progress"),
          ("US-05", "As a reviewer, I want to join duplicates, so that one problem is one job.", "Medium", "The later report points to the first one"),
          ("US-06", "As a team leader, I want one clear next step, so that I can work fast outdoors.", "High", "One main button, in the right order"),
          ("US-07", "As a supervisor, I want to compare the photos, so that only good work closes.", "High", "Approval needs three ticks; a send back needs a reason"),
          ("US-08", "As a manager, I want to see late jobs, so that I can decide in time.", "High", "Late jobs show on the dashboard and the maps"),
          ("US-09", "As a manager, I want to ask residents a question, so that the city hears them.", "Medium", "One vote per person; results show after closing"),
          ("US-10", "As a super admin, I want each city kept apart, so that data stays private.", "High", "A user of one city cannot open another city's data"))
    h2("2.3 Functional Requirements")
    table("Functional requirements", "What the system does, linked to the stories.", [9, 58, 13, 20], ("ID", "Requirement", "Priority", "Related user story"),
          ("FR-01", "The system shall accept a report only with 1 to 5 photos, a live place and a description.", "High", "US-01"),
          ("FR-02", "The system shall refuse a place that is less exact than 100 m, older than 3 minutes or outside Jordan.", "High", "US-01"),
          ("FR-03", "The system shall suggest the kind and the priority of a new report.", "Medium", "US-04"),
          ("FR-04", "The system shall show residents only Received, In progress, Fixed or Rejected.", "High", "US-02"),
          ("FR-05", "The system shall warn the reviewer about the same kind of problem within 100 m.", "Medium", "US-05"),
          ("FR-06", "The system shall put a report on a waiting list when no crew is free.", "High", "US-04"),
          ("FR-07", "The system shall not start work without a before photo, or accept it without an after photo.", "High", "US-06, US-07"),
          ("FR-08", "The system shall tell the manager when the same job is sent back a second time.", "Medium", "US-07, US-08"),
          ("FR-09", "The system shall set a deadline from the city and the priority of the report.", "High", "US-08"),
          ("FR-10", "The system shall allow one changeable vote per resident until the vote closes.", "Medium", "US-09"),
          ("FR-11", "The system shall limit every staff page to the user's role and city.", "High", "US-10"))
    h2("2.4 Non-Functional Requirements")
    bullets("**Performance:** a new report waits at most 4 seconds for the AI, then keyword rules decide. Long lists come in pages. No load test has been done.",
            "**Security:** sign-in with a password or a passkey, a role check on the server, separate data for each city, and checked photo uploads.",
            "**Usability:** resident and crew pages are made for a phone first, with one main action on each screen. Screens work with a keyboard and with reduced motion.",
            "**Compatibility:** checked in Microsoft Edge from 320 to 1920 pixels wide. Firefox, Safari and real phones have not been tested.",
            "**Availability / reliability:** the website keeps working when the AI service is off. A health page shows if the database can be reached.")
    h2("2.5 Use Case Description")
    table("Use case: report a street problem", "The most important use case in the system.", [22, 78], ("Item", "Description"), ("Use case name", "Report a street problem"), ("Primary actor", "Resident"),
          ("Preconditions", "The resident is signed in, belongs to a live city, and stands at the problem"),
          ("Main flow", "1. Take at least one photo.\n2. Allow the live location and check the pin.\n3. Describe the problem and confirm its kind.\n4. Read the summary and send it."),
          ("Alternative / error flow", "Location is off, not exact enough or old: the page says what to do.\nNo connection: the photos and text stay on the page, and the resident tries again."),
          ("Postconditions", "The report is saved with its number and history. The resident and the city's reviewers get a message."))
    h2("2.6 Business Rules & Constraints")
    label("Business rules", "")
    bullets("A report is never anonymous, but the public map does not name the reporter.", "Residents never see crew names or a promised repair time.", "Only the team leader moves a job to its next step.", "A crew works on one job at a time.",
            "A resident can change or withdraw a report only before the city reviews it.", "A critical report can take a crew that has not started its current job.")
    table("Time to fix, by priority", "The starting values for a new city. The deadline of a job is counted from the moment a crew gets it.", [34, 33, 33], ("Priority", "Respond within", "Fix within"), ("Critical", "1 hour", "4 hours"), ("High", "4 hours", "3 days"), ("Medium", "1 day", "7 days"), ("Low", "2 days", "14 days"))
    label("Constraints", "one developer, sample data instead of a real city's data, no vehicle GPS, and city borders taken from open map data at governorate level.")

    # ---- 3 ----
    h1("3. System Design")
    h2("3.1 System Architecture")
    label("Architecture overview", "The website makes its pages on the server. Controllers take the request, services hold the rules, and only repositories touch the database. The AI is a separate Python service, reached with a shared key, and it has no access to the database.")
    figure("System architecture", "The website is the only part that talks to the database and to the AI service.", ("diagrams/architecture.png", 8300))
    h2("3.2 System Workflow")
    label("Workflow explanation", "The path below is the heart of the project. Orange marks a decision or a stop.", keep=True)
    figure("Report workflow", "From the resident's photo to a checked repair, with every way back.", ("diagrams/workflow.png", 8900))
    h2("3.3 UML Diagrams")
    figure("Use case diagram", "The seven roles, and a visitor without an account. A team leader can also do what a team member does.", ("diagrams/use-case.png", 8900))
    figure("Activity diagram: sending a report", "The checks on the phone and again on the server.", ("diagrams/activity.png", 8900))
    figure("Sequence diagram: saving a report", "How the parts talk to each other when a resident presses Send.", ("diagrams/sequence.png", 9000))
    h2("3.4 Database Design")
    label("Database overview", "The SQL Server database has 53 tables and 7 views, in third normal form. Entity Framework Core creates it with 17 migrations. The table explains the most important ones and the diagram shows 16 of them; the full design is in the DataBase folder of the repository.")
    table("Main tables", "What the most important tables hold.", [20, 38, 42], ("Table / Entity", "Purpose", "Important fields / relationships"),
          ("municipality", "A city on the platform", "status, boundary; almost everything belongs to one"), ("app_user", "Every account, resident or staff", "role, municipality_id, home_area_id"),
          ("report", "A problem that a resident sent", "reference, stage, priority, place; links to reporter, category and area"), ("work_order", "The job of a crew for a report", "status, due_at; links to report and team; rework_of_id for repeated work"),
          ("work_photo", "Before and after photos", "kind, taken_by_id, work_order_id"), ("work_check", "The supervisor's decision", "decision, reason, supervisor_id"),
          ("report_event", "The history of a report", "event_type, actor_id, created_at"), ("sla_target", "The city's times for each priority", "respond_hours, fix_hours"),
          ("proposal", "A question to residents", "closes_at; options, votes and one decision"), ("volunteer_ad", "Help that a city asks for", "kind, spots; applications from residents"))
    figure("Entity relationship diagram of the main tables", "PK is a primary key and FK is a foreign key. Some links are left out to keep it readable, such as report to municipality and team to its leader.", ("diagrams/erd.png", 9900))
    h2("3.5 UI/UX Design")
    label("Design approach", "One font (Inter), one teal accent, and colour used for the state of the work. Residents and crews get large buttons and one main action. Staff get a side menu with only their own pages. Animations play once and then rest.")
    figure("The three looks of the staff pages", "Light, dark and glass. All other pages have light and dark.", ("images/big-light.jpg", 3080), ("images/big-dark.jpg", 3080), ("images/big-glass.jpg", 3080))
    h2("3.6 API & Third-Party Integrations")
    table("Services the system uses", "The first five rows are routes of the project's own AI service.", [24, 32, 30, 14], ("API / Service", "Purpose", "Main request / data", "Status"),
          ("AI: analyze-report", "Suggest kind and priority", "POST /analyze-report", "Implemented"), ("AI: chat", "Answer staff from documents", "POST /chat", "Implemented"), ("AI: briefing", "Write the daily card", "POST /briefing", "Implemented"),
          ("AI: summarize", "Short text for staff", "POST /summarize", "Implemented"), ("AI: documents", "Keep the city documents up to date", "PUT, DELETE /documents/{id}\nPOST /documents/sync", "Implemented"),
          ("Ollama", "Run the language model locally", "qwen3.5:9B", "Implemented"), ("OpenStreetMap", "Street map pictures", "Map tiles, with credit", "Implemented"), ("OpenFreeMap", "Streets of the 3D live map", "Vector tiles, with credit", "Implemented"),
          ("Email (SMTP)", "Password reset and messages", "MailKit", "Implemented, off until it is set up"), ("Vehicle GPS", "Real vehicle positions", "None", "Not implemented"))
    h2("3.7 Security & Permissions")
    label("Security approach", "")
    bullets("**Sign-in:** a password of 8 characters or more with mixed characters, or a passkey (face or fingerprint). Five wrong tries lock the account for 15 minutes.", "**Roles:** the server checks the role before it opens any signed-in page.",
            "**City data:** a filter inside the data layer keeps each city's rows apart, so a page cannot forget it.", "**Forms:** every form that changes data carries an anti-forgery token, and the server checks every value again.",
            "**Photos:** only JPG and PNG up to 10 MB. The content is checked, the file gets a random name, and only signed-in people can open it.", "**Secrets:** passwords and keys stay in settings files that are not in the repository.")

    # ---- 4 ----
    h1("4. Implementation")
    h2("4.1 Technology Stack")
    table("Technology stack", "What the project is built with.", [16, 38, 46], ("Layer", "Technology / Tool", "How it is used"), ("Frontend", "HTML, CSS, JavaScript, Razor views\nLeaflet, MapLibre, Three.js", "Pages made on the server, with the project's own CSS and scripts\nStreet maps and the 3D city"),
          ("Backend", "C#, ASP.NET Core MVC, .NET 10\nASP.NET Core Identity", "Pages, rules and roles\nPasswords, lockout and passkeys"), ("Database", "SQL Server, Entity Framework Core 10", "Data, migrations, and shapes of city borders"),
          ("AI", "Python 3.12, FastAPI, Ollama\nqwen3.5:9B, Qwen3-Embedding-0.6B, bge-reranker-v2-m3", "The AI service\nText, search by meaning, and ordering of results"), ("Tools", "Git, GitHub, xUnit, pytest", "Versions of the code, and automatic tests"), ("Deployment", "A Windows computer", "Local run; not on a public server yet"))
    h2("4.2 Implemented Modules & Features")
    table("Modules", "Status in version 1.0.", [18, 50, 20, 12], ("Module / feature", "Description", "Main user", "Status"),
          ("Accounts", "Sign up, sign in, passkeys, password reset, seven roles", "Everyone", "Completed"), ("Reporting", "Four-step report, status, edit, withdraw, rate, reopen", "Resident", "Completed"), ("Neighbours", "Support, follow and comment on open reports", "Resident", "Completed"),
          ("Review and assign", "Confirm, join duplicates, turn down, give to a crew", "Reviewer", "Completed"), ("Crew work", "Job steps, photos, notes, returning a job", "Crew", "Completed"), ("Check work", "Compare photos, approve, send back", "Supervisor", "Completed"),
          ("Deadlines", "Late jobs, more time, sending a job to the manager", "Supervisor, manager", "Completed"), ("Dashboard and maps", "City view, operations map, live map, heat map, public map", "Manager, reviewer", "Completed"), ("Votes", "Questions, options, results and a decision", "Manager, resident", "Completed"),
          ("Volunteer work", "City rules, signature, ads and offers", "Manager, resident", "Completed"), ("Budget", "Budgets, costs and transfers of departments", "Manager", "Completed"), ("AI helper", "Suggestion, staff chat and daily card", "Staff", "Completed"),
          ("Crews", "Create, change and close crews; move people; history of changes", "Manager, supervisor", "Completed"), ("Vehicles", "Shown with their crews and on the live map; no GPS and no pages of their own yet", "Manager", "Partial"))
    h2("4.3 Key Implementation Details")
    label("Technical explanation", "")
    bullets("**One status for the public.** Staff work with nine stages. One class turns them into the few words that a resident sees, so every page agrees.", "**Two people at the same moment.** If two reports ask for the same number, the database refuses the second one, and the service takes the next number.",
            "**Emergencies.** A critical report goes first. If no crew is free, a crew that has not started its job is moved, and its old job waits behind the emergency.", "**AI with limits.** The program works out the numbers of the daily card. The model writes the words, and a sentence that the facts do not support is removed.",
            "**Answers with a source.** The staff chat searches the city's documents by meaning and by words, only in documents that the person's city and role may read, and names the source.")
    h2("4.4 Application Screenshots")
    p("The pictures show one report, RN-2026-0111, that was sent through the running website on 25 December 2026. The names, photos and other reports are sample data.")
    figure("Sending a report", "The photo, the live place on the map, and the number that the resident gets.", ("images/one-photo.jpg", 2750), ("images/one-place.jpg", 2750), ("images/one-sent.jpg", 2750))
    figure("Review and assign", "The reviewer sees the photo, the place, the suggestion and a free crew on one page.", ("images/one-review.jpg", 9600))
    figure("The crew's phone", "The next step is always the yellow button. The job cannot be sent without both photos.", ("images/one-job.jpg", 2750), ("images/one-repair.jpg", 2750))
    figure("Check work", "The supervisor drags across the photos and ticks three checks before approving.", ("images/one-check.jpg", 9600))
    figure("The resident's answer", "The report is fixed, with its history. The home page shows the news.", ("images/one-fixed.jpg", 2750), ("images/one-news.jpg", 2750))
    figure("Manager's dashboard", "What needs a decision today, with the daily AI card.", ("images/big-light.jpg", 9600))
    figure("City view", "A model city that carries the open reports of the database. Its buildings open the work of each office.", ("images/big-city.jpg", 9600))
    figure("Live map", "Open jobs on the streets of Irbid. The vehicle positions are drawn.", ("images/big-map.jpg", 9600))
    figure("Staff AI chat", "A real answer from the local model, with its source.", ("images/chat.jpg", 3600))
    h2("4.5 Source Code Repository")
    label("Repository URL", "https://github.com/WadeaYH/RoadNa")
    label("Branch / release", "main, commit 85a40c5 (25 December 2026) [[change this if you submit a later one]]")

    # ---- 5 ----
    h1("5. Testing & Results")
    h2("5.1 Testing Approach")
    label("Testing approach", "Automatic tests check the rules of the website against a real SQL Server test database, and the AI service with its own tests. Pages were checked in Microsoft Edge at phone, tablet and computer sizes. The full path of a report was also run by hand on a copy of the database.")
    table("Automatic tests", "Run on version 85a40c5.", [40, 20, 20, 20], ("Test set", "Passed", "Skipped", "Failed"), ("Website (xUnit), 25 December 2026", "508", "4", "0"), ("AI service (pytest), 24 December 2026", "166", "1", "0"))
    p("The four skipped website tests need a running AI service.")
    h2("5.2 Test Cases & Results")
    ok = "As expected"
    table("Test cases", "TC-01 to TC-05 were done by hand in the browser on 25 December 2026, on version 0301356. The others are automatic tests.", [9, 18, 30, 21, 12, 10], ("Test ID", "Feature / scenario", "Steps / test data", "Expected result", "Actual result", "Status"),
          ("TC-01", "Send a report", "Resident: one photo, a place 6 m exact, description, Send", "The report gets a number", "RN-2026-0111", "Pass"), ("TC-02", "Give it to a crew", "Reviewer: set High, choose the free crew, Send", "A job is made; status is In progress", "WO-2026-0011", "Pass"),
          ("TC-03", "Do the work", "Leader: on my way, arrived, before photo, start, after photo, send", "Each step opens in order; the job waits for a check", ok, "Pass"), ("TC-04", "Approve the repair", "Supervisor: three ticks, Approve", "The report closes", ok, "Pass"), ("TC-05", "Tell the resident", "Resident: open the report", "\"The problem is fixed\" with both photos", ok, "Pass"),
          ("TC-06", "Wrong location", "Send a report with a missing, inexact or old place", "Refused with a reason", ok, "Pass"), ("TC-07", "No photo", "Send a report without a photo", "Refused with a reason", ok, "Pass"), ("TC-08", "Late reopening", "Reopen a report after 30 days", "Refused", ok, "Pass"),
          ("TC-09", "Voting rules", "Vote, change the vote, then vote as a person from another city", "One vote is counted; the other person is refused", ok, "Pass"), ("TC-10", "Another city's data", "Open a message and a report of another city", "They stay closed", ok, "Pass"),
          ("TC-11", "Made-up AI answer", "The AI returns a kind and priority that do not exist", "The answer is ignored", ok, "Pass"), ("TC-12", "After photo", "Send finished work without a new after photo", "It cannot be sent", ok, "Pass"))
    h2("5.3 User Feedback")
    label("Feedback method", "No session with residents or city staff has been held yet. [[Add how you asked people, if you did]]")
    label("Key findings", "[[Add what they said and what you changed]]")
    h2("5.4 Results Against Objectives")
    table("Objectives and evidence", "How far each objective of section 1.4 was reached.", [36, 46, 18], ("Objective", "Evidence / result", "Status"), ("Report from a phone in four steps", "TC-01, Figure 4.1; checked at phone size, not on a real phone", "Partially achieved"), ("Owner, deadline and history", "TC-02, TC-03, Table 2.5", "Achieved"),
          ("Close only after a comparison", "TC-04, TC-12, Figure 4.4", "Achieved"), ("Dashboard and maps for each city", "TC-10, Figures 4.6 to 4.8", "Achieved"), ("AI that helps, people who decide", "TC-11, Figures 4.2 and 4.9", "Achieved"))
    h2("5.5 Known Issues & Limitations")
    table("Known limits", "What is not finished or not tested.", [44, 14, 42], ("Issue / limitation", "Impact", "Workaround / next action"), ("Screens are in English only", "High", "Add Arabic screens; the staff chat can already answer in Arabic"), ("Not on a public server", "High", "Choose hosting and set up HTTPS"), ("Not tested on real phones, Firefox, Safari or with a screen reader", "Medium", "Test before a pilot"),
          ("No vehicle GPS", "Medium", "Positions are drawn and labelled as drawn"), ("Email is off until it is set up", "Low", "Messages show inside the website"), ("City borders are those of the governorate", "Medium", "Ask for the official municipal borders"))

    # ---- 6 ----
    h1("6. Project Management")
    h2("6.1 Development Methodology")
    label("Methodology", "The work was done in small phases. Each phase had a written plan, was built and tested, and was reviewed before the next one began. Decisions and open points were kept in a project log.")
    h2("6.2 Team Roles & Responsibilities")
    table("Team", "The repository has one author.", [34, 26, 40], ("Team member", "Role", "Main responsibilities"), (ME, "Product owner and full-stack developer", "Idea, flow, design decisions, website, database, AI service, testing and documents"))
    h2("6.3 Project Timeline & Milestones")
    table("Timeline", "The actual dates come from the history of the repository.", [26, 17, 22, 35], ("Phase / milestone", "Planned date", "Actual date", "Deliverable / outcome"), ("Planning", "[[Date]]", "[[Date]]", "The idea, the roles and the flow of a report"), ("Analysis & Design", "[[Date]]", "14 October to 5 November 2026", "Clickable screens and the database design"),
          ("Development: website", "[[Date]]", "23 November to 10 December 2026", "Database, sign-in, rules and pages on real data"), ("Development: AI and new look", "[[Date]]", "21 to 24 December 2026", "Local AI, three looks, maps, phone screens"), ("Testing & Finalization", "[[Date]]", "24 to 25 December 2026", "674 automatic tests passed, documents and presentation"))
    h2("6.4 Sprint Summary")
    p("The project did not use fixed sprints. The table shows the main groups of phases.")
    table("Phases", "What each group of phases delivered.", [20, 28, 32, 20], ("Phase group", "Goal", "Completed work", "Review / outcome"), ("Screens first", "Agree on the flow", "All screens with sample data", "Became the reference"), ("Backend", "Make it real", "Database, roles, services, tests", "Pages show saved data"),
          ("AI", "Help the staff", "Suggestion, chat, daily card", "Runs on a local model"), ("New design", "Clear and fast to use", "Staff frame, phone screens, maps", "Three looks"))
    h2("6.5 Challenges & Solutions")
    table("Challenges", "Problems met during the work.", [32, 38, 30], ("Challenge", "How it was addressed", "Lesson learned"), ("One city must never see another city's data", "One filter in the data layer, with tests", "Put a safety rule in one place"), ("A language model can invent facts", "The program counts; the model only writes", "Do not ask a model for numbers"),
          ("A slow model could block a resident", "A 4-second limit, then keyword rules", "Plan for the service to fail"), ("Staff steps confused the resident's view", "Four simple words for the public", "Show people only what they need"), ("Long lists and full maps became slow to read", "Pages, filters and a limit on pins", "Test with a lot of data"))
    h2("6.6 Team Contribution")
    label("Contribution summary", "[[Write in your own words what you did, and any help or tools you used]]")

    # ---- 7 ----
    h1("7. Deployment & User Guide")
    h2("7.1 Deployment Overview")
    label("Live application URL", "none yet; the project runs on a local computer.")
    label("Deployment platform", "Windows with SQL Server, .NET 10, Python 3.12 and Ollama. The website and the AI service are two separate programs.")
    h2("7.2 Installation & Setup")
    numbered("Install .NET 10, SQL Server, Python 3.12 and Ollama. Then run: ollama pull qwen3.5:9B", "Get the code: git clone https://github.com/WadeaYH/RoadNa.git", "Install the AI service: in the AIService folder, run py -3.12 -m venv .venv and then .\\.venv\\Scripts\\python -m pip install -r requirements.txt",
             "Copy each .env.example file to .env, and fill in the database connection and one shared AI key.", "Start the AI service from the AIService folder: .\\.venv\\Scripts\\python -m uvicorn app.main:app --port 8000", "Start the website from the RoadNa folder: dotnet run --project BackEnd/RoadNa.Web --urls http://localhost:5180. The first start creates the database.")
    h2("7.3 User Guide")
    table("Main tasks", "How to do the most common tasks.", [22, 50, 28], ("Task", "Steps", "Expected outcome"), ("Register", "1. Open Sign up.\n2. Choose your city and area.\n3. Fill in your details and create the account.", "You reach your home page"), ("Report a problem", "1. Press the camera button.\n2. Take a photo and allow your location.\n3. Describe it and send it.", "You get a report number"),
          ("Give a report to a crew", "1. Open Review and assign.\n2. Choose a report and its urgency.\n3. Choose a crew and send it.", "The crew sees a new job"), ("Finish a job", "1. Press the yellow button for each step.\n2. Take the before and after photos.\n3. Send it for checking.", "The supervisor sees it"), ("Approve a repair", "1. Open Check work.\n2. Compare the photos and tick the checks.\n3. Approve it or send it back.", "The resident is told"))
    h2("7.4 Demo Accounts")
    table("Demo accounts", "They exist only in a development copy. The password is given to the evaluator separately.", [24, 36, 40], ("Role", "Demo username / email", "Access notes"), ("Resident", "resident@roadna.test", "Own reports, votes, volunteer work"), ("Reviewer", "reviewer@roadna.test", "Review, maps, archive"), ("Team leader", "leader@roadna.test", "Moves the crew's jobs"), ("Team member", "member@roadna.test", "Photos and notes"),
          ("Supervisor", "supervisor@roadna.test", "Check work, deadlines"), ("Manager", "manager@roadna.test", "Everything in one city"), ("Super admin", "admin@roadna.test", "All cities, accounts, AI documents"))

    # ---- 8 ----
    h1("8. Conclusion & Future Work")
    h2("8.1 Conclusion")
    label("Conclusion", "RoadNa JO turns a street problem into a clear path with an owner, a deadline and proof. The whole path works today, from a resident's photo to a checked repair, together with the tools that a city needs around it. The next step is to test it with real people and a real municipality.")
    h2("8.2 Key Achievements")
    bullets("A complete report path for seven roles, proven with one real run and 674 automatic tests.", "Data of many cities in one system, kept apart in the data layer.", "An AI helper that runs locally, names its sources, and is never needed for the website to work.", "Maps and a 3D city that show the reports in the database.")
    h2("8.3 Future Enhancements")
    table("Future work", "None of these is finished in this version.", [38, 44, 18], ("Proposed enhancement", "Expected benefit", "Priority"), ("Arabic screens", "Everyone in Jordan can use it with ease", "High"), ("Public hosting and a pilot with one city", "Real use and real feedback", "High"), ("Vehicle pages", "Mark a vehicle out of work and replace it", "High"),
          ("City setup in five steps", "A new city can start sooner", "Medium"), ("AI chat for residents", "Quick answers about reports and rules", "Medium"), ("A true check of who a person is", "The names are checked by rules and a local model only; a real check needs an official identity service", "Medium"), ("The crew leader takes vehicle photos", "The photos stay up to date without the manager", "Low"), ("Vehicle GPS", "True positions on the live map", "Low"))
    h2("8.4 Lessons Learned")
    label("Lessons learned", "Agreeing on the flow before writing code saved time. A rule that lives in one place is easier to test. AI is most useful when the system also works without it. [[Add what you learned, in your own words]]")

    # ---- 9 ----
    h1("9. References & Appendices")
    h2("9.1 References")
    bullets("Microsoft, ASP.NET Core documentation, https://learn.microsoft.com/aspnet/core", "Microsoft, Entity Framework Core documentation, https://learn.microsoft.com/ef/core", "FastAPI documentation, https://fastapi.tiangolo.com", "Ollama, https://ollama.com",
            "OpenStreetMap contributors, map data under the ODbL licence, https://www.openstreetmap.org/copyright", "OpenFreeMap, https://openfreemap.org", "Overture Maps Foundation, building shapes, https://overturemaps.org", "Leaflet, https://leafletjs.com, MapLibre, https://maplibre.org, and Three.js, https://threejs.org")
    p("[[Add the date you last opened these pages]]")
    h2("9.2 Glossary")
    table("Glossary", "Words used in this document.", [24, 76], ("Term / abbreviation", "Definition"), ("Report", "One street problem that a resident sent, with a number such as RN-2026-0111"), ("Job (work order)", "The work of a crew on a report, with a number such as WO-2026-0011"), ("Send back", "The supervisor did not accept the work, and the crew must do it again"),
          ("Reopen", "A resident says that a repair did not last"), ("Passkey", "Signing in with a face, a fingerprint or a device PIN instead of a password"), ("ERD", "Entity relationship diagram: the tables and how they are linked"), ("MVC", "Model, view, controller: a way to separate data, pages and requests"), ("3NF", "Third normal form: nothing is stored twice"))
    h2("9.3 Appendices")
    bullets("Full database design, with every table and the SQL script: the DataBase folder of the repository.", "Test code: BackEnd/RoadNa.Tests and AIService/tests.", "Presentation: docs/RoadNa-presentation.html.", "Example settings without secrets: the .env.example files.")

    h1("Final Submission Checklist")
    done = ["The problem, target users, objectives, and scope are clearly explained.", "Requirements are specific and traceable to user needs.", "System architecture, workflow, and database diagrams are included and readable.", "UI/UX designs and screenshots represent the implemented application.",
            "Technology stack and implementation details are accurate.", "Test cases include expected and actual results.", "Known issues and incomplete features are clearly identified.", "All screenshots and figures have captions.", "References are listed and external material is credited.", "No passwords, API keys, private user data, or confidential information are included."]
    left = ["Project title, team members, cohort, and supervisor details are complete.", "Repository and live demo links are working and accessible to evaluators.", "Spelling, formatting, page numbering, and table of contents have been reviewed by the author."]
    for item in done:
        p("☑  " + item)
    for item in left:
        p("☐  " + item)
    h2("Supervisor / Evaluation Sign-off")
    table(None, "", [27, 25, 26, 22], ("Name", "Role", "Comments", "Signature / Date"), (" \n ", "Trainer / Evaluator", "", ""), (ME, "Project representative", "", ""))
