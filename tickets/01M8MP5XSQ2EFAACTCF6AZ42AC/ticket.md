+++
id = "01M8MP5XSQ2EFAACTCF6AZ42AC"
title = "Show a friendly error when the queue host name cannot be resolved"
type = "task"
category = "todo"
priority = "medium"
points = 2
parent = "01M3DG5Y0J805WP05DZV8GWAWA"
reporter = "lognd"
created = "2026-11-29T22:18:01Z"
updated = "2026-11-29T23:49:46Z"
labels = ["game", "good-first", "no-story"]
scope = ["Assets/Scripts/Hullbreach.NetCode.Entities/**"]

[[acceptance]]
text = "Given an assigned server host that does not resolve, when the client dials after Matched, then the queue screen shows a readable error and returns to the queue."
bound = false

[[acceptance]]
text = "Given the failure, when it happens, then HullbreachQueueConnect logs the host and the reason."
bound = false
+++

Follow-up to the queue connect flow (HullbreachQueueConnect.ResolveHost).

## Start here

- Files to read first: the files in this ticket scope
- Test command: tools/plaincs/run_tests.sh (engine-free) or uv run pytest in tools/hbtools
- Who to ask: the team channel
