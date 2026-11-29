+++
id = "01M3DG5Y0QWT3XQ9HHJGV4H9H0"
title = "S34: Build during a fight"
type = "story"
category = "todo"
priority = "high"
points = 5
parent = "01M3DG5Y03DJ72WRTEGD6EBC3C"
reporter = "human"
created = "2026-09-26T00:00:00Z"
updated = "2026-11-29T23:07:25Z"
persona = "a Hullbreach player"
capability = "add blocks to my ship while the match is running"
outcome_text = "repairing and adapting mid-fight is part of the strategy"
aliases = ["T-0023"]
labels = ["jira:SCRUM-55", "owner:stevendangkhoi", "game", "milestone:0.2.0"]

[[acceptance]]
text = "Given a running match, when a player enters build mode, then they can place blocks with the same two-click flow."
bound = false

[[acceptance]]
text = "Given a block is placed mid-match, when the server accepts it, then the opponent sees it within one network round trip."
bound = false

[[acceptance]]
text = "Given a mid-match placement, when it is validated, then the same validity and structural rules apply as before the match."
bound = false
+++

https://aliens-against-humanity.atlassian.net/browse/SCRUM-55

**Card**
As a player, I want to add blocks to my ship while the match is running, so that repairing and adapting mid-fight is part of the strategy.

**Conversation**
- Is there a build cooldown or resource cost mid-match so building is a trade-off, not free?
- Is the ship frozen while building, or does it keep drifting?

Code already exists: Not started. roadmap.md: DemoMode treats Build and Fly as mutually exclusive states, not simultaneous.
