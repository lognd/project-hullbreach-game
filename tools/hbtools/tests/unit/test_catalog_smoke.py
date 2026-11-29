"""Smoke and property tests: every doctor check returns a verdict, never raises."""

from __future__ import annotations

from pathlib import Path

import pytest

from hbtools import catalog
from hbtools.builds import Build, BuildStamp
from hbtools.checks import Outcome, Status
from hbtools.config import ToolConfig
from hbtools.net import HttpReply
from hbtools.platform_api import Login
from hbtools.proc import Completed, RealRunner

from .conftest import World, make_host


@pytest.mark.parametrize(
    "name",
    [
        "check_clone",
        "check_uptodate",
        "check_path",
        "check_lfs",
        "check_hub",
        "check_editor",
        "check_modules",
        "check_cpp",
        "check_running",
        "check_license",
        "check_compile",
        "check_services_reachable",
        "check_build_server",
        "check_platform_url",
        "check_logs",
    ],
)
def test_check_returns_a_verdict(world: World, name: str) -> None:
    # frob:tests tools/hbtools/src/hbtools/catalog.py::check_clone
    # frob:tests tools/hbtools/src/hbtools/catalog.py::check_uptodate
    # frob:tests tools/hbtools/src/hbtools/catalog.py::check_path
    # frob:tests tools/hbtools/src/hbtools/catalog.py::check_lfs
    # frob:tests tools/hbtools/src/hbtools/catalog.py::check_hub
    # frob:tests tools/hbtools/src/hbtools/catalog.py::check_editor
    # frob:tests tools/hbtools/src/hbtools/catalog.py::check_modules
    # frob:tests tools/hbtools/src/hbtools/catalog.py::check_cpp
    # frob:tests tools/hbtools/src/hbtools/catalog.py::check_running
    # frob:tests tools/hbtools/src/hbtools/catalog.py::check_license
    # frob:tests tools/hbtools/src/hbtools/catalog.py::check_compile
    # frob:tests tools/hbtools/src/hbtools/catalog.py::check_services_reachable
    # frob:tests tools/hbtools/src/hbtools/catalog.py::check_build_server
    # frob:tests tools/hbtools/src/hbtools/catalog.py::check_platform_url
    # frob:tests tools/hbtools/src/hbtools/catalog.py::check_logs
    ctx = world.ctx()
    # Later checks read state the earlier ones record, so run the chain first.
    for earlier in ("check_project", "check_hub", "check_editor"):
        if earlier != name:
            getattr(catalog, earlier)(ctx)
    ctx.state.setdefault("editor", world.root / "Editor" / "Unity")
    outcome = getattr(catalog, name)(ctx)
    assert isinstance(outcome, Outcome)
    assert isinstance(outcome.status, Status)


def test_build_executable_plain_and_app(tmp_path: Path) -> None:
    # frob:tests tools/hbtools/src/hbtools/builds.py::Build.executable
    stamp = BuildStamp(target="windows", kind="client", executable="Game.exe")
    assert Build(folder=tmp_path, stamp=stamp).executable == tmp_path / "Game.exe"
    inner = tmp_path / "Game.app" / "Contents" / "MacOS"
    inner.mkdir(parents=True)
    (inner / "Game").write_text("")
    app = BuildStamp(target="macos", kind="client", executable="Game.app")
    assert Build(folder=tmp_path, stamp=app).executable == inner / "Game"


def test_tool_config_api_strips_trailing_slash(tmp_path: Path) -> None:
    # frob:tests tools/hbtools/src/hbtools/config.py::ToolConfig.api
    cfg = ToolConfig(repo_root=tmp_path, platform_url="http://h:1/", builds_dir=tmp_path)
    assert cfg.api == "http://h:1/api/v1"


def test_host_helpers(tmp_path: Path) -> None:
    # frob:tests tools/hbtools/src/hbtools/host.py::Host.is_wsl
    # frob:tests tools/hbtools/src/hbtools/host.py::Host.playback_engines
    # frob:tests tools/hbtools/src/hbtools/host.py::Host.modules
    # frob:tests tools/hbtools/src/hbtools/host.py::Host.player_log_for
    host = make_host(tmp_path, "Linux", "5.15.0-microsoft-standard-WSL2")
    assert host.is_wsl
    editor = tmp_path / "Editor" / "Unity"
    assert host.playback_engines(editor).name == "PlaybackEngines"
    assert host.modules()
    assert host.player_log_for("a.log") == host.player_log.parent / "a.log"


def test_http_reply_detail() -> None:
    # frob:tests tools/hbtools/src/hbtools/net.py::HttpReply.detail
    assert HttpReply(status=400, body={"detail": "bad"}).detail == "bad"
    assert HttpReply(status=500, text="  boom  ").detail == "boom"


def test_login_repr_hides_token() -> None:
    # frob:tests tools/hbtools/src/hbtools/platform_api.py::Login.__repr__
    assert "secret" not in repr(Login(token="secret", username="ann"))


def test_completed_text_joins_streams() -> None:
    # frob:tests tools/hbtools/src/hbtools/proc.py::Completed.text
    assert Completed(argv=[], code=0, stdout="a", stderr="b").text == "ab"


def test_runner_which(world: World) -> None:
    # frob:tests tools/hbtools/src/hbtools/proc.py::RealRunner.which
    # frob:tests tools/hbtools/src/hbtools/proc.py::Runner.which
    assert RealRunner().which("definitely-not-a-program-xyz") is None
    assert world.runner.which("definitely-not-a-program-xyz") is None


def test_play_logs_dir(world: World) -> None:
    # frob:tests tools/hbtools/src/hbtools/play.py::PlayCtx.play_logs
    assert world.play().play_logs == world.root / "Logs" / "play"
