"""One sentence for the crew: only what is there, only from the model on this computer."""
import json
import logging

import pytest
from fastapi.testclient import TestClient

from app.llm import FakeLlmProvider, LlmError
from app.main import create_app
from app.services.job_liner import clean

from conftest import HEADERS, make_store

JOB = {"title": "Hole near the shop of Abu Sami", "description": "Call me on 0790001122", "kind": "Roads & Potholes", "shows": "A wide hole in the asphalt of the right lane."}


class Local(FakeLlmProvider):
    """Gives one answer after another."""
    def __init__(self, *answers):
        super().__init__()
        self.left, self.asked = list(answers), []

    async def complete(self, task, system, prompt, max_tokens=600, **_):
        self.asked.append((task, system, prompt))
        answer = self.left.pop(0)
        if isinstance(answer, Exception):
            raise answer
        return answer if isinstance(answer, str) else json.dumps(answer)


def ask(settings, *answers, headers=HEADERS, **changes):
    local, cloud = Local(*answers), FakeLlmProvider()
    client = TestClient(create_app(settings, llm=cloud, local_llm=local, store=make_store()))
    return client.post("/job-line", json={**JOB, **changes}, headers=headers), local, cloud


def test_only_the_local_model_is_asked_and_the_report_is_data(settings):
    reply, local, cloud = ask(settings, {"line": "A wide hole in the right lane"})
    assert reply.json() == {"line": "A wide hole in the right lane."}
    assert [c[0] for c in local.asked] == ["job-line"] and not cloud.calls
    assert "Abu Sami" not in local.asked[0][1]
    assert json.loads(local.asked[0][2])["photos"] == JOB["shows"]


@pytest.mark.parametrize("line", [
    "A hole in front of the shop of Abu Sami.", "The van 24-83917 stands on a hole.", "A hole, call 0790001122.", "A hole two metres wide.", "A deep hole in the lane.",
    "A dangerous hole in the lane.", "The road is safe here.", "The lane needs new asphalt.", "A hole to repair in a day.", "A hole that costs little.", "A man stands beside a hole.",
    "Fill the hole with asphalt.", "A hole near \u0634\u0627\u0631\u0639 \u0627\u0644\u062c\u0627\u0645\u0639\u0629.", "A hole " + "in the lane " * 20 + ".", "Bring a shovel for the hole.",
])
def test_a_sentence_that_says_more_than_what_is_there_is_not_used(settings, line):
    assert clean(line)[0] is None
    reply, local, _ = ask(settings, {"line": line}, {"line": line})
    assert reply.json() == {"line": ""} and len(local.asked) == 2


def test_the_second_try_hears_what_was_wrong(settings):
    reply, local, _ = ask(settings, {"line": "A dangerous hole in the lane."}, {"line": "A wide hole in the lane."})
    assert reply.json() == {"line": "A wide hole in the lane."}
    assert '"dangerous"' in local.asked[1][1]


def test_only_the_first_sentence_stays_and_an_unsure_model_writes_nothing(settings):
    assert ask(settings, {"line": "A broken lamp post. Take care of the wires."})[0].json() == {"line": "A broken lamp post."}
    reply, local, _ = ask(settings, {"line": ""})
    assert reply.json() == {"line": ""} and len(local.asked) == 1


@pytest.mark.parametrize("line", ["A leaning lamp post with an open cover at its foot.", "Some branches on the pavement beside a wall.", "Water around a blocked street drain."])
def test_a_plain_sentence_stays_as_it_is(line):
    assert clean(line) == (line, "")


@pytest.mark.parametrize("answer", ["no json", {"line": 5}, {}, [True], LlmError("Abu Sami")])
def test_no_answer_is_said_so_and_the_log_has_no_words_of_the_report(settings, answer, caplog):
    with caplog.at_level(logging.DEBUG):
        assert ask(settings, answer)[0].status_code == 503
    assert "Sami" not in caplog.text


def test_the_form_and_the_key(settings):
    assert ask(settings, {"line": "A hole."}, shows="")[0].status_code == 422
    assert ask(settings, {"line": "A hole."}, headers={})[0].status_code == 401
