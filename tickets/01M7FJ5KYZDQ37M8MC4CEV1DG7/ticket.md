+++
id = "01M7FJ5KYZDQ37M8MC4CEV1DG7"
title = "Auto-rejoin after a dropped connection (offline and online)"
type = "task"
category = "todo"
priority = "medium"
points = 5
parent = "01M3DG5Y14KAMJ8NTGHC8BW9YV"
reporter = "lognd"
created = "2026-11-15T12:16:02Z"
updated = "2026-11-29T23:47:08Z"
labels = ["game", "no-story"]
scope = ["Assets/Scripts/Hullbreach.NetCode.Entities/**"]

[[acceptance]]
text = "After a connection loss the client retries and rejoins the same match within a timeout without returning to the lobby"
bound = false

[[acceptance]]
text = "A rejoin test covers the server keeping the ship for a grace period"
bound = true
+++
