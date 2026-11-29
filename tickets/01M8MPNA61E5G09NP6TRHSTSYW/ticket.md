+++
id = "01M8MPNA61E5G09NP6TRHSTSYW"
title = "Pay down Unity lifecycle and coupling findings (UNITY201/202, COH001, PAIR001, LARGE001)"
type = "task"
category = "todo"
priority = "medium"
points = 5
reporter = "lognd"
created = "2026-11-29T22:26:25Z"
updated = "2026-11-29T23:07:29Z"
labels = ["tech-debt", "no-story"]
scope = ["Assets/Scripts/**"]

[[acceptance]]
text = "frob check reports zero UNITY201, UNITY202, COH001, PAIR001 and LARGE001 findings and the baseline entries are removed"
bound = false
+++

Baselined for CI; split ShipBody.cs, add OnDisable unsubscribe, cache lookups.
