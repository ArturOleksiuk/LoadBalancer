import json
import runpy
import subprocess
import sys
from pathlib import Path

import pytest

from scripts import risk_score


@pytest.mark.parametrize(
    ("path", "added", "expected_score", "expected_risk"),
    [
        (b"README.md", 211, 24, "Low"),
        (b"README.md", 221, 25, "Medium"),
        (b".github/workflows/sonar.yml", 111, 44, "Medium"),
        (b".github/workflows/sonar.yml", 121, 45, "High"),
    ],
)
def test_score_thresholds(monkeypatch, path, added, expected_score, expected_risk):
    diff = str(added).encode() + b"\t0\t" + path + b"\0"
    monkeypatch.setattr(risk_score, "git", lambda *_: diff)

    result = risk_score.score_diff("base", "head")

    assert (result["score"], result["risk"]) == (expected_score, expected_risk)


def test_empty_diff_has_zero_risk(monkeypatch):
    monkeypatch.setattr(risk_score, "git", lambda *_: b"")

    result = risk_score.score_diff("base", "head")

    assert (result["score"], result["risk"]) == (0, "Low")
    assert all(result[key] == 0 for key in ("files", "added", "deleted", "binary"))


def test_score_counts_text_and_binary_changes_and_caps_combined_risk(monkeypatch):
    changes = [
        b"250\t4\tLoadBalancer.Core/Server.cs\0",
        b"3\t1\tLoadBalancer.Tests/ServerTests.cs\0",
        b"0\t5\tLoadBalancer.Tests/ConnectionTests.cs\0",
        b"2\t3\tLoadBalancer.Tests/LoadBalancer.Tests.csproj\0",
        b"-\t-\tassets/logo.png\0",
    ]
    changes.extend(f"1\t0\tdocs/note-{index}.md\0".encode() for index in range(6))
    monkeypatch.setattr(risk_score, "git", lambda *_: b"".join(changes))

    result = risk_score.score_diff("base", "head")

    assert (result["score"], result["risk"]) == (100, "High")
    assert (result["files"], result["added"], result["deleted"], result["binary"]) == (11, 261, 13, 1)
    assert result["points"] == {"files": 20, "lines": 25, "production": 45, "tests": 10, "ci": 30}


def test_cli_uses_merge_base_and_exports_github_outputs(monkeypatch, capsys, tmp_path):
    github_output = tmp_path / "github-output"
    monkeypatch.setenv("GITHUB_OUTPUT", str(github_output))
    monkeypatch.setattr(sys, "argv", ["risk_score.py", "--base", "main", "--head", "branch", "--merge-base"])
    replies = iter([b"current\n", b"target\n", b"ancestor\n", b"1\t0\tREADME.md\0"])
    calls = []

    def run_git(args, *, input, stdout, check):
        calls.append(args)
        assert input is None and stdout == subprocess.PIPE and check
        return subprocess.CompletedProcess(args, 0, stdout=next(replies))

    monkeypatch.setattr(subprocess, "run", run_git)

    runpy.run_path(str(Path(risk_score.__file__)), run_name="__main__")

    result = json.loads(capsys.readouterr().out)
    assert (result["base"], result["head"], result["score"], result["risk"]) == ("ancestor", "current", 3, "Low")
    assert calls[:3] == [
        ["git", "rev-parse", "--verify", "--end-of-options", "branch^{commit}"],
        ["git", "rev-parse", "--verify", "--end-of-options", "main^{commit}"],
        ["git", "merge-base", "target", "current"],
    ]
    assert calls[3][-3:] == ["ancestor", "current", "--"]
    assert github_output.read_text(encoding="utf-8").splitlines() == [
        "score=3", "risk=Low", "files=1", "added=1", "deleted=0", "binary=0",
    ]


@pytest.mark.parametrize("sha_length", [40, 64])
def test_cli_uses_empty_tree_for_zero_base(monkeypatch, capsys, sha_length):
    monkeypatch.delenv("GITHUB_OUTPUT", raising=False)
    monkeypatch.setattr(sys, "argv", ["risk_score.py", "--base", "0" * sha_length])

    def run_git(*args, stdin=None):
        if args[0] == "rev-parse":
            assert args[-1] == "HEAD^{commit}"
            return b"current\n"
        if args[0] == "hash-object":
            assert args == ("hash-object", "-t", "tree", "--stdin") and stdin == b""
            return b"empty-tree\n"
        assert args[-3:] == ("empty-tree", "current", "--")
        return b"1\t0\tREADME.md\0"

    monkeypatch.setattr(risk_score, "git", run_git)

    risk_score.main()

    result = json.loads(capsys.readouterr().out)
    assert (result["base"], result["head"], result["files"]) == ("empty-tree", "current", 1)


@pytest.mark.parametrize(
    ("args", "message"),
    [
        ([], "--base"),
        (["--base", "missing"], "Could not score the Git diff"),
        (["--base", "main", "--head", "missing"], "Could not score the Git diff"),
    ],
)
def test_cli_rejects_invalid_input(monkeypatch, capsys, args, message):
    monkeypatch.setattr(sys, "argv", ["risk_score.py", *args])

    def resolve_commit(ref):
        if ref == "missing":
            raise subprocess.CalledProcessError(128, ["git", "rev-parse"])
        return ref

    monkeypatch.setattr(risk_score, "commit", resolve_commit)

    with pytest.raises(SystemExit) as error:
        risk_score.main()

    assert error.value.code == 2
    captured = capsys.readouterr()
    assert message in captured.err
    assert captured.out == ""
