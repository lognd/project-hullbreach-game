+++
id = "01M8MPN9BVMJYWY6PVETED0QCN"
title = "Pay down logging findings (LOG001)"
type = "task"
category = "todo"
priority = "medium"
points = 5
reporter = "lognd"
created = "2026-11-29T22:26:24Z"
updated = "2026-11-29T23:07:29Z"
labels = ["tech-debt", "no-story"]
scope = ["Assets/Scripts/**"]

[[acceptance]]
text = "frob check reports zero LOG001 findings and the baseline entry is removed"
bound = false
+++

Game code has no project logger convention yet; decide one (Debug.Log wrapper) then apply.
