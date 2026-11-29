+++
id = "01M3DG5Y0J805WP05DZV8GWAWA"
title = "S29: Find an online opponent"
type = "story"
category = "todo"
priority = "high"
points = 13
parent = "01M3DG5Y02BXW6QBAG8X1JFSW2"
reporter = "human"
created = "2026-09-26T00:00:00Z"
updated = "2026-11-29T23:44:04Z"
persona = "a Hullbreach player"
capability = "queue for a ranked match and be paired with an opponent of similar rating"
outcome_text = "matches are fair and I do not have to arrange them myself"
aliases = ["T-0018"]
labels = ["jira:SCRUM-50", "owner:lognd", "game", "platform", "milestone:0.2.0"]

[[acceptance]]
text = "Given a signed-in player, when they enter the queue, then they see they are queued and can cancel."
bound = false

[[acceptance]]
text = "Given two queued players within the rating window, when the matchmaker pairs them, then both are placed into the same match on a game server without typing an address."
bound = false

[[acceptance]]
text = "Given a ranked match ends, when results are reported, then the platform records it as ranked."
bound = false
+++

https://aliens-against-humanity.atlassian.net/browse/SCRUM-50

**Card**
As a player, I want to queue for a ranked match and be paired with an opponent of similar rating, so that matches are fair and I do not have to arrange them myself.

**Conversation**
- Who runs matchmaking: the platform API, or a lobby service on the game server host?
- Widening rating window over time in queue? Maximum wait before matching anyone?
- How many game servers do we run, and where?

Code already exists: Not started, needs-platform. roadmap.md: depends on the platform repo's matchmaking API.
