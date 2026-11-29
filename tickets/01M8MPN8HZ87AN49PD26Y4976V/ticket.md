+++
id = "01M8MPN8HZ87AN49PD26Y4976V"
title = "Pay down dead-code findings (DEAD001)"
type = "task"
category = "todo"
priority = "medium"
points = 5
reporter = "lognd"
created = "2026-11-29T22:26:23Z"
updated = "2026-11-29T23:07:27Z"
labels = ["tech-debt", "no-story"]
scope = ["Assets/Scripts/**"]

[[acceptance]]
text = "frob check reports zero DEAD001 findings and the baseline entry is removed"
bound = false
+++

Many are Unity message methods and serialized members that the static graph cannot see; verify each before deleting.
