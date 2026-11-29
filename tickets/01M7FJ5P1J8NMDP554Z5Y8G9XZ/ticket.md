+++
id = "01M7FJ5P1J8NMDP554Z5Y8G9XZ"
title = "Server tests for mid-match placement refusals (Disconnected, WouldBuckle)"
type = "task"
category = "todo"
priority = "medium"
points = 1
parent = "01M3DG5Y0QWT3XQ9HHJGV4H9H0"
reporter = "lognd"
created = "2026-11-15T12:16:05Z"
updated = "2026-11-29T23:44:22Z"
labels = ["game", "good-first"]
scope = ["tools/plaincs/Hullbreach.Plain.Tests/**"]

[[acceptance]]
text = "Given a mid-match PlaceBlock of a disconnected cell, when the server handles it, then it is refused with Disconnected and the player is not distrusted."
bound = false

[[acceptance]]
text = "Given a mid-match PlaceBlock that would fail immediately under load, when the server handles it, then it is refused with WouldBuckle."
bound = false
+++

## Start here

- Files to read first: the files in this ticket scope
- Test command: tools/plaincs/run_tests.sh (engine-free) or uv run pytest in tools/hbtools
- Who to ask: the team channel
