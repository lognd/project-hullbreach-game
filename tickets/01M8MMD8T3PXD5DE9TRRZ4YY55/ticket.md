+++
id = "01M8MMD8T3PXD5DE9TRRZ4YY55"
title = "Pay down C# doc-comment debt (DOC001) on public Unity APIs"
type = "task"
category = "todo"
priority = "medium"
points = 5
reporter = "lognd"
created = "2026-11-29T21:47:04Z"
updated = "2026-11-29T21:47:04Z"
scope = ["Assets/Scripts/**"]

[[acceptance]]
text = "Given the DOC001 baseline, when a public non-trivial API is documented, then its baseline key is pruned"
bound = false
+++

The repo documents C# with plain // comments plus frob:doc anchors (docs/frob.md D9). DOC001 wants /// XML blocks. Adopted as baselined debt; pay down incrementally, public cross-assembly APIs first, then run frob baseline prune.
