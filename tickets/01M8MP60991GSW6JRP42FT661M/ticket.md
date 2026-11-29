+++
id = "01M8MP60991GSW6JRP42FT661M"
title = "Unit-test the hbtools doctor checks"
type = "task"
category = "done"
outcome = "done"
priority = "medium"
points = 3
parent = "01M3DG5Y14KAMJ8NTGHC8BW9YV"
reporter = "lognd"
created = "2026-11-29T22:18:03Z"
updated = "2026-11-29T23:07:46Z"
labels = ["game", "good-first"]
scope = ["tools/hbtools/**"]

[[acceptance]]
text = "Given a fake Host and Runner, when each check_* function in catalog.py runs, then a test asserts its pass and fail verdicts."
bound = false

[[acceptance]]
text = "Given the tests, when frob check runs, then COV001 no longer lists the catalog check functions."
bound = false
+++

Follow-up for the hbtools doctor checks that no test reaches.

## Start here

- Files to read first: <TODO: list the files>
- Test command: <TODO: the command that runs the tests>
- Who to ask: <TODO: a handle or channel>
