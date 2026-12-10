import pytest

from app.llm import FakeLlmProvider, LlmError

DASHBOARD = {"toReview": 5, "waiting": 2, "inProgress": 7, "toCheck": 3, "closedLast30Days": 40,
             "overdueJobs": 4, "onTimePercent": 87.5, "averageFixHours": 30.2, "teamsFree": 1, "teamsBusy": 6}
FINANCE = {"year": 2026, "departments": [
    {"departmentId": 1, "name": "Roads", "year": 2026, "budget": 100000, "spent": 95000},
    {"departmentId": 2, "name": "Lighting", "year": 2026, "budget": 50000, "spent": 52000},
    {"departmentId": 3, "name": "Parks", "year": 2026, "budget": 20000, "spent": 1000}]}


def ask(client, topic, figures, city=1):
    return client.post("/summarize", json={"municipalityId": city, "topic": topic, "figures": figures})


def test_dashboard_shape_and_plain_text(client):
    reply = ask(client, "dashboard", DASHBOARD)
    assert reply.status_code == 200
    assert set(reply.json()) == {"text"}
    text = reply.json()["text"]
    assert "4 jobs are overdue" in text and "87.5%" in text


def test_finance_plain_text_names_the_problem_departments(client):
    text = ask(client, "finance", FINANCE).json()["text"]
    assert "Over budget: Lighting" in text
    assert "Close to the limit" in text and "Roads" in text
    assert "148,000 of 170,000" in text


def test_empty_finance(client):
    assert "No budget is set for 2026" in ask(client, "finance", {"year": 2026, "departments": []}).json()["text"]


def test_nothing_overdue_and_missing_percent(client):
    text = ask(client, "dashboard", {**DASHBOARD, "overdueJobs": 0, "onTimePercent": None}).json()["text"]
    assert "No job is overdue" in text and "on time" not in text


def test_model_text_is_used_and_tidied(make_client):
    client = make_client(FakeLlmProvider({"summary": "Four jobs are overdue.\n\n  Start there."}))
    assert ask(client, "dashboard", DASHBOARD).json()["text"] == "Four jobs are overdue. Start there."


def test_model_failure_falls_back_to_plain_text(make_client):
    client = make_client(FakeLlmProvider({"summary": LlmError("down")}))
    assert "4 jobs are overdue" in ask(client, "dashboard", DASHBOARD).json()["text"]


def test_figures_are_sent_to_the_model_as_camel_case_json(client, llm):
    ask(client, "dashboard", DASHBOARD)
    assert '"overdueJobs": 4' in llm.calls[0][2]


@pytest.mark.parametrize("payload", [
    {"municipalityId": 1, "topic": "weather", "figures": {}},                                 # unknown topic
    {"municipalityId": 1, "topic": "finance", "figures": DASHBOARD},                           # figures do not fit topic
    {"municipalityId": 1, "topic": "dashboard", "figures": {"toReview": "many"}},             # wrong type
    {"municipalityId": 1, "topic": "finance", "figures": {"year": 2026, "departments": [{"departmentId": 1, "name": "x", "year": 2026, "budget": -5, "spent": 0}]}},
    {"municipalityId": -1, "topic": "dashboard", "figures": DASHBOARD},
    {"topic": "dashboard", "figures": DASHBOARD},                                              # no city
    {"municipalityId": 1, "topic": "dashboard"},                                               # no figures
])
def test_bad_input_is_rejected(client, payload):
    assert client.post("/summarize", json=payload).status_code == 422
