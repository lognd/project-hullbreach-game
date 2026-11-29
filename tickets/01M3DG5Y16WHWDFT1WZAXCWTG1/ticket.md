+++
id = "01M3DG5Y16WHWDFT1WZAXCWTG1"
title = "S49: Favor the defender and forgive honest lag"
type = "story"
category = "todo"
priority = "high"
points = 8
parent = "01M3DG5Y07Q4APXVF7R5P60T9Y"
reporter = "human"
created = "2026-09-26T00:00:00Z"
updated = "2026-11-29T23:44:20Z"
persona = "a Hullbreach player"
capability = "hit resolution to favour the player being shot at when clients disagree, and the server to tolerate small inconsistencies"
outcome_text = "lag never makes me lose a fight I won on my screen and I am not kicked for a bad wifi moment"
aliases = ["T-0038"]
labels = ["jira:SCRUM-70", "owner:mcnairrobotics", "game", "netcode", "milestone:0.3.0"]

[[acceptance]]
text = "Given a client and the server disagree about a hit, when the hit is resolved, then it favours the defender within a documented tolerance."
bound = false

[[acceptance]]
text = "Given repeated implausible claims, when the server evaluates the client, then its trust drops and its tolerance tightens instead of disconnecting it."
bound = false

[[acceptance]]
text = "Given a trust event occurs, when it is recorded, then it is logged and visible to administrators on the platform."
bound = false
+++

https://aliens-against-humanity.atlassian.net/browse/SCRUM-70

**Card**
As a player, I want hit resolution to favor the player being shot at when clients disagree, and the server to tolerate small inconsistencies before treating me as a cheater, so that lag never makes me lose a fight I won on my screen, and I am not kicked for a bad wifi moment.

**Conversation**
- Per-client trust level: what raises and lowers it, and what tolerances tighten as it drops?
- What does the server do at minimum trust: reject claims, or end the match?
- Are trust events reported to the platform for admins to see?

Code already exists: Not started, needs-platform. roadmap.md Sprint 3 table.
