+++
id = "01M7FJ5PTK12GSP0EV4QATSNX0"
title = "Title menu buttons: right border clipped"
type = "bug"
category = "todo"
priority = "low"
points = 1
parent = "01M3DG5Y0FMGFR0WY5PJG1C3WZ"
reporter = "lognd"
created = "2026-11-15T12:16:05Z"
updated = "2026-11-29T23:31:22Z"
labels = ["game", "good-first"]
scope = ["Assets/Scripts/Hullbreach.NetCode.Entities/**"]

[[acceptance]]
text = "Given the title menu at 1280x720 or 1920x1080, when it is shown, then no button border is clipped."
bound = false
+++

## Start here

- Files to read first: the files in this ticket scope
- Test command: tools/plaincs/run_tests.sh (engine-free) or uv run pytest in tools/hbtools
- Who to ask: the team channel
