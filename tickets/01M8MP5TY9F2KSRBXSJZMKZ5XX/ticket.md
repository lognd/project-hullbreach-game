+++
id = "01M8MP5TY9F2KSRBXSJZMKZ5XX"
title = "Record C# coverage evidence for the engine-free assemblies"
type = "task"
category = "todo"
priority = "medium"
points = 2
parent = "01M3DG5Y14KAMJ8NTGHC8BW9YV"
reporter = "lognd"
created = "2026-11-29T22:17:58Z"
updated = "2026-11-29T22:17:58Z"
labels = ["game", "good-first"]
scope = ["tools/plaincs/**"]

[[acceptance]]
text = "Given the plaincs test run, when coverage is collected, then a csharp coverage report is produced where frob check can read it (clears COV004)."
bound = false

[[acceptance]]
text = "Given the report, when frob check runs, then COV001 findings for covered engine-free C# are resolved."
bound = false
+++

Follow-up for the missing csharp coverage report; start from tools/plaincs/run_tests.sh.

## Start here

- Files to read first: <TODO: list the files>
- Test command: <TODO: the command that runs the tests>
- Who to ask: <TODO: a handle or channel>
