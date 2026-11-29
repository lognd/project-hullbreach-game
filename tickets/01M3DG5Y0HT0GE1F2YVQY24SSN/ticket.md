+++
id = "01M3DG5Y0HT0GE1F2YVQY24SSN"
title = "S28: Host or join a LAN match"
type = "story"
category = "todo"
priority = "critical"
points = 8
parent = "01M3DG5Y02BXW6QBAG8X1JFSW2"
reporter = "human"
created = "2026-09-26T00:00:00Z"
updated = "2026-11-29T23:44:21Z"
persona = "a Hullbreach player"
capability = "host a match on my network and have a friend join by address"
outcome_text = "we can play at a LAN party without any internet"
aliases = ["T-0017"]
labels = ["jira:SCRUM-49", "owner:mcnairrobotics", "game", "milestone:0.1.0"]

[[acceptance]]
text = "Given two players on the same network, when one hosts and the other enters the host's address, then the second player joins the match."
bound = false

[[acceptance]]
text = "Given both players are connected, when both press ready, then each sees the other's ship and the match starts."
bound = false

[[acceptance]]
text = "Given no platform connection, when a LAN match is played, then it works offline and is recorded as unranked."
bound = false
+++

https://aliens-against-humanity.atlassian.net/browse/SCRUM-49

**Card**
As a player, I want to host a match on my network and have a friend join by address, so that we can play at a LAN party without any internet.

**Conversation**
- Host is also a player (listen server) or a separate headless process on the same machine?
- LAN discovery / broadcast, or type an IP?

Code already exists: Partially done. roadmap.md: Hullbreach.Net.NetMessages/Quantization exist as wire formats and quantization helpers; no transport is wired to anything.
