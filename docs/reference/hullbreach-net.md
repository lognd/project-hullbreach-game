# Hullbreach.Net reference

Status: current

Per-type reference for `Assets/Scripts/Hullbreach.Net`, linked from the code by
`// frob:doc docs/reference/hullbreach-net.md#<anchor>`. One heading per
public type; each heading carries the `describes:` lines for that
type and its public members. Architecture-level context lives in
[architecture.md](../architecture.md).

### ByteWriter

<!-- describes: Assets/Scripts/Hullbreach.Net/Wire.cs::ByteWriter -->
<!-- describes: Assets/Scripts/Hullbreach.Net/Wire.cs::ByteWriter.ByteWriter -->
<!-- describes: Assets/Scripts/Hullbreach.Net/Wire.cs::ByteWriter.Position -->
<!-- describes: Assets/Scripts/Hullbreach.Net/Wire.cs::ByteWriter.WriteU8 -->
<!-- describes: Assets/Scripts/Hullbreach.Net/Wire.cs::ByteWriter.WriteI8 -->
<!-- describes: Assets/Scripts/Hullbreach.Net/Wire.cs::ByteWriter.WriteU16 -->
<!-- describes: Assets/Scripts/Hullbreach.Net/Wire.cs::ByteWriter.WriteI16 -->
<!-- describes: Assets/Scripts/Hullbreach.Net/Wire.cs::ByteWriter.WriteU32 -->
<!-- describes: Assets/Scripts/Hullbreach.Net/Wire.cs::ByteWriter.WriteI32 -->
<!-- describes: Assets/Scripts/Hullbreach.Net/Wire.cs::ByteWriter.WriteF32 -->

Little-endian cursor over a caller-owned byte buffer. No allocation per
message: every `Write` call takes a `ByteWriter` wrapping a buffer the
caller already owns (a pooled send buffer, a stackalloc span, etc).
Throws `IndexOutOfRangeException` on overflow rather than growing, since
growing would mean allocating, which is exactly what this type exists to
avoid.

### ByteReader

<!-- describes: Assets/Scripts/Hullbreach.Net/Wire.cs::ByteReader -->
<!-- describes: Assets/Scripts/Hullbreach.Net/Wire.cs::ByteReader.ByteReader -->
<!-- describes: Assets/Scripts/Hullbreach.Net/Wire.cs::ByteReader.Position -->
<!-- describes: Assets/Scripts/Hullbreach.Net/Wire.cs::ByteReader.Remaining -->
<!-- describes: Assets/Scripts/Hullbreach.Net/Wire.cs::ByteReader.Failed -->
<!-- describes: Assets/Scripts/Hullbreach.Net/Wire.cs::ByteReader.Fail -->
<!-- describes: Assets/Scripts/Hullbreach.Net/Wire.cs::ByteReader.ReadU8 -->
<!-- describes: Assets/Scripts/Hullbreach.Net/Wire.cs::ByteReader.ReadI8 -->
<!-- describes: Assets/Scripts/Hullbreach.Net/Wire.cs::ByteReader.ReadU16 -->
<!-- describes: Assets/Scripts/Hullbreach.Net/Wire.cs::ByteReader.ReadI16 -->
<!-- describes: Assets/Scripts/Hullbreach.Net/Wire.cs::ByteReader.ReadU32 -->
<!-- describes: Assets/Scripts/Hullbreach.Net/Wire.cs::ByteReader.ReadI32 -->
<!-- describes: Assets/Scripts/Hullbreach.Net/Wire.cs::ByteReader.ReadF32 -->

The inverse of `ByteWriter`, bounded by the received length (INV-001):
construct it with the transport's `length` so stale buffer bytes are never
readable. Reading past the end never throws or reads stale data; it sets
`Failed` and returns zero from then on, so a decoder reads the whole
message and checks `Failed` once. `Fail()` lets a decoder mark a message
malformed for other reasons (an implausible count); `Remaining` is the
byte budget a count must fit in before anything is allocated.

### Quantization

<!-- describes: Assets/Scripts/Hullbreach.Net/Quantization.cs::Quantization -->
<!-- describes: Assets/Scripts/Hullbreach.Net/Quantization.cs::Quantization.PositionScale -->
<!-- describes: Assets/Scripts/Hullbreach.Net/Quantization.cs::Quantization.PositionLimit -->
<!-- describes: Assets/Scripts/Hullbreach.Net/Quantization.cs::Quantization.PackPosition -->
<!-- describes: Assets/Scripts/Hullbreach.Net/Quantization.cs::Quantization.UnpackPosition -->
<!-- describes: Assets/Scripts/Hullbreach.Net/Quantization.cs::Quantization.PackAngle -->
<!-- describes: Assets/Scripts/Hullbreach.Net/Quantization.cs::Quantization.UnpackAngle -->

Fixed-point packing for the per-tick state. See docs/netcode.md's message
table for the quantization scales used on the wire.

`PackPosition` rounds to nearest and saturates rather than truncating: this
makes the round trip idempotent (`Unpack(Pack(x))` lands exactly on a
lattice point, and packing that again returns the same `short`), so
repeated quantization never crawls. `PositionLimit` matters because the
arena (S41) must fit inside `+-PositionLimit` or the packing saturates and
a ship near the edge stops moving on the wire.

`PackAngle` encodes a full turn in 16 bits; the cast to `ushort` wraps,
which is exactly modular arithmetic on the circle, so any radian value
(negative, many turns) packs without normalization.

### ITransport

<!-- describes: Assets/Scripts/Hullbreach.Net/ITransport.cs::ITransport -->
<!-- describes: Assets/Scripts/Hullbreach.Net/ITransport.cs::ITransport.SendReliable -->
<!-- describes: Assets/Scripts/Hullbreach.Net/ITransport.cs::ITransport.SendUnreliable -->
<!-- describes: Assets/Scripts/Hullbreach.Net/ITransport.cs::ITransport.TryReceive -->
<!-- describes: Assets/Scripts/Hullbreach.Net/ITransport.cs::ITransport.PeerConnected -->
<!-- describes: Assets/Scripts/Hullbreach.Net/ITransport.cs::ITransport.PeerDisconnected -->

The one interface a real transport (Unity Transport, Netcode for
GameObjects, a raw socket) must implement to plug into
`ServerSimulation`/`ClientReplica`. Everything above this line (message
structs, `ServerSimulation`, `ClientReplica`) never touches sockets,
threads or a specific networking package: it only calls this.

Contract the implementer must satisfy:

- `SendReliable`: delivered EXACTLY ONCE (no drops, no duplicates) to the
  named peer. Relative ORDER between two `SendReliable` calls is NOT
  required at this layer: a real transport may fan messages across
  internal channels/priorities that reorder relative to each other.
  Ordering for the messages that need it is instead carried by the u32
  sequence number embedded in the message itself; see
  docs/netcode.md#ordering-what-the-transport-must-and-must-not-guarantee.
- `SendUnreliable`: best-effort. May be dropped, duplicated, or arrive out
  of order; callers (`ShipState`) are designed to tolerate all three.
- `TryReceive`: never blocks. Returns false when nothing is queued.
  Reliable and unreliable payloads share the same receive queue; the
  `MessageKind` byte at offset 0 is how the caller tells them apart, not
  the channel they arrived on.
- `PeerConnected`/`PeerDisconnected`: fired exactly once per connect and
  per disconnect, never for the same peer twice in a row without the
  other event between.

### IServerOutbox

<!-- describes: Assets/Scripts/Hullbreach.Net/IServerOutbox.cs::IServerOutbox -->
<!-- describes: Assets/Scripts/Hullbreach.Net/IServerOutbox.cs::IServerOutbox.Send -->

Everything `ServerSimulation` emits in one `Tick`, before it touches an
`ITransport`. Keeping this as a plain list of (peer, reliable, bytes)
tuples is what lets the transport stay a separate concern: a test can
inspect the outbox directly with no transport at all, and the
transport-pumping code (a `MonoBehaviour`, a headless loop) is the only
thing that ever needs to know both `ServerSimulation` and `ITransport`
exist.

### OutboxEntry

<!-- describes: Assets/Scripts/Hullbreach.Net/IServerOutbox.cs::OutboxEntry -->
<!-- describes: Assets/Scripts/Hullbreach.Net/IServerOutbox.cs::OutboxEntry.Peer -->
<!-- describes: Assets/Scripts/Hullbreach.Net/IServerOutbox.cs::OutboxEntry.Reliable -->
<!-- describes: Assets/Scripts/Hullbreach.Net/IServerOutbox.cs::OutboxEntry.Bytes -->
<!-- describes: Assets/Scripts/Hullbreach.Net/IServerOutbox.cs::OutboxEntry.OutboxEntry -->

One queued send: which peer, which channel, and the exact bytes to
deliver.

### ServerOutbox

<!-- describes: Assets/Scripts/Hullbreach.Net/IServerOutbox.cs::ServerOutbox -->
<!-- describes: Assets/Scripts/Hullbreach.Net/IServerOutbox.cs::ServerOutbox.Entries -->
<!-- describes: Assets/Scripts/Hullbreach.Net/IServerOutbox.cs::ServerOutbox.Send -->
<!-- describes: Assets/Scripts/Hullbreach.Net/IServerOutbox.cs::ServerOutbox.Clear -->

The default `IServerOutbox`: a plain growable list a caller drains once per
tick and clears. `ServerSimulation.Tick` fills this; whatever pumps the
real `ITransport` (a `MonoBehaviour`'s `FixedUpdate`, a headless server's
loop) reads `Entries` and forwards each one to
`transport.SendReliable`/`SendUnreliable`, then calls `Clear`.

### LoopbackTransport

<!-- describes: Assets/Scripts/Hullbreach.Net/LoopbackTransport.cs::LoopbackTransport -->
<!-- describes: Assets/Scripts/Hullbreach.Net/LoopbackTransport.cs::LoopbackTransport.DelayTicks -->
<!-- describes: Assets/Scripts/Hullbreach.Net/LoopbackTransport.cs::LoopbackTransport.JitterTicks -->
<!-- describes: Assets/Scripts/Hullbreach.Net/LoopbackTransport.cs::LoopbackTransport.UnreliableDropRate -->
<!-- describes: Assets/Scripts/Hullbreach.Net/LoopbackTransport.cs::LoopbackTransport.LoopbackTransport -->
<!-- describes: Assets/Scripts/Hullbreach.Net/LoopbackTransport.cs::LoopbackTransport.Throttled -->
<!-- describes: Assets/Scripts/Hullbreach.Net/LoopbackTransport.cs::LoopbackTransport.CreateEndpoint -->
<!-- describes: Assets/Scripts/Hullbreach.Net/LoopbackTransport.cs::LoopbackTransport.Connect -->
<!-- describes: Assets/Scripts/Hullbreach.Net/LoopbackTransport.cs::LoopbackTransport.Disconnect -->
<!-- describes: Assets/Scripts/Hullbreach.Net/LoopbackTransport.cs::LoopbackTransport.Tick -->

In-memory transport hub for tests and local (same-process) play: no
sockets, no threads. `CreateEndpoint` hands back one `ITransport` per
logical participant (the server, each client); every endpoint can address
every other by the peer id `CreateEndpoint` returned for it.

Simulates a lossy, jittery network on purpose (see `UnreliableDropRate`/
`DelayTicks`/`JitterTicks`): unreliable sends may be dropped or delivered
out of send order. Reliable sends are never dropped or duplicated and are
delivered in send order per (sender, receiver) link: jitter can delay a
reliable message but never lets a later one overtake it, and messages
released on the same `Tick` come out oldest first. `ClientReplica` still
buffers reliable events by sequence number, because a real transport is
not required to keep that order (see the `SendReliable` contract above).

Advance time by calling `Tick` once per simulation tick; nothing is
delivered until enough ticks have passed.

`Throttled(tickRate, roundTripMs, lossRate, seed)` builds a hub for a
throttled internet link (S48-3). One-way delay is half the round trip in
ticks: the whole part goes to `DelayTicks` and a fractional remainder adds
one tick of `JitterTicks`, so 100 ms at 50 Hz is 2 ticks plus 0..1 (mean
2.5 ticks, 5 ticks round trip). `lossRate` is the unreliable drop rate;
reliable sends still arrive, because the real transport retransmits them.
`ThrottledLinkTests` runs the full server and client pipeline at 100 ms and
2 percent loss; S48-1 and S48-2 use the same profile to prove prediction
and interpolation.

### NetMessages

<!-- describes: Assets/Scripts/Hullbreach.Net/NetMessages.cs::NetMessages -->

Wire formats. The governing rule (send CAUSES, never EFFECTS) and the full
message table live in [docs/netcode.md](../netcode.md); this file only
holds the struct layouts themselves.

### MessageKind

<!-- describes: Assets/Scripts/Hullbreach.Net/NetMessages.cs::MessageKind -->

One byte identifying which message struct follows in a buffer. Kept as its
own byte (not folded into a discriminated union) so a receiver can
dispatch with a single switch before deserializing anything.

### InputMessage

<!-- describes: Assets/Scripts/Hullbreach.Net/NetMessages.cs::InputMessage -->
<!-- describes: Assets/Scripts/Hullbreach.Net/NetMessages.cs::InputMessage.NetId -->
<!-- describes: Assets/Scripts/Hullbreach.Net/NetMessages.cs::InputMessage.Tick -->
<!-- describes: Assets/Scripts/Hullbreach.Net/NetMessages.cs::InputMessage.ThrustAxis -->
<!-- describes: Assets/Scripts/Hullbreach.Net/NetMessages.cs::InputMessage.Steer -->
<!-- describes: Assets/Scripts/Hullbreach.Net/NetMessages.cs::InputMessage.Flags -->
<!-- describes: Assets/Scripts/Hullbreach.Net/NetMessages.cs::InputMessage.FireBit -->
<!-- describes: Assets/Scripts/Hullbreach.Net/NetMessages.cs::InputMessage.InputMessage -->
<!-- describes: Assets/Scripts/Hullbreach.Net/NetMessages.cs::InputMessage.FromFloats -->
<!-- describes: Assets/Scripts/Hullbreach.Net/NetMessages.cs::InputMessage.ThrustAxisFloat -->
<!-- describes: Assets/Scripts/Hullbreach.Net/NetMessages.cs::InputMessage.SteerFloat -->
<!-- describes: Assets/Scripts/Hullbreach.Net/NetMessages.cs::InputMessage.FirePressed -->
<!-- describes: Assets/Scripts/Hullbreach.Net/NetMessages.cs::InputMessage.AssistOffBit -->
<!-- describes: Assets/Scripts/Hullbreach.Net/NetMessages.cs::InputMessage.AssistOff -->
<!-- describes: Assets/Scripts/Hullbreach.Net/NetMessages.cs::InputMessage.Write -->
<!-- describes: Assets/Scripts/Hullbreach.Net/NetMessages.cs::InputMessage.Read -->

Client -> server, unreliable, one per tick: this tick's player intent.
Latest-wins on the server (`ServerSimulation` keeps only the newest input
per peer), so dropping one is harmless. See docs/netcode.md#message-table
for the byte layout.

### SnapshotBlock

<!-- describes: Assets/Scripts/Hullbreach.Net/NetMessages.cs::SnapshotBlock -->
<!-- describes: Assets/Scripts/Hullbreach.Net/NetMessages.cs::SnapshotBlock.X -->
<!-- describes: Assets/Scripts/Hullbreach.Net/NetMessages.cs::SnapshotBlock.Y -->
<!-- describes: Assets/Scripts/Hullbreach.Net/NetMessages.cs::SnapshotBlock.TypeId -->
<!-- describes: Assets/Scripts/Hullbreach.Net/NetMessages.cs::SnapshotBlock.Mods -->
<!-- describes: Assets/Scripts/Hullbreach.Net/NetMessages.cs::SnapshotBlock.Damage -->
<!-- describes: Assets/Scripts/Hullbreach.Net/NetMessages.cs::SnapshotBlock.SnapshotBlock -->

One block as carried by `ShipSnapshot`: position (grid-local, fits an
sbyte per `BlockKey`'s -128..127 range), type, modifiers and accumulated
damage.

### ShipSnapshot

<!-- describes: Assets/Scripts/Hullbreach.Net/NetMessages.cs::ShipSnapshot -->
<!-- describes: Assets/Scripts/Hullbreach.Net/NetMessages.cs::ShipSnapshot.Sequence -->
<!-- describes: Assets/Scripts/Hullbreach.Net/NetMessages.cs::ShipSnapshot.NetId -->
<!-- describes: Assets/Scripts/Hullbreach.Net/NetMessages.cs::ShipSnapshot.Blocks -->
<!-- describes: Assets/Scripts/Hullbreach.Net/NetMessages.cs::ShipSnapshot.Px -->
<!-- describes: Assets/Scripts/Hullbreach.Net/NetMessages.cs::ShipSnapshot.Py -->
<!-- describes: Assets/Scripts/Hullbreach.Net/NetMessages.cs::ShipSnapshot.Rot -->
<!-- describes: Assets/Scripts/Hullbreach.Net/NetMessages.cs::ShipSnapshot.Vx -->
<!-- describes: Assets/Scripts/Hullbreach.Net/NetMessages.cs::ShipSnapshot.Vy -->
<!-- describes: Assets/Scripts/Hullbreach.Net/NetMessages.cs::ShipSnapshot.Av -->
<!-- describes: Assets/Scripts/Hullbreach.Net/NetMessages.cs::ShipSnapshot.ShipSnapshot -->
<!-- describes: Assets/Scripts/Hullbreach.Net/NetMessages.cs::ShipSnapshot.MaxBlocks -->
<!-- describes: Assets/Scripts/Hullbreach.Net/NetMessages.cs::ShipSnapshot.ByteSize -->
<!-- describes: Assets/Scripts/Hullbreach.Net/NetMessages.cs::ShipSnapshot.Write -->
<!-- describes: Assets/Scripts/Hullbreach.Net/NetMessages.cs::ShipSnapshot.Read -->

Server -> client, RELIABLE, sent once on join or respawn: the full block
layout plus the ship's current pose/velocity. 5 bytes per block raw; block
grids deflate ~10:1 under a reliable transport's own compression, so a
10k-block ship is a few KB. Fine as a one-off; never sent per tick. See
docs/netcode.md#message-table for the byte layout.

`MaxBlocks` (4096) caps a snapshot: `Read` fails the reader (and returns
no blocks) when the wire count exceeds it or does not fit in the bytes
actually received, so a remote count never sizes an allocation, and
`Write` throws rather than letting the u16 count wrap.

### ShipRemoved

<!-- describes: Assets/Scripts/Hullbreach.Net/NetMessages.cs::ShipRemoved -->
<!-- describes: Assets/Scripts/Hullbreach.Net/NetMessages.cs::ShipRemoved.Sequence -->
<!-- describes: Assets/Scripts/Hullbreach.Net/NetMessages.cs::ShipRemoved.NetId -->
<!-- describes: Assets/Scripts/Hullbreach.Net/NetMessages.cs::ShipRemoved.ShipRemoved -->
<!-- describes: Assets/Scripts/Hullbreach.Net/NetMessages.cs::ShipRemoved.Write -->
<!-- describes: Assets/Scripts/Hullbreach.Net/NetMessages.cs::ShipRemoved.Read -->

Server -> client, reliable ordered: the ship left (an explicit `Leave` or
an input timeout). Without it every replica kept a ghost ship forever.

### MatchEnded

<!-- describes: Assets/Scripts/Hullbreach.Net/NetMessages.cs::MatchEnded -->
<!-- describes: Assets/Scripts/Hullbreach.Net/NetMessages.cs::MatchEnded.MaxIdLength -->
<!-- describes: Assets/Scripts/Hullbreach.Net/NetMessages.cs::MatchEnded.MaxByteSize -->
<!-- describes: Assets/Scripts/Hullbreach.Net/NetMessages.cs::MatchEnded.Sequence -->
<!-- describes: Assets/Scripts/Hullbreach.Net/NetMessages.cs::MatchEnded.Args -->
<!-- describes: Assets/Scripts/Hullbreach.Net/NetMessages.cs::MatchEnded.MatchEnded -->
<!-- describes: Assets/Scripts/Hullbreach.Net/NetMessages.cs::MatchEnded.Write -->
<!-- describes: Assets/Scripts/Hullbreach.Net/NetMessages.cs::MatchEnded.Read -->

Server -> client, reliable ordered (`MessageKind.MatchEnded` = 11): the match
ended, carrying the same `MatchEndedArgs` the server's `MatchEndFeed` got.
Layout: kind u8, sequence u32, `MatchResult` u8, winner peer i32 (-1 for a
draw), peer A i32, peer B i32, duration seconds i32, then each side's
`PlayerMatchStats` (damage, blocks destroyed, blocks placed, time alive, blocks
deconstructed; 5 x i32), then the match id as a u8 length plus ASCII bytes (cut at
`MaxIdLength` = 64). Stats user ids are not sent; the client side has them
empty. `Read` consumes the kind byte, and fails the reader on a truncated
body, an id longer than `MaxIdLength` or an unknown result byte. Draws are
sent too; only the platform reporter skips them.

### ReadyUp

<!-- describes: Assets/Scripts/Hullbreach.Net/NetMessages.cs::ReadyUp -->
<!-- describes: Assets/Scripts/Hullbreach.Net/NetMessages.cs::ReadyUp.ByteSize -->
<!-- describes: Assets/Scripts/Hullbreach.Net/NetMessages.cs::ReadyUp.Ready -->
<!-- describes: Assets/Scripts/Hullbreach.Net/NetMessages.cs::ReadyUp.ReadyUp -->
<!-- describes: Assets/Scripts/Hullbreach.Net/NetMessages.cs::ReadyUp.Write -->
<!-- describes: Assets/Scripts/Hullbreach.Net/NetMessages.cs::ReadyUp.Read -->

Client -> server, reliable (`MessageKind.ReadyUp` = 12): the peer is ready
(or, with `false`, no longer ready) to start. Layout: kind u8, flag u8
(0 or 1; `Read` fails the reader on anything else or a truncated body).
The server only acts on it when `ServerSimulation.RequireReady` is on.

### StormStarted

<!-- describes: Assets/Scripts/Hullbreach.Net/NetMessages.cs::StormStarted -->
<!-- describes: Assets/Scripts/Hullbreach.Net/NetMessages.cs::StormStarted.MaxPhases -->
<!-- describes: Assets/Scripts/Hullbreach.Net/NetMessages.cs::StormStarted.MaxCandidates -->
<!-- describes: Assets/Scripts/Hullbreach.Net/NetMessages.cs::StormStarted.MaxByteSize -->
<!-- describes: Assets/Scripts/Hullbreach.Net/NetMessages.cs::StormStarted.Sequence -->
<!-- describes: Assets/Scripts/Hullbreach.Net/NetMessages.cs::StormStarted.Seed -->
<!-- describes: Assets/Scripts/Hullbreach.Net/NetMessages.cs::StormStarted.StartTick -->
<!-- describes: Assets/Scripts/Hullbreach.Net/NetMessages.cs::StormStarted.ArenaCenter -->
<!-- describes: Assets/Scripts/Hullbreach.Net/NetMessages.cs::StormStarted.Candidates -->
<!-- describes: Assets/Scripts/Hullbreach.Net/NetMessages.cs::StormStarted.Config -->
<!-- describes: Assets/Scripts/Hullbreach.Net/NetMessages.cs::StormStarted.StormStarted -->
<!-- describes: Assets/Scripts/Hullbreach.Net/NetMessages.cs::StormStarted.BuildZone -->
<!-- describes: Assets/Scripts/Hullbreach.Net/NetMessages.cs::StormStarted.TryWrite -->
<!-- describes: Assets/Scripts/Hullbreach.Net/NetMessages.cs::StormStarted.Read -->

Server -> client, reliable ordered (`MessageKind.StormStarted` = 16), sent to
every peer when a match starts (ready-up or not) unless `StormEnabled` is
off. It is everything a client needs to rebuild the match `StormZone`, since
the ring is a pure function of it plus the tick. Layout: kind u8, sequence
u32, seed u32, start tick u32, arena centre f32 x2, candidate count u8 and
that many f32 x2 planet centres (max 16), six config floats (tick rate,
start radius, grace, warning fraction, hard-limit margin, sudden-death DPS),
phase count u8 and that many phases of four f32 (hold, shrink, target radius,
damage per second; max 16). `Seed` is `ServerSimulation.StormSeedFor(matchId)`.
`BuildZone()` returns the same `StormZone` the server runs; the storm tick is
`ShipState.ServerTick - StartTick`. `Read` fails the reader on a truncated
body, counts over the caps, non-finite centres or a config that fails
`StormConfig.Validate`; `TryWrite` refuses an invalid config.

### MatchStarted

<!-- describes: Assets/Scripts/Hullbreach.Net/NetMessages.cs::MatchStarted -->
<!-- describes: Assets/Scripts/Hullbreach.Net/NetMessages.cs::MatchStarted.ByteSize -->
<!-- describes: Assets/Scripts/Hullbreach.Net/NetMessages.cs::MatchStarted.Sequence -->
<!-- describes: Assets/Scripts/Hullbreach.Net/NetMessages.cs::MatchStarted.PeerA -->
<!-- describes: Assets/Scripts/Hullbreach.Net/NetMessages.cs::MatchStarted.PeerB -->
<!-- describes: Assets/Scripts/Hullbreach.Net/NetMessages.cs::MatchStarted.MatchStarted -->
<!-- describes: Assets/Scripts/Hullbreach.Net/NetMessages.cs::MatchStarted.Write -->
<!-- describes: Assets/Scripts/Hullbreach.Net/NetMessages.cs::MatchStarted.Read -->

Server -> client, reliable ordered (`MessageKind.MatchStarted` = 13): both
peers were ready and the match began. Layout: kind u8, sequence u32, peer A
i32, peer B i32. Sent once to every connected peer.

### ShipState

<!-- describes: Assets/Scripts/Hullbreach.Net/NetMessages.cs::ShipState -->
<!-- describes: Assets/Scripts/Hullbreach.Net/NetMessages.cs::ShipState.NetId -->
<!-- describes: Assets/Scripts/Hullbreach.Net/NetMessages.cs::ShipState.Px -->
<!-- describes: Assets/Scripts/Hullbreach.Net/NetMessages.cs::ShipState.Py -->
<!-- describes: Assets/Scripts/Hullbreach.Net/NetMessages.cs::ShipState.Rot -->
<!-- describes: Assets/Scripts/Hullbreach.Net/NetMessages.cs::ShipState.Vx -->
<!-- describes: Assets/Scripts/Hullbreach.Net/NetMessages.cs::ShipState.Vy -->
<!-- describes: Assets/Scripts/Hullbreach.Net/NetMessages.cs::ShipState.Av -->
<!-- describes: Assets/Scripts/Hullbreach.Net/NetMessages.cs::ShipState.AckedInputTick -->
<!-- describes: Assets/Scripts/Hullbreach.Net/NetMessages.cs::ShipState.ByteSize -->
<!-- describes: Assets/Scripts/Hullbreach.Net/NetMessages.cs::ShipState.ServerTick -->
<!-- describes: Assets/Scripts/Hullbreach.Net/NetMessages.cs::ShipState.ShipState -->
<!-- describes: Assets/Scripts/Hullbreach.Net/NetMessages.cs::ShipState.Write -->
<!-- describes: Assets/Scripts/Hullbreach.Net/NetMessages.cs::ShipState.Read -->

Server -> client, UNRELIABLE, ~30-50 Hz: this tick's pose plus
`AckedInputTick`, the newest input tick the server had applied to the ship
(0 if none), which the owning client reconciles against, and `ServerTick`,
the server tick the pose was sampled on (the replica's interpolation
clock; the message is 23 bytes). Losing one is
harmless since the next one supersedes it. See docs/netcode.md#message-table
for the byte layout and quantization.

### ProjectileState

<!-- describes: Assets/Scripts/Hullbreach.Net/NetMessages.cs::ProjectileEntry -->
<!-- describes: Assets/Scripts/Hullbreach.Net/NetMessages.cs::ProjectileEntry.Id -->
<!-- describes: Assets/Scripts/Hullbreach.Net/NetMessages.cs::ProjectileEntry.Px -->
<!-- describes: Assets/Scripts/Hullbreach.Net/NetMessages.cs::ProjectileEntry.Py -->
<!-- describes: Assets/Scripts/Hullbreach.Net/NetMessages.cs::ProjectileEntry.Vx -->
<!-- describes: Assets/Scripts/Hullbreach.Net/NetMessages.cs::ProjectileEntry.Vy -->
<!-- describes: Assets/Scripts/Hullbreach.Net/NetMessages.cs::ProjectileEntry.ProjectileEntry -->
<!-- describes: Assets/Scripts/Hullbreach.Net/NetMessages.cs::ProjectileState -->
<!-- describes: Assets/Scripts/Hullbreach.Net/NetMessages.cs::ProjectileState.ServerTick -->
<!-- describes: Assets/Scripts/Hullbreach.Net/NetMessages.cs::ProjectileState.Entries -->
<!-- describes: Assets/Scripts/Hullbreach.Net/NetMessages.cs::ProjectileState.MaxEntries -->
<!-- describes: Assets/Scripts/Hullbreach.Net/NetMessages.cs::ProjectileState.EntryByteSize -->
<!-- describes: Assets/Scripts/Hullbreach.Net/NetMessages.cs::ProjectileState.ByteSize -->
<!-- describes: Assets/Scripts/Hullbreach.Net/NetMessages.cs::ProjectileState.ProjectileState -->
<!-- describes: Assets/Scripts/Hullbreach.Net/NetMessages.cs::ProjectileState.Write -->
<!-- describes: Assets/Scripts/Hullbreach.Net/NetMessages.cs::ProjectileState.Read -->

Server -> client, UNRELIABLE (`MessageKind.ProjectileState` = 14): every live
server projectile this tick. Layout: kind u8, serverTick u32, count u8, then
count x {id u32, px i16, py i16, vx i16, vy i16}; at most `MaxEntries` (40)
entries, 6 + 12 * count bytes. The set is authoritative: an id absent from the
newest message is gone. After the last shot vanishes the server sends one
empty message so clients clear it. A count above the cap or a short body fails
the reader (INV-001). Projectiles are never predicted; `ClientReplica`
interpolates the last two samples by server tick and does not extrapolate.

### BlockPlaced

<!-- describes: Assets/Scripts/Hullbreach.Net/NetMessages.cs::BlockPlaced -->
<!-- describes: Assets/Scripts/Hullbreach.Net/NetMessages.cs::BlockPlaced.Sequence -->
<!-- describes: Assets/Scripts/Hullbreach.Net/NetMessages.cs::BlockPlaced.NetId -->
<!-- describes: Assets/Scripts/Hullbreach.Net/NetMessages.cs::BlockPlaced.X -->
<!-- describes: Assets/Scripts/Hullbreach.Net/NetMessages.cs::BlockPlaced.Y -->
<!-- describes: Assets/Scripts/Hullbreach.Net/NetMessages.cs::BlockPlaced.TypeId -->
<!-- describes: Assets/Scripts/Hullbreach.Net/NetMessages.cs::BlockPlaced.Mods -->
<!-- describes: Assets/Scripts/Hullbreach.Net/NetMessages.cs::BlockPlaced.BlockPlaced -->
<!-- describes: Assets/Scripts/Hullbreach.Net/NetMessages.cs::BlockPlaced.Write -->
<!-- describes: Assets/Scripts/Hullbreach.Net/NetMessages.cs::BlockPlaced.Read -->

Server -> client, RELIABLE ORDERED: a block was placed. Carries a
sequence number because placement order matters for which cell wins a
race, exactly like destruction order matters for `Connectivity.FindDetached`.

### BlockDestroyed

<!-- describes: Assets/Scripts/Hullbreach.Net/NetMessages.cs::BlockDestroyed -->
<!-- describes: Assets/Scripts/Hullbreach.Net/NetMessages.cs::BlockDestroyed.Sequence -->
<!-- describes: Assets/Scripts/Hullbreach.Net/NetMessages.cs::BlockDestroyed.NetId -->
<!-- describes: Assets/Scripts/Hullbreach.Net/NetMessages.cs::BlockDestroyed.X -->
<!-- describes: Assets/Scripts/Hullbreach.Net/NetMessages.cs::BlockDestroyed.Y -->
<!-- describes: Assets/Scripts/Hullbreach.Net/NetMessages.cs::BlockDestroyed.BlockDestroyed -->
<!-- describes: Assets/Scripts/Hullbreach.Net/NetMessages.cs::BlockDestroyed.Write -->
<!-- describes: Assets/Scripts/Hullbreach.Net/NetMessages.cs::BlockDestroyed.Read -->

Server -> client, RELIABLE ORDERED: a block died. This is the whole point
of the design: both sides run `Connectivity.FindDetached`/
`SplitIntoComponents` after applying this, and derive the identical set of
fragments without a block list ever crossing the wire. See
docs/netcode.md#the-governing-rule-send-causes-not-effects.

### FragmentSpawned

<!-- describes: Assets/Scripts/Hullbreach.Net/NetMessages.cs::FragmentSpawned -->
<!-- describes: Assets/Scripts/Hullbreach.Net/NetMessages.cs::FragmentSpawned.Sequence -->
<!-- describes: Assets/Scripts/Hullbreach.Net/NetMessages.cs::FragmentSpawned.ParentId -->
<!-- describes: Assets/Scripts/Hullbreach.Net/NetMessages.cs::FragmentSpawned.NewId -->
<!-- describes: Assets/Scripts/Hullbreach.Net/NetMessages.cs::FragmentSpawned.Px -->
<!-- describes: Assets/Scripts/Hullbreach.Net/NetMessages.cs::FragmentSpawned.Py -->
<!-- describes: Assets/Scripts/Hullbreach.Net/NetMessages.cs::FragmentSpawned.Rot -->
<!-- describes: Assets/Scripts/Hullbreach.Net/NetMessages.cs::FragmentSpawned.Vx -->
<!-- describes: Assets/Scripts/Hullbreach.Net/NetMessages.cs::FragmentSpawned.Vy -->
<!-- describes: Assets/Scripts/Hullbreach.Net/NetMessages.cs::FragmentSpawned.Av -->
<!-- describes: Assets/Scripts/Hullbreach.Net/NetMessages.cs::FragmentSpawned.FragmentSpawned -->
<!-- describes: Assets/Scripts/Hullbreach.Net/NetMessages.cs::FragmentSpawned.Write -->
<!-- describes: Assets/Scripts/Hullbreach.Net/NetMessages.cs::FragmentSpawned.Read -->

Server -> client, RELIABLE ORDERED: a detached component (from a
`FindDetached` split, on the tick's `BlockDestroyed`/buckling events) is
spawned as its own body. Carries NO block list: both sides already know
which blocks left, because they ran the same flood fill after applying
the same ordered destruction events first.

### BlockDamaged

<!-- describes: Assets/Scripts/Hullbreach.Net/NetMessages.cs::BlockDamaged -->
<!-- describes: Assets/Scripts/Hullbreach.Net/NetMessages.cs::BlockDamaged.Sequence -->
<!-- describes: Assets/Scripts/Hullbreach.Net/NetMessages.cs::BlockDamaged.NetId -->
<!-- describes: Assets/Scripts/Hullbreach.Net/NetMessages.cs::BlockDamaged.X -->
<!-- describes: Assets/Scripts/Hullbreach.Net/NetMessages.cs::BlockDamaged.Y -->
<!-- describes: Assets/Scripts/Hullbreach.Net/NetMessages.cs::BlockDamaged.Damage -->
<!-- describes: Assets/Scripts/Hullbreach.Net/NetMessages.cs::BlockDamaged.BlockDamaged -->
<!-- describes: Assets/Scripts/Hullbreach.Net/NetMessages.cs::BlockDamaged.Write -->
<!-- describes: Assets/Scripts/Hullbreach.Net/NetMessages.cs::BlockDamaged.Read -->

Server -> client, RELIABLE ORDERED: a block took damage but did not die.
Damage is a CAUSE the client cannot derive on its own (the FE solve that
computed it is not bit-identical across machines), so unlike destruction
it must be sent explicitly rather than recomputed locally.

### PowerupApplied

<!-- describes: Assets/Scripts/Hullbreach.Net/NetMessages.cs::PowerupApplied -->
<!-- describes: Assets/Scripts/Hullbreach.Net/NetMessages.cs::PowerupApplied.Sequence -->
<!-- describes: Assets/Scripts/Hullbreach.Net/NetMessages.cs::PowerupApplied.NetId -->
<!-- describes: Assets/Scripts/Hullbreach.Net/NetMessages.cs::PowerupApplied.X -->
<!-- describes: Assets/Scripts/Hullbreach.Net/NetMessages.cs::PowerupApplied.Y -->
<!-- describes: Assets/Scripts/Hullbreach.Net/NetMessages.cs::PowerupApplied.Variant -->
<!-- describes: Assets/Scripts/Hullbreach.Net/NetMessages.cs::PowerupApplied.Seconds10 -->
<!-- describes: Assets/Scripts/Hullbreach.Net/NetMessages.cs::PowerupApplied.PowerupApplied -->
<!-- describes: Assets/Scripts/Hullbreach.Net/NetMessages.cs::PowerupApplied.Seconds -->
<!-- describes: Assets/Scripts/Hullbreach.Net/NetMessages.cs::PowerupApplied.Write -->
<!-- describes: Assets/Scripts/Hullbreach.Net/NetMessages.cs::PowerupApplied.Read -->

Server -> client, RELIABLE ORDERED: a temporary variant transform
(`ShipBody.ApplyPowerup`) landed on a block. `Seconds10` is tenths of a
second in a u16 (`seconds*10`) so a multi-minute buff still fits without a
float on the wire.

### GravityWellSpawned

<!-- describes: Assets/Scripts/Hullbreach.Net/NetMessages.cs::GravityWellSpawned -->
<!-- describes: Assets/Scripts/Hullbreach.Net/NetMessages.cs::GravityWellSpawned.Px -->
<!-- describes: Assets/Scripts/Hullbreach.Net/NetMessages.cs::GravityWellSpawned.Py -->
<!-- describes: Assets/Scripts/Hullbreach.Net/NetMessages.cs::GravityWellSpawned.Mu -->
<!-- describes: Assets/Scripts/Hullbreach.Net/NetMessages.cs::GravityWellSpawned.Radius -->
<!-- describes: Assets/Scripts/Hullbreach.Net/NetMessages.cs::GravityWellSpawned.Seconds10 -->
<!-- describes: Assets/Scripts/Hullbreach.Net/NetMessages.cs::GravityWellSpawned.MuScale -->
<!-- describes: Assets/Scripts/Hullbreach.Net/NetMessages.cs::GravityWellSpawned.GravityWellSpawned -->
<!-- describes: Assets/Scripts/Hullbreach.Net/NetMessages.cs::GravityWellSpawned.FromFloats -->
<!-- describes: Assets/Scripts/Hullbreach.Net/NetMessages.cs::GravityWellSpawned.MuFloat -->
<!-- describes: Assets/Scripts/Hullbreach.Net/NetMessages.cs::GravityWellSpawned.RadiusFloat -->
<!-- describes: Assets/Scripts/Hullbreach.Net/NetMessages.cs::GravityWellSpawned.SecondsFloat -->
<!-- describes: Assets/Scripts/Hullbreach.Net/NetMessages.cs::GravityWellSpawned.PxFloat -->
<!-- describes: Assets/Scripts/Hullbreach.Net/NetMessages.cs::GravityWellSpawned.PyFloat -->
<!-- describes: Assets/Scripts/Hullbreach.Net/NetMessages.cs::GravityWellSpawned.Write -->
<!-- describes: Assets/Scripts/Hullbreach.Net/NetMessages.cs::GravityWellSpawned.Read -->

Server -> client, RELIABLE ORDERED: a temporary gravity well/anti-well
(`IWorldSink.AddTemporaryGravity`) was dropped into the world field. `Mu`
is quantized as a signed 16-bit fixed point at 1/16 per unit via
`MuScale`, wide enough to carry the anti-gravity gun's negative `Mu`, and
`Radius` is a single unsigned byte since well radii never need sub-unit
precision.

### ReplicaEventKind

<!-- describes: Assets/Scripts/Hullbreach.Net/ClientReplica.cs::ReplicaEventKind -->

Effect-worthy events a renderer/audio layer wants to react to, drained via
`ClientReplica.TryDequeueEvent` once applied.

### ReplicaEvent

<!-- describes: Assets/Scripts/Hullbreach.Net/ClientReplica.cs::ReplicaEvent -->
<!-- describes: Assets/Scripts/Hullbreach.Net/ClientReplica.cs::ReplicaEvent.Kind -->
<!-- describes: Assets/Scripts/Hullbreach.Net/ClientReplica.cs::ReplicaEvent.NetId -->
<!-- describes: Assets/Scripts/Hullbreach.Net/ClientReplica.cs::ReplicaEvent.X -->
<!-- describes: Assets/Scripts/Hullbreach.Net/ClientReplica.cs::ReplicaEvent.Y -->
<!-- describes: Assets/Scripts/Hullbreach.Net/ClientReplica.cs::ReplicaEvent.WorldPosition -->
<!-- describes: Assets/Scripts/Hullbreach.Net/ClientReplica.cs::ReplicaEvent.ReplicaEvent -->

One applied event, boxed just enough for a renderer to know what happened
and to which ship, without re-parsing wire bytes.

### ClientReplica

<!-- describes: Assets/Scripts/Hullbreach.Net/ClientReplica.cs::ClientReplica -->
<!-- describes: Assets/Scripts/Hullbreach.Net/ClientReplica.cs::ClientReplica.Ships -->
<!-- describes: Assets/Scripts/Hullbreach.Net/ClientReplica.cs::ClientReplica.PredictionPlanetCrash -->
<!-- describes: Assets/Scripts/Hullbreach.Net/ClientReplica.cs::ClientReplica.PredictionFlightTuning -->
<!-- describes: Assets/Scripts/Hullbreach.Net/ClientReplica.cs::ClientReplica.ApplySnapshot -->
<!-- describes: Assets/Scripts/Hullbreach.Net/ClientReplica.cs::ClientReplica.ApplyState -->
<!-- describes: Assets/Scripts/Hullbreach.Net/ClientReplica.cs::ClientReplica.TryInterpolate -->
<!-- describes: Assets/Scripts/Hullbreach.Net/ClientReplica.cs::ClientReplica.ProjectileIds -->
<!-- describes: Assets/Scripts/Hullbreach.Net/ClientReplica.cs::ClientReplica.ProjectileCount -->
<!-- describes: Assets/Scripts/Hullbreach.Net/ClientReplica.cs::ClientReplica.ApplyProjectileState -->
<!-- describes: Assets/Scripts/Hullbreach.Net/ClientReplica.cs::ClientReplica.TryInterpolateProjectile -->
<!-- describes: Assets/Scripts/Hullbreach.Net/ClientReplica.cs::ClientReplica.TryInterpolateAt -->
<!-- describes: Assets/Scripts/Hullbreach.Net/ClientReplica.cs::ClientReplica.InterpolationDelayTicks -->
<!-- describes: Assets/Scripts/Hullbreach.Net/ClientReplica.cs::ClientReplica.LatestServerTick -->
<!-- describes: Assets/Scripts/Hullbreach.Net/ClientReplica.cs::ClientReplica.SetLocalShip -->
<!-- describes: Assets/Scripts/Hullbreach.Net/ClientReplica.cs::ClientReplica.Predict -->
<!-- describes: Assets/Scripts/Hullbreach.Net/ClientReplica.cs::ClientReplica.TryGetPredicted -->
<!-- describes: Assets/Scripts/Hullbreach.Net/ClientReplica.cs::ClientReplica.PredictionTickRate -->
<!-- describes: Assets/Scripts/Hullbreach.Net/ClientReplica.cs::ClientReplica.MaxPendingInputs -->
<!-- describes: Assets/Scripts/Hullbreach.Net/ClientReplica.cs::ClientReplica.PredictionGravity -->
<!-- describes: Assets/Scripts/Hullbreach.Net/ClientReplica.cs::ClientReplica.LastCorrection -->
<!-- describes: Assets/Scripts/Hullbreach.Net/ClientReplica.cs::ClientReplica.PendingInputCount -->
<!-- describes: Assets/Scripts/Hullbreach.Net/ClientReplica.cs::ClientReplica.ApplyReceived -->
<!-- describes: Assets/Scripts/Hullbreach.Net/ClientReplica.cs::ClientReplica.ApplyReliable -->
<!-- describes: Assets/Scripts/Hullbreach.Net/ClientReplica.cs::ClientReplica.MaxReliableWindow -->
<!-- describes: Assets/Scripts/Hullbreach.Net/ClientReplica.cs::ClientReplica.TryDequeueEvent -->
<!-- describes: Assets/Scripts/Hullbreach.Net/ClientReplica.cs::ClientReplica.BuildInput -->
<!-- describes: Assets/Scripts/Hullbreach.Net/ClientReplica.cs::ClientReplica.MatchStartedPeers -->
<!-- describes: Assets/Scripts/Hullbreach.Net/ClientReplica.cs::ClientReplica.Storm -->
<!-- describes: Assets/Scripts/Hullbreach.Net/ClientReplica.cs::ClientReplica.StormStart -->

The non-authoritative twin of `ServerSimulation`: applies `ShipSnapshot`/
`ShipState`/reliable events received over an `ITransport` (or fed directly
in a test) to build and keep replica `ShipBody` instances in sync with the
server, WITHOUT running a `StructuralSolver` (clients never decide a block
breaks; see `StructuralSolver.BuckledBlocks`).

Reliable events are buffered by sequence number and applied only when the
run is contiguous from the last applied sequence (see `ApplyReliable`).
This is what makes `ClientReplica` correct even against a transport that
reorders reliable messages (see `LoopbackTransport`'s jitter and
`ITransport`'s ordering contract, docs/netcode.md#ordering-what-the-transport-must-and-must-not-guarantee...).

Remote-ship smoothing (S48-2): `ApplyState` keeps the last two poses,
stamped with the `ServerTick` each carries (not their arrival tick, so
poses arriving together still span their true interval). A pose whose
`ServerTick` is older than the newest is dropped (unreliable delivery can
reorder), and one with an equal tick replaces the newest in place, so the
span is never zero or negative. `ApplyGhostPose` shares this rule; ghosts
carry no server tick, so the adapter stamps the (monotonic) client tick. A view calls
`TryInterpolateAt(netId, renderTick, ...)` with `renderTick` =
`LatestServerTick` - `InterpolationDelayTicks` + the fraction of the
current tick elapsed, so it always draws between two real server poses. Rotation
takes the shortest arc across the 0/2pi wrap, and a stale pair holds its
newest pose rather than extrapolating. `NetDemo` draws this way.
Projectiles are not part of `ClientReplica`; on the Netcode for Entities
path the ghost pose already declares `Smoothing` on position and rotation
(`HullbreachGhostPose`).

Local-ship prediction (S48-1): the client that drives a ship calls
`SetLocalShip(netId)` once, then `Predict(input)` for every input it sends.
That steps a private `ShipBody` copy with the same deterministic
`ShipBody.Step` the server runs, so `TryGetPredicted` moves with no
round-trip wait; set `PredictionTickRate` and `PredictionGravity` to the
server's values so both integrate alike. Each input is also kept (at most
`MaxPendingInputs`) until acknowledged. When a `ShipState` for the local
ship arrives, inputs at or before its `AckedInputTick` are dropped, the
predicted body is reset to the server pose and the remaining inputs are
replayed on top; `LastCorrection` is how far that moved the predicted
position (0 when the guess was right). Rebuilding the predicted body
carries the thruster throttle ramps over (`ShipBody.CopyThrottlesFrom`),
so sustained thrust does not restart from zero on every server state.
The sim pose is exact; the drawn pose is eased by a `CorrectionSmoother`:
draw with `TryGetSmoothedPredicted` and call `AdvanceVisualSmoothing(dt)`
once per rendered frame. `TryGetPredicted` stays the raw pose. Fire is not predicted (the server owns projectiles), and a block
change rebuilds the predicted body from the replica grid. `NetDemo`
predicts its thruster ship.

Baselines are per ship. `ApplySnapshot` installs a ship only if no newer
snapshot or removal already covers its `NetId` (it returns false
otherwise), and records the snapshot's sequence as that ship's baseline:
later-arriving events for that ship at or below it are skipped (already
folded in), other ships are untouched. The first snapshot a replica ever
sees also sets the stream cursor; after that a snapshot reserves its own
slot in the ordered stream so the cursor can pass it. An event for a ship
whose snapshot has not arrived yet is held (bounded) and replayed when it
does. `ShipRemoved` drops the ship, raises `ReplicaEventKind.ShipRemoved`
and keeps the baseline so a late duplicate cannot resurrect it. `MatchEnded`
is applied in order like the other reliable events and raises `MatchFeed`
(settable, default null, which drops it) with the decoded args, so a remote
client's `ResultsFlow` sees the end; the Unity client system sets it to
`MatchEndFeed.Shared` for non-thin clients.

Wire data never throws. `ApplyReceived` and `ApplyReliable` return a
`ReplicaApplyResult`: `Applied`, `Buffered` (waiting for a gap),
`Stale` (duplicate or covered), `OutOfWindow` (more than
`MaxReliableWindow` = 512 past the last applied sequence, INV-002;
buffered and deferred counts are capped by the same constant) or
`Malformed` (unknown kind, truncated header). Only the first `length`
bytes are read. A reliable message with a readable header but a short or
undecodable body still consumes its sequence slot, so one bad message
cannot stall the stream. Sequence comparison is wrap-safe.

`MatchStartedPeers` is null until a `MatchStarted` arrives, then holds the
two peer ids the server announced (a lobby can switch to the match view).
`Storm` and `StormStart` stay null until a `StormStarted` arrives; then `Storm`
is the rebuilt `StormZone` (same schedule as the server) and `StormStart`
carries `StartTick` for mapping a server tick to the storm tick.

### ReplicaApplyResult

<!-- describes: Assets/Scripts/Hullbreach.Net/ClientReplica.cs::ReplicaApplyResult -->

What the replica did with one payload: `Applied`, `Buffered`, `Stale`,
`OutOfWindow` or `Malformed`; see `ClientReplica`.

`ApplyFragmentSpawned` (private) only spawns the replica body the
already-derived detached blocks belong in, at the pose the server reports;
it creates an empty-grid placeholder for renderer bookkeeping rather than
carrying the detached block set over from `RunLocalDetach`'s own
`Connectivity.SplitIntoComponents` call, kept minimal since the wire
contract is what deliverable 6 tests.

`RunLocalDetach` (private) locally derives the same detached-component
split the server derived, removing every stranded block from the replica
grid: this is the entire reason `FragmentSpawned` never needs a block list
on the wire, since both sides ran the identical integer flood fill after
applying the identical ordered `BlockDestroyed` events.

`ApplyState` is unreliable and unordered by design: an out-of-order or
duplicate `ShipState` simply becomes the new "newer" interpolation sample
regardless of tick, since a missed/duplicated pose update is harmless.
`ApplyReceived` is the convenience entry point a transport pump should call
for every payload received: it dispatches `ShipSnapshot`/`ShipState`
straight through, applies `GravityWellSpawned` immediately (it carries no
sequence number), and routes every other reliable event through
`ApplyReliable`, which applies a message immediately if it is exactly the
next expected sequence and then drains whatever the gap closing unblocks.

### CorrectionSmoother

<!-- describes: Assets/Scripts/Hullbreach.Net/CorrectionSmoother.cs::CorrectionSmoother -->
<!-- describes: Assets/Scripts/Hullbreach.Net/CorrectionSmoother.cs::CorrectionSmoother.SnapDistance -->
<!-- describes: Assets/Scripts/Hullbreach.Net/CorrectionSmoother.cs::CorrectionSmoother.SnapAngle -->
<!-- describes: Assets/Scripts/Hullbreach.Net/CorrectionSmoother.cs::CorrectionSmoother.DecaySeconds -->
<!-- describes: Assets/Scripts/Hullbreach.Net/CorrectionSmoother.cs::CorrectionSmoother.PositionOffset -->
<!-- describes: Assets/Scripts/Hullbreach.Net/CorrectionSmoother.cs::CorrectionSmoother.RotationOffset -->
<!-- describes: Assets/Scripts/Hullbreach.Net/CorrectionSmoother.cs::CorrectionSmoother.Add -->
<!-- describes: Assets/Scripts/Hullbreach.Net/CorrectionSmoother.cs::CorrectionSmoother.Advance -->
<!-- describes: Assets/Scripts/Hullbreach.Net/CorrectionSmoother.cs::CorrectionSmoother.Clear -->

A visual-only offset that hides reconcile snaps. `Add(old - new)` keeps
the drawn pose continuous; `Advance(dt)` decays it exponentially
(`DecaySeconds` = 0.1, frame-rate independent) and drops it to exactly zero
once tiny. A correction past `SnapDistance` (2 units) or `SnapAngle`
(0.5 rad) is a real teleport and clears the offset instead. Simulation
state never reads it.

### ServerSimulation

<!-- describes: Assets/Scripts/Hullbreach.Net/ServerSimulation.cs::ServerSimulation -->
<!-- describes: Assets/Scripts/Hullbreach.Net/ServerSimulation.cs::ServerSimulation.TickRate -->
<!-- describes: Assets/Scripts/Hullbreach.Net/ServerSimulation.cs::ServerSimulation.TimeoutSeconds -->
<!-- describes: Assets/Scripts/Hullbreach.Net/ServerSimulation.cs::ServerSimulation.InputHoldSeconds -->
<!-- describes: Assets/Scripts/Hullbreach.Net/ServerSimulation.cs::ServerSimulation.Gravity -->
<!-- describes: Assets/Scripts/Hullbreach.Net/ServerSimulation.cs::ServerSimulation.MatchFeed -->
<!-- describes: Assets/Scripts/Hullbreach.Net/ServerSimulation.cs::ServerSimulation.MatchLog -->
<!-- describes: Assets/Scripts/Hullbreach.Net/ServerSimulation.cs::ServerSimulation.MatchTimeLimitSeconds -->
<!-- describes: Assets/Scripts/Hullbreach.Net/ServerSimulation.cs::ServerSimulation.Match -->
<!-- describes: Assets/Scripts/Hullbreach.Net/ServerSimulation.cs::ServerSimulation.RequireReady -->
<!-- describes: Assets/Scripts/Hullbreach.Net/ServerSimulation.cs::ServerSimulation.SetReady -->
<!-- describes: Assets/Scripts/Hullbreach.Net/ServerSimulation.cs::ServerSimulation.AssignQueueMatch -->
<!-- describes: Assets/Scripts/Hullbreach.Net/ServerSimulation.cs::ServerSimulation.BuildCooldownSeconds -->
<!-- describes: Assets/Scripts/Hullbreach.Net/ServerSimulation.cs::ServerSimulation.BuildCooldownRemaining -->
<!-- describes: Assets/Scripts/Hullbreach.Net/ServerSimulation.cs::ServerSimulation.RequireJoinTicket -->
<!-- describes: Assets/Scripts/Hullbreach.Net/ServerSimulation.cs::ServerSimulation.PresentTicket -->
<!-- describes: Assets/Scripts/Hullbreach.Net/ServerSimulation.cs::ServerSimulation.AdoptFirstTicket -->
<!-- describes: Assets/Scripts/Hullbreach.Net/ServerSimulation.cs::ServerSimulation.IsTicketed -->
<!-- describes: Assets/Scripts/Hullbreach.Net/ServerSimulation.cs::ServerSimulation.SkinOf -->
<!-- describes: Assets/Scripts/Hullbreach.Net/ServerSimulation.cs::ServerSimulation.ServerSimulation -->
<!-- describes: Assets/Scripts/Hullbreach.Net/ServerSimulation.cs::ServerSimulation.Ships -->
<!-- describes: Assets/Scripts/Hullbreach.Net/ServerSimulation.cs::ServerSimulation.MaxPeerId -->
<!-- describes: Assets/Scripts/Hullbreach.Net/ServerSimulation.cs::ServerSimulation.FirstFragmentId -->
<!-- describes: Assets/Scripts/Hullbreach.Net/ServerSimulation.cs::ServerSimulation.ConfigureDemoArena -->
<!-- describes: Assets/Scripts/Hullbreach.Net/ServerSimulation.cs::ServerSimulation.DefaultCoreHitScale -->
<!-- describes: Assets/Scripts/Hullbreach.Net/ServerSimulation.cs::ServerSimulation.DefaultArmorHitScale -->
<!-- describes: Assets/Scripts/Hullbreach.Net/ServerSimulation.cs::ServerSimulation.CoreHitScale -->
<!-- describes: Assets/Scripts/Hullbreach.Net/ServerSimulation.cs::ServerSimulation.ArmorHitScale -->
<!-- describes: Assets/Scripts/Hullbreach.Net/ServerSimulation.cs::ServerSimulation.ScaledImpactDamage -->
<!-- describes: Assets/Scripts/Hullbreach.Net/ServerSimulation.cs::ServerSimulation.PlanetCrash -->
<!-- describes: Assets/Scripts/Hullbreach.Net/ServerSimulation.cs::ServerSimulation.FlightTuning -->
<!-- describes: Assets/Scripts/Hullbreach.Net/ServerSimulation.cs::ServerSimulation.Bounds -->
<!-- describes: Assets/Scripts/Hullbreach.Net/ServerSimulation.cs::ServerSimulation.Storm -->
<!-- describes: Assets/Scripts/Hullbreach.Net/ServerSimulation.cs::ServerSimulation.StormEnabled -->
<!-- describes: Assets/Scripts/Hullbreach.Net/ServerSimulation.cs::ServerSimulation.ActiveStorm -->
<!-- describes: Assets/Scripts/Hullbreach.Net/ServerSimulation.cs::ServerSimulation.StormStartTick -->
<!-- describes: Assets/Scripts/Hullbreach.Net/ServerSimulation.cs::ServerSimulation.StormSeedFor -->
<!-- describes: Assets/Scripts/Hullbreach.Net/ServerSimulation.cs::ServerSimulation.Log -->
<!-- describes: Assets/Scripts/Hullbreach.Net/ServerSimulation.cs::ServerSimulation.Join -->
<!-- describes: Assets/Scripts/Hullbreach.Net/ServerSimulation.cs::ServerSimulation.Leave -->
<!-- describes: Assets/Scripts/Hullbreach.Net/ServerSimulation.cs::ServerSimulation.TryDequeueDroppedPeer -->
<!-- describes: Assets/Scripts/Hullbreach.Net/ServerSimulation.cs::ServerSimulation.SetInput -->
<!-- describes: Assets/Scripts/Hullbreach.Net/ServerSimulation.cs::ServerSimulation.Tick -->
<!-- describes: Assets/Scripts/Hullbreach.Net/ServerSimulation.cs::ServerSimulation.DebugDestroyBlock -->

The authoritative, plain-C# server loop: one `ShipBody` + `StructuralSolver`
per connected peer, a shared `GravityField`, and a minimal point-body
projectile simulation (its own `IWorldSink`), all driven at a fixed tick
rate. Never touches `ITransport` directly: every `Tick` call fills the
`IServerOutbox` handed to the constructor, and whatever owns the real
transport (a `MonoBehaviour`, a headless loop) drains that outbox and
forwards it. That separation is deliverable 4's whole point: this class,
and therefore the entire server simulation, compiles and tests without
knowing sockets exist.

Mid-match building is a trade-off (S34-3): while a match is `Running` each peer may
place one block per `BuildCooldownSeconds` (default 1.5 s, counted in server ticks; zero
or less turns it off). A placement inside the cooldown is refused without distrust and
without extending the wait; `BuildCooldownRemaining(peer)` tells a HUD how long is
left. Building before the match starts is never limited. With the block economy on
(the default, see EconomyConfig) a live placement also spends one spare block of that type
from the peer's stock, and removal is a refunded Deconstruct on the same cooldown.

Projectile hits: a hit damages the struck block and also applies the
shot's `Spec.Impulse` to the victim ship at the hit point, along the shot's
direction of travel (same as the Unity-side `Projectile`).

Planet contact: a projectile whose circle (`ProjectileSpec.Radius`) touches
a permanent `GravityField` body (a planet) is despawned that tick, before
any ship hit test, and `Log` records `projectile <id> owner=<peer> hit planet
<index> at (x, y)`. Temporary gravity wells have no surface and never stop
shots.

Match end: when the second peer joins (and no match is live) the server
builds a `Hullbreach.Match.MatchStateMachine` over the two ships' grids,
starts it, and ticks it at the end of every `Tick`, after impacts and
structural damage. A projectile that takes the core to damage 255 leaves
the core block in the grid at 255 (the core is never removed), which the
machine counts as breached, so `MatchFeed` (default `MatchEndFeed.Shared`)
is raised once with the other peer as winner. `Leave`/timeout of a peer
calls `MatchStateMachine.Disconnect`. The machine's clock is simulated
time (ticks * dt). A peer leaving mid-match is a forfeit win for the
other peer, which is reported; a same-tick double core loss is a draw that
also raises the feed (with `Result = Draw`, winner -1) but is skipped by the
platform reporter (it needs a winner), with a logged warning.
`MatchTimeLimitSeconds` (default 600, 0 disables) is passed
to the machine: at expiry the higher core health wins (reported as `TimeLimit`),
equal health is a draw (raised, not reported).
Whenever the machine has ended (after `Tick` or after a `Leave`/timeout
disconnect) the server sends a reliable `MatchEnded` to every connected peer,
once per match. A forfeit therefore reaches only the remaining peer.
Per-player stats come from a tally the server keeps for the live match:
`DamageDealt` (damage applied by the peer's projectiles), `BlocksDestroyed`
(blocks those projectiles destroyed outright), `BlocksPlaced` (placements
while the match is running), `BlocksDeconstructed` (successful deconstructs
while the match is running; stranded blocks that turn into salvage are not
counted) and `TimeAliveSeconds` (match length). The
tally survives the peer's removal so a forfeit still reports it.

`Join` re-broadcasts the new ship's snapshot (reliable) to every OTHER
connected peer so they can build a replica for it; the joining peer
already has its own design locally and does not need it echoed back. It
catches the newcomer up on every ship that already exists BEFORE adding
theirs to the peer table, so the later loop that broadcasts the
newcomer's own snapshot to everyone else never doubles back and resends
an existing ship to itself; that later loop includes the joiner itself,
since it needs a snapshot of its own ship exactly like everyone else
does. The snapshots sent to the joiner for existing ships are stamped
with the current sequence rather than a fresh one (only the joiner gets
them, so a fresh number would leave a gap in everyone else's stream).

When a match is already running, `Join` also sends the joiner the state it missed (`SendLateJoinState`, ticket
KZEE3R4): the `MatchStarted` announcement when ready-up is on, the live `StormStarted`, a `PickupSpawned` for every
crate and piece of salvage in the field, and the joiner's own `InventorySnapshot`. Messages with sequence numbers
are broadcast so nobody's ordered stream gets a gap; a client that already knew them applies them again harmlessly
(same storm seed and start tick, pickup ids are keys). Before a match starts nothing extra is sent.

`Join` returns a `JoinResult` and treats the design as untrusted (INV-003):
`InvalidPeerId` unless `1 <= peer <= MaxPeerId` (the peer id is the ship's
`NetId`), `AlreadyJoined` if the peer has a ship (a join never replaces
one; call `Leave` first), `InvalidDesign` unless
`DesignValidator.ValidateDesign` passes. Damage in the design is ignored
(a new ship is intact) and the claimed velocity is clamped to
`DesignValidator.MaxSpawnSpeed`; position and angle are bounded by the
wire quantization. Fragment `NetId`s cycle through
`FirstFragmentId..65535`, disjoint from peer ids, so a fragment can never
overwrite a peer's replica. Each peer's `StructuralSolver` gets the shared
calibrated `StructuralSolver.DefaultLoadScale` /
`DefaultMaterialStiffnessScale`, the same values `ShipStructure` uses.

`Leave` broadcasts `ShipRemoved` to the remaining peers and orphans the
leaver's in-flight projectiles. `Disconnect(peer)` is the transport-drop
variant: during a running match it holds the ship for `ReconnectGraceSeconds`
(default 20, a tick deadline fixed at the drop) with controls cleared, the
ship still damageable and in the storm, and nothing sent to it; it returns
true when held, and otherwise (no match, grace 0, unknown peer) acts as
`Leave`. The input timeout calls `Disconnect` and queues the peer for
`TryDequeueDroppedPeer` so the host can close its connection. When the window
ends, or the match ends, the held ship goes through the normal removal
(`ShipRemoved`, forfeit). `IsHeld(peer)` reports a held ship.
`SetRemoteAddress(peer, host)` records the connection's remote host (no port, see `RemoteAddress.HostOf`) as the
fallback identity guard: when the held ship's owner or the joiner has no identity and both addresses are known, only
the same address may reclaim it. Residual limit: someone behind the same NAT or on the same machine shares the address.
`SetIdentity(peer, id)` (or the optional `identity` argument of
`PresentTicket`) names the player; a later `Join` re-attaches to the ship held
for the same identity, or to the only held ship when either side has none, and
ignores the submitted design: the ship is re-keyed to the new peer id (old
`ShipRemoved`, new `ShipSnapshot`, then the late-join state below). The match
machine follows through `MatchStateMachine.Rekey`.

`SetInput` keeps the latest axes (clamped to -1..1; -128 decodes to -1) but
latches a fire press until the next `Tick` consumes it, so a release that
arrives before the tick cannot erase the press edge, and ignores a message
whose tick is older than the last accepted one. Peer identity is always the
`peer` argument, never `InputMessage.NetId`. Projectile hits test a circle
of `ProjectileSpec.Radius` against the block cells (`ProjectileHitTest`)
and skip the owner's ship.

Ready-up (S28-3): with `RequireReady` on, joining no longer starts the match.
The host calls `SetReady(peer, ready)` for each decoded `ReadyUp`; once both
peers are ready the match starts and a reliable `MatchStarted` goes to both.
A peer that leaves before the start drops out with its flag, so a newcomer
can take its place. `SetReady` returns false when `RequireReady` is off or
the peer is unknown. Default is off, which keeps start-on-second-join. The
host decodes incoming `ReadyUp` through `HostInbox.Dispatch` (below).

### HostInbox

<!-- describes: Assets/Scripts/Hullbreach.Net/HostInbox.cs::HostInbox -->
<!-- describes: Assets/Scripts/Hullbreach.Net/HostInbox.cs::HostInbox.Dispatch -->

`HostInbox.Dispatch(server, peer, buffer, length)` reads the `MessageKind`
byte of one datagram from a peer and calls `SetInput` (`Input`) or
`SetReady` (`ReadyUp`), or `Leave` (`Leave`, a deliberate leave: no hold). It returns false, applying nothing, for an empty
datagram, a truncated or malformed message, or a kind a client must not send.
The peer is always the transport's sender id. `NetDemo` calls it for every
datagram its server transport receives. A `JoinTicket` datagram goes to
`ServerSimulation.PresentTicket`; a wrong id returns false and the peer is queued
for disconnect.

`ServerSimulation.AdoptFirstTicket` (default false) is for a queue server nobody told its match id: while
`RequireJoinTicket` is on and no match is assigned, the first valid ticket calls `AssignQueueMatch` with its id, so the
opponent's identical ticket is accepted and any other id is refused. `IsTicketed(peer)` says whether a peer has presented
an accepted ticket; the NetCode server system uses it to hold back a peer's join until then.

### JoinResult

<!-- describes: Assets/Scripts/Hullbreach.Net/ServerSimulation.cs::JoinResult -->

Outcome of `ServerSimulation.Join`: `Joined`, `InvalidPeerId`,
`AlreadyJoined`, `InvalidDesign`, `TicketRejected` (`RequireJoinTicket` is on and the
peer has not presented the allocated match id). A non-`Joined` result changes nothing.

### DesignValidator

<!-- describes: Assets/Scripts/Hullbreach.Net/DesignValidator.cs::DesignVerdict -->
<!-- describes: Assets/Scripts/Hullbreach.Net/DesignValidator.cs::DesignValidator -->
<!-- describes: Assets/Scripts/Hullbreach.Net/DesignValidator.cs::DesignValidator.MaxSpawnSpeed -->
<!-- describes: Assets/Scripts/Hullbreach.Net/DesignValidator.cs::DesignValidator.ValidateDesign -->

Server-side check of a client-supplied `ShipSnapshot` before a ship is
built from it: at least one and at most `ShipSnapshot.MaxBlocks` blocks,
known block types, no duplicate cells, exactly one core, and every block
connected to the core. Returns a `DesignVerdict` naming the first rule
broken.

### HitTolerance

<!-- describes: Assets/Scripts/Hullbreach.Net/HitTolerance.cs::HitTolerance -->
<!-- describes: Assets/Scripts/Hullbreach.Net/HitTolerance.cs::HitTolerance.GraceSeconds -->
<!-- describes: Assets/Scripts/Hullbreach.Net/HitTolerance.cs::HitTolerance.MaxMargin -->
<!-- describes: Assets/Scripts/Hullbreach.Net/HitTolerance.cs::HitTolerance.Default -->
<!-- describes: Assets/Scripts/Hullbreach.Net/HitTolerance.cs::HitTolerance.None -->
<!-- describes: Assets/Scripts/Hullbreach.Net/HitTolerance.cs::HitTolerance.MarginFor -->
<!-- describes: Assets/Scripts/Hullbreach.Net/ServerSimulation.cs::ServerSimulation.Tolerance -->

The documented hit tolerance (S49-1). Clients never claim hits: the server
decides every impact against its own ship poses, so "the client and the
server disagree" always resolves server-side, in the defender's favor within
a bound. A projectile's circle is shrunk by `MarginFor(defenderSpeed)` =
`min(MaxMargin, speed * GraceSeconds)` world units before the cell test, so a
graze that overlaps a block by less than the margin is a miss. A shot whose
centre is inside a block is always a hit, however large the margin. The
default is 0.1 s of forgiven lag capped at 0.5 units; `HitTolerance.None`
turns it off. `ServerSimulation.Tolerance` holds the active value. The
defender's trust (see `TrustLevel`) scales the margin: full trust gets all
of it, a peer at the floor gets none.

### TrustLevel

<!-- describes: Assets/Scripts/Hullbreach.Net/TrustLevel.cs::TrustLevel -->
<!-- describes: Assets/Scripts/Hullbreach.Net/TrustLevel.cs::TrustLevel.PenaltyPerEvent -->
<!-- describes: Assets/Scripts/Hullbreach.Net/TrustLevel.cs::TrustLevel.RecoveryPerSecond -->
<!-- describes: Assets/Scripts/Hullbreach.Net/TrustLevel.cs::TrustLevel.Value -->
<!-- describes: Assets/Scripts/Hullbreach.Net/TrustLevel.cs::TrustLevel.AtFloor -->
<!-- describes: Assets/Scripts/Hullbreach.Net/TrustLevel.cs::TrustLevel.Penalize -->
<!-- describes: Assets/Scripts/Hullbreach.Net/TrustLevel.cs::TrustLevel.Recover -->
<!-- describes: Assets/Scripts/Hullbreach.Net/TrustLevel.cs::TrustEventKind -->
<!-- describes: Assets/Scripts/Hullbreach.Net/TrustLevel.cs::TrustEvent -->
<!-- describes: Assets/Scripts/Hullbreach.Net/ServerSimulation.cs::ServerSimulation.TrustOf -->
<!-- describes: Assets/Scripts/Hullbreach.Net/ServerSimulation.cs::ServerSimulation.TryDequeueTrustEvent -->

Per-peer trust (S49-2), 1.0 at join. What lowers it (0.2 each, floor 0):
a block placement or removal the rules refuse, a build request outside build
mode, and input with reserved flag bits set. Lag never does: an input with an
older tick is dropped silently, so honest jitter keeps full trust. What
raises it: 0.02 per second of simulated time, so the floor heals in 50 s.

What tightens as it drops: the defender's hit margin (`HitTolerance`)
scales linearly with trust, and the hold on late input
(`InputHoldSeconds`) scales from 100 % down to 20 %. At the floor the server
refuses that peer's build claims until trust recovers. It never disconnects
a peer for low trust: only the input timeout does that.

Every change is written to `ServerSimulation.MatchLog` as a warning and
queued as a `TrustEvent`; the host drains them with `TryDequeueTrustEvent`
(oldest 256 kept). Sending them on to the platform for the administrator view
is not done here: that needs a platform endpoint (S49 criterion 3).

### ProjectileHitTest

<!-- describes: Assets/Scripts/Hullbreach.Net/ProjectileHitTest.cs::ProjectileHitTest -->
<!-- describes: Assets/Scripts/Hullbreach.Net/ProjectileHitTest.cs::ProjectileHitTest.TryHitShipCell -->

Engine-free circle-versus-block-cell test the server uses for projectile
impacts: finds the occupied cell nearest the circle centre that the circle
overlaps, in the ship's local frame. A zero radius is a point test.

`Tick` advances every ship by one fixed tick (apply latest input, step
the body, tick its structural solver, resolve damage/detachment/
buckling, then emit poses and events) in a fixed, deterministic order
(peer id, then event kind) so sequence numbers are reproducible given
the same inputs. `DebugDestroyBlock` is a test/debug hook that goes
through the exact same broadcast + detach-resolution path a real
projectile impact would, letting a test force a split without simulating
ballistics.

`ResolveDetachAfterDestruction` (private) runs
`Connectivity.FindDetached`/`SplitIntoComponents` once for the whole batch
(never per block), removes every stranded block from the authoritative
grid without individually announcing them (clients derive the same set
from the `BlockDestroyed` events already broadcast), and broadcasts one
`FragmentSpawned` per resulting component so both sides spawn matching
debris bodies. `BroadcastReliable` (private) sends to every connected
peer, not just a ship's own owner, since everyone needs to know every
ship's destruction/damage/fragment events to keep their replicas in
sync.

`ServerWorldSink` (private nested) is the server's own `IWorldSink`:
spawns cannon shots as simple point bodies (no rigid body, no scene
object) and routes gravity-well drops into the shared field while
broadcasting the cause. `BlockGridExtensions.CoreKeyOrDefault` (a small
file-private helper) returns an out-of-range sentinel when the grid has
no core key, so a comparison against a candidate key never needs a
separate `HasValue` branch.

### NetDemo

<!-- describes: Assets/Scripts/Hullbreach.Game/NetDemo.cs::NetDemo -->

Runs a whole `ServerSimulation` + two `ClientReplica` instances in-process
over a jittery `LoopbackTransport`, purely so a handoff engineer can see
the netcode pipeline moving in the Editor without standing up a real
transport. Deliberately tiny: hardcodes two ship designs, drives one with
WASD-style axes and fires the other's cannon on a timer, and renders each
replica as one colored quad per block using runtime-generated
`GameObject`s (no prefabs, independent of `ShipRenderer` since
`ShipRenderer` requires a `ShipController`/`Rigidbody2D` this demo's
replica ships deliberately do not have). Does not touch `DemoScene`; drop
this on an empty `GameObject` in any scene to see it run.

`RefreshVisuals` (private) creates a quad per block lazily, keyed by
(replica, netId, block) so the two clients do not share quads, moves it with
its ship, and destroys any quad whose block or ship the replica no longer
has; `OnDestroy` removes the rest.

### LaunchRole

<!-- describes: Assets/Scripts/Hullbreach.Net/DirectLaunchPlan.cs::LaunchRole -->

What this process is for when it starts: `Lobby` (no direct arguments, the
normal Relay lobby flow), `Host` (server plus local client), `Client`
(client world only, dials an address) or `Server` (server world only, no
player). Chosen by `DirectLaunchPlan.Parse`.

### LanEndpoint

<!-- describes: Assets/Scripts/Hullbreach.Net/LanEndpoint.cs::LanEndpoint -->
<!-- describes: Assets/Scripts/Hullbreach.Net/LanEndpoint.cs::LanEndpoint.#ctor -->
<!-- describes: Assets/Scripts/Hullbreach.Net/LanEndpoint.cs::LanEndpoint.Address -->
<!-- describes: Assets/Scripts/Hullbreach.Net/LanEndpoint.cs::LanEndpoint.Port -->
<!-- describes: Assets/Scripts/Hullbreach.Net/LanEndpoint.cs::LanEndpoint.ToString -->
<!-- describes: Assets/Scripts/Hullbreach.Net/LanEndpoint.cs::LanEndpoint.TryParseAddress -->
<!-- describes: Assets/Scripts/Hullbreach.Net/LanEndpoint.cs::LanEndpoint.TryParse -->

Engine-free reading of the address a player types into the lobby's PLAY ON
LAN section (S28-2). Accepted forms: `192.168.1.23`, `192.168.1.23:7979` and
`localhost[:port]` (mapped to 127.0.0.1). Only numeric IPv4 is accepted, with
no DNS lookup, so parsing never blocks the UI. A missing port uses the
default (7979); a port must be 1-65535. On failure `TryParse` returns false
and `error` is a sentence meant to be shown to the player. The command line
(`-hullbreachConnect`) uses `TryParseAddress`, so both entry points accept
exactly the same addresses.

### DirectLaunchPlan

<!-- describes: Assets/Scripts/Hullbreach.Net/DirectLaunchPlan.cs::DirectLaunchPlan -->
<!-- describes: Assets/Scripts/Hullbreach.Net/DirectLaunchPlan.cs::DirectLaunchPlan.DirectArg -->
<!-- describes: Assets/Scripts/Hullbreach.Net/DirectLaunchPlan.cs::DirectLaunchPlan.ConnectArg -->
<!-- describes: Assets/Scripts/Hullbreach.Net/DirectLaunchPlan.cs::DirectLaunchPlan.PortArg -->
<!-- describes: Assets/Scripts/Hullbreach.Net/DirectLaunchPlan.cs::DirectLaunchPlan.ServerArg -->
<!-- describes: Assets/Scripts/Hullbreach.Net/DirectLaunchPlan.cs::DirectLaunchPlan.MatchIdArg -->
<!-- describes: Assets/Scripts/Hullbreach.Net/DirectLaunchPlan.cs::DirectLaunchPlan.MatchId -->
<!-- describes: Assets/Scripts/Hullbreach.Net/DirectLaunchPlan.cs::DirectLaunchPlan.DefaultPort -->
<!-- describes: Assets/Scripts/Hullbreach.Net/DirectLaunchPlan.cs::DirectLaunchPlan.GameScene -->
<!-- describes: Assets/Scripts/Hullbreach.Net/DirectLaunchPlan.cs::DirectLaunchPlan.LoopbackAddress -->
<!-- describes: Assets/Scripts/Hullbreach.Net/DirectLaunchPlan.cs::DirectLaunchPlan.Role -->
<!-- describes: Assets/Scripts/Hullbreach.Net/DirectLaunchPlan.cs::DirectLaunchPlan.Port -->
<!-- describes: Assets/Scripts/Hullbreach.Net/DirectLaunchPlan.cs::DirectLaunchPlan.ConnectAddress -->
<!-- describes: Assets/Scripts/Hullbreach.Net/DirectLaunchPlan.cs::DirectLaunchPlan.Warnings -->
<!-- describes: Assets/Scripts/Hullbreach.Net/DirectLaunchPlan.cs::DirectLaunchPlan.IsDirect -->
<!-- describes: Assets/Scripts/Hullbreach.Net/DirectLaunchPlan.cs::DirectLaunchPlan.CreatesServerWorld -->
<!-- describes: Assets/Scripts/Hullbreach.Net/DirectLaunchPlan.cs::DirectLaunchPlan.CreatesClientWorld -->
<!-- describes: Assets/Scripts/Hullbreach.Net/DirectLaunchPlan.cs::DirectLaunchPlan.LoadsGameScene -->
<!-- describes: Assets/Scripts/Hullbreach.Net/DirectLaunchPlan.cs::DirectLaunchPlan.Parse -->
<!-- describes: Assets/Scripts/Hullbreach.Net/DirectLaunchPlan.cs::DirectLaunchPlan.Describe -->
<!-- describes: Assets/Scripts/Hullbreach.Net/DirectLaunchPlan.cs::DirectLaunchPlan.MatchStatus -->

Engine-free reading of the direct/LAN command line (S47-5), so the Unity
bootstrap is a thin switch over `Role`. Rules, in priority order:

| Arguments | Role |
| --- | --- |
| dedicated server build, or `-hullbreachServer` | `Server` (`-hullbreachConnect` ignored with a warning) |
| `-hullbreachConnect <ip>` | `Client` |
| `-hullbreachDirect` or `-hullbreachPort <port>` | `Host` |
| none of these | `Lobby` |

Argument names are case-insensitive. `-hullbreachPort` must be 1-65535,
otherwise 7979 is used with a warning. The client address must be a
numeric IPv4 address (or `localhost`); anything else falls back to
`127.0.0.1` with a warning, which `Warnings` carries for the bootstrap to
log. Every direct role (`IsDirect`) loads `MultiplayerGame` itself, since
only the lobby's START GAME would otherwise load it (`LoadsGameScene`).
A `Client` never creates a server world, so two copies on one machine do
not fight over the port and a remote join really dials the remote host.

`Describe()` is the one greppable line per process, for example
`Hullbreach direct: role=client connect=10.0.0.5:7979 scene=MultiplayerGame`.
`MatchStatus(id, ships)` is the proof line a client logs when its match
view changes: `Hullbreach match: connected as #2; replicated ships: 2`.
Launch scripts and log checks grep for both.

### ArenaConfig

<!-- describes: Assets/Scripts/Hullbreach.Net/ArenaConfig.cs::ArenaBodyConfig -->
<!-- describes: Assets/Scripts/Hullbreach.Net/ArenaConfig.cs::ArenaBodyConfig.X -->
<!-- describes: Assets/Scripts/Hullbreach.Net/ArenaConfig.cs::ArenaBodyConfig.Y -->
<!-- describes: Assets/Scripts/Hullbreach.Net/ArenaConfig.cs::ArenaBodyConfig.Mu -->
<!-- describes: Assets/Scripts/Hullbreach.Net/ArenaConfig.cs::ArenaBodyConfig.Radius -->
<!-- describes: Assets/Scripts/Hullbreach.Net/ArenaConfig.cs::ArenaBodyConfig.Restitution -->
<!-- describes: Assets/Scripts/Hullbreach.Net/ArenaConfig.cs::ArenaBodyConfig.ArenaBodyConfig -->
<!-- describes: Assets/Scripts/Hullbreach.Net/ArenaConfig.cs::ArenaBodyConfig.ToGravityBody -->
<!-- describes: Assets/Scripts/Hullbreach.Net/ArenaConfig.cs::ArenaConfig -->
<!-- describes: Assets/Scripts/Hullbreach.Net/ArenaConfig.cs::ArenaConfig.Bodies -->
<!-- describes: Assets/Scripts/Hullbreach.Net/ArenaConfig.cs::ArenaConfig.SpawnLateral -->
<!-- describes: Assets/Scripts/Hullbreach.Net/ArenaConfig.cs::ArenaConfig.SpawnAltitude -->
<!-- describes: Assets/Scripts/Hullbreach.Net/ArenaConfig.cs::ArenaConfig.SpawnVertical -->
<!-- describes: Assets/Scripts/Hullbreach.Net/ArenaConfig.cs::ArenaConfig.SpawnAngleStep -->
<!-- describes: Assets/Scripts/Hullbreach.Net/ArenaConfig.cs::ArenaConfig.Bounds -->
<!-- describes: Assets/Scripts/Hullbreach.Net/ArenaConfig.cs::ArenaConfig.Storm -->
<!-- describes: Assets/Scripts/Hullbreach.Net/ArenaConfig.cs::ArenaConfig.Crash -->
<!-- describes: Assets/Scripts/Hullbreach.Net/ArenaConfig.cs::ArenaConfig.DefaultBounds -->
<!-- describes: Assets/Scripts/Hullbreach.Net/ArenaConfig.cs::ArenaConfig.SpawnSeparation -->
<!-- describes: Assets/Scripts/Hullbreach.Net/ArenaConfig.cs::ArenaConfig.DefaultSpawnSeparation -->
<!-- describes: Assets/Scripts/Hullbreach.Net/ArenaConfig.cs::ArenaConfig.SpawnPose -->
<!-- describes: Assets/Scripts/Hullbreach.Net/ArenaConfig.cs::ArenaConfig.SpawnLineY -->
<!-- describes: Assets/Scripts/Hullbreach.Net/ArenaConfig.cs::ArenaConfig.DefaultSpawnLineY -->
<!-- describes: Assets/Scripts/Hullbreach.Net/ArenaConfig.cs::ArenaConfig.SpawnSpeed -->
<!-- describes: Assets/Scripts/Hullbreach.Net/ArenaConfig.cs::ArenaConfig.SpawnLaunchDegrees -->
<!-- describes: Assets/Scripts/Hullbreach.Net/ArenaConfig.cs::ArenaConfig.DefaultSpawnSpeed -->
<!-- describes: Assets/Scripts/Hullbreach.Net/ArenaConfig.cs::ArenaConfig.DefaultSpawnLaunchDegrees -->
<!-- describes: Assets/Scripts/Hullbreach.Net/ArenaConfig.cs::ArenaConfig.SpawnVelocity -->
<!-- describes: Assets/Scripts/Hullbreach.Net/ArenaConfig.cs::ArenaConfig.ArenaConfig -->
<!-- describes: Assets/Scripts/Hullbreach.Net/ArenaConfig.cs::ArenaConfig.Defaults -->
<!-- describes: Assets/Scripts/Hullbreach.Net/ArenaConfig.cs::ConfigResult -->
<!-- describes: Assets/Scripts/Hullbreach.Net/ArenaConfig.cs::ConfigResult.IsOk -->
<!-- describes: Assets/Scripts/Hullbreach.Net/ArenaConfig.cs::ConfigResult.Value -->
<!-- describes: Assets/Scripts/Hullbreach.Net/ArenaConfig.cs::ConfigResult.Error -->
<!-- describes: Assets/Scripts/Hullbreach.Net/ArenaConfig.cs::ConfigResult.Ok -->
<!-- describes: Assets/Scripts/Hullbreach.Net/ArenaConfig.cs::ConfigResult.Fail -->
<!-- describes: Assets/Scripts/Hullbreach.Net/ArenaConfig.cs::ArenaConfigLoader -->
<!-- describes: Assets/Scripts/Hullbreach.Net/ArenaConfig.cs::ArenaConfigLoader.Parse -->
<!-- describes: Assets/Scripts/Hullbreach.Net/ArenaConfig.cs::ArenaConfigLoader.LoadFile -->

Gravity and arena constants for the demo arena (S40-3), engine-free.
`ArenaConfig` holds the gravity bodies (`x`, `y`, `mu`, `radius`,
`restitution`) and the spawn ring (`lateral`, `altitude`, `vertical`,
`angleStep`, in multiples of pi) that ships orbit `Bodies[0]` on.
`ArenaConfig.Defaults()` is exactly what `ServerSimulation.ConfigureDemoArena`
hard-coded before, and the no-argument `ConfigureDemoArena()` still uses it.

Match spawns (fight pacing): `SpawnSeparation` (JSON `spawn.separation`, default `DefaultSpawnSeparation` = 140) puts the
two ships on opposite sides of `Bounds.Center` on a horizontal line `SpawnLineY` (default -22) away, facing each other (`SpawnPose(slot,
count)`). `ConfigureDemoArena` places the joined peers there, and `ServerSimulation` places the two match peers again
when the match starts, because a client's own join position is only where its ship sat through the build phase. With the
default arena both spawns are about 74 units from the primary planet and 50 from the moon, outside every
atmosphere; a 140 unit gap is about 12 s of approach at the bots' 8 u/s closing cap.

Launch velocity: a ship placed at rest 74 units from the mu-900 planet falls onto it and rests there about 21 s later (an
idle new player felt trapped). `SpawnSpeed` (JSON `spawn.speed`, default 4 u/s) and `SpawnLaunchDegrees` (`spawn.launchDegrees`,
default 100) give each match spawn a velocity (`SpawnVelocity(slot, count)`): `SpawnSpeed` at that angle from "toward the arena
centre", counter-clockwise to +y, mirrored for the +x slot (100 degrees is almost straight up, leaning slightly away from the
centre). An idle ship arcs up and over the arena and first comes within 12 units of a surface or into an atmosphere after
93 to 100 s (headless, `tools/plaincs/bot_report.sh --idle 130`). Speed 0 restores the at-rest spawn. The velocity is set
server-side with the position (match start and `ConfigureDemoArena`), so clients receive it in the first snapshot.
`SpawnSeparation == 0` (built through the constructor without it, or a `spawn` block that gives only `lateral`,
`altitude`, `vertical` or `angleStep`) keeps the old orbit ring around `Bodies[0]`.

`ArenaConfigLoader.Parse(json)` / `LoadFile(path)` read a JSON object such as
`{"bodies":[{"x":0,"y":-60,"mu":900,"radius":18}],"spawn":{"altitude":30}}`.
Omitted keys keep their defaults (a `bodies` array replaces the default
list; each body needs `mu` and `radius`). Bad input (not an object, empty
`bodies`, non-finite or non-numeric values, `mu`/`radius`/`spawn.altitude`
not positive, `restitution` outside [0, 1], unreadable file) returns a
`ConfigResult` with `IsOk == false` and an `Error` sentence; nothing throws.
`ConfigureDemoArena(ArenaConfig)` applies a loaded config.

`Bounds` (S41-1) is the soft arena edge, an `ArenaBounds` from
Hullbreach.World; `DefaultBounds` is radius 100, margin 20, strength 8,
centred on the origin so it fits inside `Quantization.PositionLimit`. The
optional JSON key `bounds` takes `x`, `y`, `radius` (> 0), `margin` (>= 0)
and `strength` (>= 0); omitted keys keep the defaults.
`ServerSimulation.Bounds` holds the active edge and `ServerSimulation.Log`
receives its enter/leave events; each tick a ship in the push zone gets an
inward velocity change after its step, never a solver force.

`Storm` (S41) is the optional JSON `storm` block: scalar keys `tickRate`,
`startRadius`, `graceSeconds`, `warningFraction`, `hardLimitMargin` and
`suddenDeathDamagePerSecond` override the `StormConfig.Default()` values, and
a `phases` array of `{hold, shrink, radius, damage}` (all four required)
replaces the default phases. The result goes through `StormConfig.Validate`,
and a failure comes back as an error prefixed `storm:`; absent means defaults.

Server wiring: when a match starts the server builds the `StormZone` (its
`TickRate` replaces the config rate, planet centres come from the arena
bodies, the arena centre from `Bounds`, the seed from the match id) and sends
`StormStarted`. Each tick it reads `At(serverTick - startTick)` and applies
`DamageFor` to every block of every ship through `ApplyDamageAtWorldPoint`,
after the structural pass and before `MatchStateMachine.Tick`. Damage under
one point is carried per block to the next tick, so slow phases are not
rounded away. A non-core block reaching 255 is destroyed and detached like
any other kill; a core at 255 is a breach, so sudden death ends the match
through the normal core-breach rule. Projectiles outside `WithinHardLimit`
are removed (the server holds no free debris; fragments are client events).

### BlockGridDesign

<!-- describes: Assets/Scripts/Hullbreach.Net/BlockGridDesign.cs::BlockGridDesign -->
<!-- describes: Assets/Scripts/Hullbreach.Net/BlockGridDesign.cs::BlockGridDesign.FormatVersion -->
<!-- describes: Assets/Scripts/Hullbreach.Net/BlockGridDesign.cs::BlockGridDesign.MaxBlocks -->
<!-- describes: Assets/Scripts/Hullbreach.Net/BlockGridDesign.cs::BlockGridDesign.MaxJsonChars -->
<!-- describes: Assets/Scripts/Hullbreach.Net/BlockGridDesign.cs::BlockGridDesign.Serialize -->
<!-- describes: Assets/Scripts/Hullbreach.Net/BlockGridDesign.cs::BlockGridDesign.Parse -->
<!-- describes: Assets/Scripts/Hullbreach.Net/BlockGridDesign.cs::BlockGridDesign.LoadFile -->
<!-- describes: Assets/Scripts/Hullbreach.Net/BlockGridDesign.cs::BlockGridDesign.SaveFile -->

Saved ship designs (S35-1), engine-free. `BlockGridDesign.Serialize(grid)`
writes a `BlockGrid` as JSON; `Parse(json)` / `LoadFile(path)` read it back
into a new `BlockGrid`, and `SaveFile(path, grid)` writes one. The format:

```json
{"version":1,"blocks":[
  {"x":0,"y":0,"type":"Core","mods":0},
  {"x":1,"y":0,"type":"Hull"}]}
```

- `version` (required): must be `1` (`FormatVersion`); any other value is
  refused so a newer file is never half-read.
- `blocks` (required): 1 to 4096 (`MaxBlocks`, the same cap as
  `ShipSnapshot`) objects, written sorted by cell key so output is stable.
- `x`, `y` (required): whole numbers in -128..127 (`BlockKey` range).
- `type` (required): the exact, case-sensitive `BlockType.Name`: `Core`,
  `Hull`, `Armor`, `Thruster`, `Cannon`, `Fin`, `Retro`. Names, not ids, so
  reordering the table cannot silently change a saved design.
- `mods` (optional, default 0): whole number 0..255, the facing and upgrade
  bits of `Block.Modifiers`.

Damage is not saved: a loaded design starts intact.

Loading validates before returning: text over 1 MiB (`MaxJsonChars`) or
nested deeper than 6 levels is refused unparsed; then version, block count,
cell range, known type, `mods` range, no two blocks in one cell, exactly
one `Core`, and every block 4-connected to the core (diagonal contact does
not count). Any failure returns a `ConfigResult` with `IsOk == false` and
an `Error` sentence naming the offending `blocks[i]` where there is one;
nothing throws, including for an unreadable or unwritable file (`SaveFile`
returns the error text, or null on success). Unknown extra keys are ignored.
Builder UI for saving and loading is S35-3.

### OnlineSmoke

<!-- describes: Assets/Scripts/Hullbreach.Net/OnlineSmoke.cs::OnlineSmoke -->
<!-- describes: Assets/Scripts/Hullbreach.Net/OnlineSmoke.cs::OnlineSmoke.EnvVar -->
<!-- describes: Assets/Scripts/Hullbreach.Net/OnlineSmoke.cs::OnlineSmoke.LogPrefix -->
<!-- describes: Assets/Scripts/Hullbreach.Net/OnlineSmoke.cs::OnlineSmoke.Requested -->
<!-- describes: Assets/Scripts/Hullbreach.Net/OnlineSmoke.cs::OnlineSmoke.LobbyName -->
<!-- describes: Assets/Scripts/Hullbreach.Net/OnlineSmoke.cs::OnlineSmoke.StatusLine -->
<!-- describes: Assets/Scripts/Hullbreach.Net/OnlineSmoke.cs::OnlineSmoke.ProfileArg -->
<!-- describes: Assets/Scripts/Hullbreach.Net/OnlineSmoke.cs::OnlineSmoke.Profile -->

Engine-free rules of the headless online smoke test, a demo/testing aid.
`HullbreachLobbyService` logs every lobby status change as
`Hullbreach online: <status>` (with the error in brackets when there is
one), so `Player.log` shows how far Unity Services sign-in got. When the
environment variable `HULLBREACH_ONLINE_SMOKE` is `1`, `true`, `yes` or
`host`, the lobby scene also creates a private Relay lobby named
`Hullbreach smoke <utc time>`, logs
`Hullbreach online: smoke lobby created, join code <code>`, leaves it, and
logs `Hullbreach online: smoke test PASSED` (or `... FAILED: <reason>`).
`play online --headless` sets the variable; see
[doctor.md](../doctor.md#play-commands).

Unity Authentication remembers one anonymous player per **profile**, so
two copies of the game on one computer are the same player and cannot
both be in one lobby. `-hullbreachProfile <name>` (letters, digits, `-`
and `_`, at most 30) starts Unity Services under that profile; anything
else is ignored and the default profile is used. `play online --profile
<name>` passes it.

### Matchmaking

<!-- describes: Assets/Scripts/Hullbreach.Net/MatchHandoff.cs::MatchHandoff -->
<!-- describes: Assets/Scripts/Hullbreach.Net/MatchHandoff.cs::MatchHandoff.MatchHandoff -->
<!-- describes: Assets/Scripts/Hullbreach.Net/MatchHandoff.cs::MatchHandoff.MatchId -->
<!-- describes: Assets/Scripts/Hullbreach.Net/MatchHandoff.cs::MatchHandoff.Host -->
<!-- describes: Assets/Scripts/Hullbreach.Net/MatchHandoff.cs::MatchHandoff.Port -->
<!-- describes: Assets/Scripts/Hullbreach.Net/MatchHandoff.cs::MatchHandoff.OpponentId -->
<!-- describes: Assets/Scripts/Hullbreach.Net/MatchHandoff.cs::MatchHandoff.Skin -->
<!-- describes: Assets/Scripts/Hullbreach.Net/MatchHandoff.cs::MatchHandoff.OpponentSkin -->
<!-- describes: Assets/Scripts/Hullbreach.Net/MatchHandoff.cs::MatchHandoff.ToString -->
<!-- describes: Assets/Scripts/Hullbreach.Net/MatchHandoff.cs::MatchHandoff.Parse -->
<!-- describes: Assets/Scripts/Hullbreach.Net/MatchmakingMachine.cs::MatchmakingState -->
<!-- describes: Assets/Scripts/Hullbreach.Net/MatchmakingMachine.cs::MatchmakingOptions -->
<!-- describes: Assets/Scripts/Hullbreach.Net/MatchmakingMachine.cs::MatchmakingOptions.MatchmakingOptions -->
<!-- describes: Assets/Scripts/Hullbreach.Net/MatchmakingMachine.cs::MatchmakingOptions.PollIntervalSeconds -->
<!-- describes: Assets/Scripts/Hullbreach.Net/MatchmakingMachine.cs::MatchmakingOptions.TimeoutSeconds -->
<!-- describes: Assets/Scripts/Hullbreach.Net/QueueScreenModel.cs::QueueScreenModel -->
<!-- describes: Assets/Scripts/Hullbreach.Net/QueueScreenModel.cs::QueueScreenModel.Status -->
<!-- describes: Assets/Scripts/Hullbreach.Net/QueueScreenModel.cs::QueueScreenModel.Elapsed -->
<!-- describes: Assets/Scripts/Hullbreach.Net/QueueScreenModel.cs::QueueScreenModel.CanCancel -->
<!-- describes: Assets/Scripts/Hullbreach.Net/QueueScreenModel.cs::QueueScreenModel.CanSearch -->
<!-- describes: Assets/Scripts/Hullbreach.Net/QueueScreenModel.cs::QueueScreenModel.IsAlert -->
<!-- describes: Assets/Scripts/Hullbreach.NetCode.Entities/HullbreachQueueView.cs::HullbreachQueueView -->
<!-- describes: Assets/Scripts/Hullbreach.Net/MatchmakingMachine.cs::MatchmakingOptions.MaxConsecutiveErrors -->
<!-- describes: Assets/Scripts/Hullbreach.Net/MatchmakingMachine.cs::MatchmakingOptions.Defaults -->
<!-- describes: Assets/Scripts/Hullbreach.Net/MatchmakingMachine.cs::MatchmakingMachine -->
<!-- describes: Assets/Scripts/Hullbreach.Net/MatchmakingMachine.cs::MatchmakingMachine.MatchmakingMachine -->
<!-- describes: Assets/Scripts/Hullbreach.Net/MatchmakingMachine.cs::MatchmakingMachine.State -->
<!-- describes: Assets/Scripts/Hullbreach.Net/MatchmakingMachine.cs::MatchmakingMachine.Handoff -->
<!-- describes: Assets/Scripts/Hullbreach.Net/MatchmakingMachine.cs::MatchmakingMachine.FailureMessage -->
<!-- describes: Assets/Scripts/Hullbreach.Net/MatchmakingMachine.cs::MatchmakingMachine.Rating -->
<!-- describes: Assets/Scripts/Hullbreach.Net/MatchmakingMachine.cs::MatchmakingMachine.ElapsedSeconds -->
<!-- describes: Assets/Scripts/Hullbreach.Net/MatchmakingMachine.cs::MatchmakingMachine.IsFinished -->
<!-- describes: Assets/Scripts/Hullbreach.Net/MatchmakingMachine.cs::MatchmakingMachine.Start -->
<!-- describes: Assets/Scripts/Hullbreach.Net/MatchmakingMachine.cs::MatchmakingMachine.IsPollDue -->
<!-- describes: Assets/Scripts/Hullbreach.Net/MatchmakingMachine.cs::MatchmakingMachine.MarkRequestSent -->
<!-- describes: Assets/Scripts/Hullbreach.Net/MatchmakingMachine.cs::MatchmakingMachine.CheckTimeout -->
<!-- describes: Assets/Scripts/Hullbreach.Net/MatchmakingMachine.cs::MatchmakingMachine.Cancel -->
<!-- describes: Assets/Scripts/Hullbreach.Net/MatchmakingMachine.cs::MatchmakingMachine.OnQueued -->
<!-- describes: Assets/Scripts/Hullbreach.Net/MatchmakingMachine.cs::MatchmakingMachine.OnMatched -->
<!-- describes: Assets/Scripts/Hullbreach.Net/MatchmakingMachine.cs::MatchmakingMachine.OnIdle -->
<!-- describes: Assets/Scripts/Hullbreach.Net/MatchmakingMachine.cs::MatchmakingMachine.OnError -->
<!-- describes: Assets/Scripts/Hullbreach.Net/MatchmakingClient.cs::QueueWireState -->
<!-- describes: Assets/Scripts/Hullbreach.Net/MatchmakingClient.cs::QueueStatus -->
<!-- describes: Assets/Scripts/Hullbreach.Net/MatchmakingClient.cs::QueueStatus.State -->
<!-- describes: Assets/Scripts/Hullbreach.Net/MatchmakingClient.cs::QueueStatus.Rating -->
<!-- describes: Assets/Scripts/Hullbreach.Net/MatchmakingClient.cs::QueueStatus.WaitedSeconds -->
<!-- describes: Assets/Scripts/Hullbreach.Net/MatchmakingClient.cs::QueueStatus.Window -->
<!-- describes: Assets/Scripts/Hullbreach.Net/MatchmakingClient.cs::QueueStatus.Match -->
<!-- describes: Assets/Scripts/Hullbreach.Net/MatchmakingClient.cs::QueueCallStatus -->
<!-- describes: Assets/Scripts/Hullbreach.Net/MatchmakingClient.cs::QueueOutcome -->
<!-- describes: Assets/Scripts/Hullbreach.Net/MatchmakingClient.cs::QueueOutcome.QueueOutcome -->
<!-- describes: Assets/Scripts/Hullbreach.Net/MatchmakingClient.cs::QueueOutcome.Status -->
<!-- describes: Assets/Scripts/Hullbreach.Net/MatchmakingClient.cs::QueueOutcome.Queue -->
<!-- describes: Assets/Scripts/Hullbreach.Net/MatchmakingClient.cs::QueueOutcome.Message -->
<!-- describes: Assets/Scripts/Hullbreach.Net/MatchmakingClient.cs::QueueOutcome.IsOk -->
<!-- describes: Assets/Scripts/Hullbreach.Net/MatchmakingClient.cs::QueueOutcome.IsRetryable -->
<!-- describes: Assets/Scripts/Hullbreach.Net/MatchmakingClient.cs::QueueOutcome.ToString -->
<!-- describes: Assets/Scripts/Hullbreach.Net/MatchmakingClient.cs::MatchmakingClient -->
<!-- describes: Assets/Scripts/Hullbreach.Net/MatchmakingClient.cs::MatchmakingClient.QueuePath -->
<!-- describes: Assets/Scripts/Hullbreach.Net/MatchmakingClient.cs::MatchmakingClient.MatchmakingClient -->
<!-- describes: Assets/Scripts/Hullbreach.Net/MatchmakingClient.cs::MatchmakingClient.Join -->
<!-- describes: Assets/Scripts/Hullbreach.Net/MatchmakingClient.cs::MatchmakingClient.Poll -->
<!-- describes: Assets/Scripts/Hullbreach.Net/MatchmakingClient.cs::MatchmakingClient.Cancel -->
<!-- describes: Assets/Scripts/Hullbreach.Net/MatchmakingClient.cs::MatchmakingClient.Map -->
<!-- describes: Assets/Scripts/Hullbreach.Net/MatchmakingSession.cs::MatchmakingSession -->
<!-- describes: Assets/Scripts/Hullbreach.Net/MatchmakingSession.cs::MatchmakingSession.MatchmakingSession -->
<!-- describes: Assets/Scripts/Hullbreach.Net/MatchmakingSession.cs::MatchmakingSession.Machine -->
<!-- describes: Assets/Scripts/Hullbreach.Net/MatchmakingSession.cs::MatchmakingSession.Start -->
<!-- describes: Assets/Scripts/Hullbreach.Net/MatchmakingSession.cs::MatchmakingSession.Tick -->
<!-- describes: Assets/Scripts/Hullbreach.Net/MatchmakingSession.cs::MatchmakingSession.Cancel -->

Engine-free online matchmaking: the client side of the platform's
`/api/v1/queue` (S29-2 queue screen, S29-3 handoff). Nothing here uses
UnityEngine and nothing throws on server input; failures are values.

- `MatchmakingClient` sends `POST` (join; a repeat join keeps the place),
  `GET` (status; the platform pairs players on each poll) and `DELETE`
  (leave, which also acknowledges a made match) with the player's bearer
  token, over `IPlatformHttp`. Every answer becomes a `QueueOutcome`
  (`QueueCallStatus`): 401 is `Unauthorized`, 409 `already_matched` is
  `AlreadyMatched`, no answer is `Unreachable`, 5xx is `ServerError`.
  Messages never contain the token.
- `MatchmakingMachine` is the pure state machine (`Idle`, `Queued`,
  `Matched`, `Cancelled`, `Failed`). Time comes from an injected clock in
  seconds. It polls every `PollIntervalSeconds` (default 1), fails after
  `TimeoutSeconds` (default 300; zero waits forever), and tolerates
  `MaxConsecutiveErrors` (default 5) transient failures in a row.
- `MatchmakingSession` joins the two: `Start(token)`, `Tick()` once a
  frame, `Cancel()`. After a matched status it sends the `DELETE`
  acknowledgement, because the platform refuses a new join until then. If
  a join gets `already_matched` it acknowledges once and joins again.
  Answers from a cancelled or earlier search are ignored.
- `MatchHandoff` is the result: `MatchId` (shared by both players),
  `Host` and `Port` parsed from `server_address` (`host:port`, port
  1-65535). A bad address makes the search `Failed`, not an exception.

#### Queue screen

`QueueScreenModel` turns a `MatchmakingMachine` into text and button state:
`Status` (searching with `Elapsed` time, match found, cancelled or the failure
reason), `CanCancel` (only while `Queued`), `CanSearch` (idle, cancelled or
failed) and `IsAlert` (failed; the only state drawn in orange).
`HullbreachQueueView` binds it to the queue canvas: a Cancel button, a Search
again button and a status line, ticking the session once a frame. On a match
it raises `Matched(MatchHandoff)`; connecting the handoff to the game join is
not wired yet.

### ConnectRequest

<!-- describes: Assets/Scripts/Hullbreach.Net/ConnectRequest.cs::ConnectRequest -->
<!-- describes: Assets/Scripts/Hullbreach.Net/ConnectRequest.cs::ConnectRequest.MaxSkins -->
<!-- describes: Assets/Scripts/Hullbreach.Net/ConnectRequest.cs::ConnectRequest.MaxSkinIdLength -->
<!-- describes: Assets/Scripts/Hullbreach.Net/ConnectRequest.cs::ConnectRequest.Host -->
<!-- describes: Assets/Scripts/Hullbreach.Net/ConnectRequest.cs::ConnectRequest.Port -->
<!-- describes: Assets/Scripts/Hullbreach.Net/ConnectRequest.cs::ConnectRequest.MatchId -->
<!-- describes: Assets/Scripts/Hullbreach.Net/ConnectRequest.cs::ConnectRequest.EquippedSkins -->
<!-- describes: Assets/Scripts/Hullbreach.Net/ConnectRequest.cs::ConnectRequest.Describe -->
<!-- describes: Assets/Scripts/Hullbreach.Net/ConnectRequest.cs::ConnectRequest.FromHandoff -->
<!-- describes: Assets/Scripts/Hullbreach.Net/ConnectRequest.cs::QueueMatchId -->
<!-- describes: Assets/Scripts/Hullbreach.Net/ConnectRequest.cs::QueueMatchId.Normalize -->

Engine-free adapter from a `MatchHandoff` to what the connect flow consumes
(S29-3): `Host`, `Port`, the canonical `MatchId` and `EquippedSkins`.
`ConnectRequest.FromHandoff(handoff, skins)` returns a `ConfigResult`; it
fails on an empty address, a `match_id` that is not a non-nil UUID, more than
`MaxSkins` (16) skins, or a skin id that is empty, longer than
`MaxSkinIdLength` (64) or not printable ASCII. Skin ids are trimmed and
de-duplicated. `Describe()` is the one log line for the connect.
`QueueMatchId.Normalize` is the shared UUID check (lowercase, hyphenated).

Server side, `ServerSimulation.AssignQueueMatch(matchId)` validates the queue
id with the same check and names the next match with it, so the result is
reported to the platform under the id both players were given. It is used
once, and returns false for a bad id or while a match is live. Without a
call the match keeps a random uuid, as before.

Still open: the Unity side of the match id handoff (the JoinTicket as a Netcode RPC, the
server bootstrap reading `DirectLaunchPlan.MatchId` and calling `AssignQueueMatch`), and sourcing
equipped skins (the repo has no skin data yet, so the caller passes the ids).

### ConnectTarget

<!-- describes: Assets/Scripts/Hullbreach.Net/ConnectTarget.cs::ConnectTarget -->
<!-- describes: Assets/Scripts/Hullbreach.Net/ConnectTarget.cs::ConnectTarget.Address -->
<!-- describes: Assets/Scripts/Hullbreach.Net/ConnectTarget.cs::ConnectTarget.Port -->
<!-- describes: Assets/Scripts/Hullbreach.Net/ConnectTarget.cs::ConnectTarget.Request -->
<!-- describes: Assets/Scripts/Hullbreach.Net/ConnectTarget.cs::ConnectTarget.Ticket -->
<!-- describes: Assets/Scripts/Hullbreach.Net/ConnectTarget.cs::ConnectTarget.ToString -->
<!-- describes: Assets/Scripts/Hullbreach.Net/ConnectTarget.cs::ConnectTarget.Resolve -->

`ConnectTarget.Resolve(request, resolve)` turns a `ConnectRequest` into a numeric IPv4
endpoint (S29-3b). A numeric host is used as is; a name must be letters, digits, dots and
hyphens and goes through the injected `resolve` function (first IPv4 answer wins). A
throwing resolver, no IPv4 answer or an odd name is an error value. `Ticket` is the
`JoinTicket` the client sends after connecting.

### LeaveMessage

<!-- describes: Assets/Scripts/Hullbreach.Net/NetMessages.cs::LeaveMessage -->
<!-- describes: Assets/Scripts/Hullbreach.Net/NetMessages.cs::LeaveMessage.ByteSize -->
<!-- describes: Assets/Scripts/Hullbreach.Net/NetMessages.cs::LeaveMessage.Write -->
<!-- describes: Assets/Scripts/Hullbreach.Net/NetMessages.cs::LeaveMessage.Read -->

Client -> server, reliable (`MessageKind.Leave` = 21): the player is leaving on purpose (Back to lobby, Quit, the
results-screen exit), sent just before the client closes its connection. Layout: the kind byte alone. `Read` fails the
reader on any other kind or an empty datagram and ignores bytes after the kind, so a later version can append fields.
`HostInbox.Dispatch` answers it with `ServerSimulation.Leave(peer)`: the ship goes at once (`ShipRemoved`, forfeit to the
opponent), even while it is held after an earlier drop. A bare transport drop sends no such message and still goes
through `Disconnect` (the hold). Backward safe: a server that predates kind 21 returns false from `Dispatch` and falls
back to the hold, and an old client simply never sends it. On the Unity NetCode path the same signal is the empty
`HullbreachLeaveRpc`, sent by `HullbreachNetCodeClient.SendLeave`.

### RemoteAddress

<!-- describes: Assets/Scripts/Hullbreach.Net/RemoteAddress.cs::RemoteAddress -->
<!-- describes: Assets/Scripts/Hullbreach.Net/RemoteAddress.cs::RemoteAddress.HostOf -->

`HostOf(endpoint)` reduces `"1.2.3.4:7979"` or `"[::1]:7979"` to the host so a reconnecting player, who gets a new source
port each time, compares equal. Null or empty input, or one with no host, gives null (unknown). It feeds
`ServerSimulation.SetRemoteAddress`.

### JoinTicket

<!-- describes: Assets/Scripts/Hullbreach.Net/NetMessages.cs::JoinTicket -->
<!-- describes: Assets/Scripts/Hullbreach.Net/NetMessages.cs::JoinTicket.ByteSize -->
<!-- describes: Assets/Scripts/Hullbreach.Net/NetMessages.cs::JoinTicket.MatchId -->
<!-- describes: Assets/Scripts/Hullbreach.Net/NetMessages.cs::JoinTicket.MaxSkinLength -->
<!-- describes: Assets/Scripts/Hullbreach.Net/NetMessages.cs::JoinTicket.Skin -->
<!-- describes: Assets/Scripts/Hullbreach.Net/NetMessages.cs::JoinTicket.JoinTicket -->
<!-- describes: Assets/Scripts/Hullbreach.Net/NetMessages.cs::JoinTicket.TryWrite -->
<!-- describes: Assets/Scripts/Hullbreach.Net/NetMessages.cs::JoinTicket.Read -->

Client -> server, reliable (`MessageKind.JoinTicket` = 15): the queue match id the client was
sent to play. Layout: kind u8, then the 16 UUID bytes (.NET `Guid.ToByteArray` order). `Read`
fails the reader on a truncated body or the all-zero id; `TryWrite` refuses a non-UUID. With
`ServerSimulation.RequireJoinTicket` on, the server only accepts `Join` from a peer whose
ticket equals the id from `AssignQueueMatch`; a mismatch queues the peer for disconnect. A
dedicated server is told its id by `-hullbreachMatchId <uuid>` (`DirectLaunchPlan.MatchId`).

An optional tail carries the player's equipped hull-skin slug: one length byte (at most
`MaxSkinLength` = 64) then that many printable ASCII bytes. It is left out entirely for the default
skin, so the message stays the original 17 bytes and old senders still parse; a slug that is too
long or not ASCII is refused by `TryWrite`, and a tail longer than the datagram fails the reader.
`ServerSimulation.PresentTicket(peer, id, skin)` stores the skin as a `ShipSkins` id (`SkinOf(peer)`)
only when the ticket is accepted; an unknown slug is the default skin.

### ShipSkins

<!-- describes: Assets/Scripts/Hullbreach.Net/ShipSkins.cs::ShipSkins -->
<!-- describes: Assets/Scripts/Hullbreach.Net/ShipSkins.cs::ShipSkins.Look -->
<!-- describes: Assets/Scripts/Hullbreach.Net/ShipSkins.cs::ShipSkins.IdOf -->
<!-- describes: Assets/Scripts/Hullbreach.Net/ShipSkins.cs::ShipSkins.SlugOf -->
<!-- describes: Assets/Scripts/Hullbreach.Net/ShipSkins.cs::ShipSkins.LookOf -->
<!-- describes: Assets/Scripts/Hullbreach.Net/ShipSkins.cs::ShipSkins.Count -->

The platform's hull-skin slugs (its seeded catalogue plus the two demo skins) mapped to a one-byte id
(1 through `Count`; 0 is the default look) so the ghost stream can carry them. `Look` is the minimal
visible style: a tint colour, how strongly it mixes into hull-like blocks, and whether alternate
blocks are darkened (stripes). `IdOf` returns 0 for null, empty or unknown slugs, so a skin the game
has not heard of renders as the default instead of breaking the match.

### EconomyConfig

Every block-economy tunable: `Costs` (BlockCosts: budget 60, size cap 40 blocks, welded
surcharge 2), `StartingStock` (3 hull), `MaxStockPerType` (30), `ConstructionSeconds` and
`ConstructionDamage` (a new block starts at Damage 170 and heals over 8 s), `SalvagePercent` (70),
`SalvageSpread`, `RefundPercent` (50), the comeback trickle (`TrickleSeconds` 20,
`TrickleDeficitStep` 0.25, `TrickleMaxMultiplier` 3, `TrickleStockCap` 6, `TrickleMatchCap` 12)
and `Pickups` (PickupConfig). `Enabled=false` restores free building. An optional `economy` JSON
block in the arena config overrides any of it; `Validate()` returns the first problem or null.

### EconomyRules

Stateless, shared by server and HUD: `CheckPlacement` returns a PlacementResult in the order
cooldown, bad request, core, placement verdict, size cap, stock (live) or budget (pre-match).
`BudgetLeft`, `WouldFailImmediately` (cold-solver before/after comparison under the ship's recent
forces) and `Describe` (toast text) round it out.

### PlacementResult

Ok, NoShip, NotBuilding, BadRequest, Cooldown, OutOfStock, SizeCap, OverBudget, CoreNotBuildable,
Disconnected, WouldBuckle, CannotRemove. Only NotBuilding, BadRequest and CannotRemove distrust the peer.

### PlacementResultMessage

Peer-only, unsequenced verdict for every build or deconstruct attempt (action, x, y, type, result,
detail, cooldown ticks). It consumes no sequence number because the reliable stream is global.

### InventorySnapshot

Peer-only, unsequenced, latest-wins by Tick: per-type counts, pre-match BudgetLeft (-1 live),
BlockCount, MaxBlocks and CooldownTicks. More than 16 counts fail the reader.

### PickupSpawned

Sequenced broadcast: a pickup appeared. Its position afterwards is origin + velocity * time.

### PickupDespawned

Sequenced broadcast: a pickup is gone, with a PickupRemoval reason and the collecting peer.

### ClientEquipment

`ClientReplica.Economy` (ClientEconomy): `Stock`, `TotalStock`, `BudgetLeft`, `BlockCount`,
`MaxBlocks`, `CooldownSeconds(nowTick)`, `GetPickups(tick, list)` for the minimap, `LastResult`,
`TryDequeueResult`, `TryDequeueCollected` and `PreviewPlacement`. Read-only; it never changes server state.

### ServerEconomy

`ServerSimulation` additions: `Economy`, `Pickups`, `StockOf`, `BudgetLeftOf`,
`BuildCooldownTicksRemaining`, `GrantStock` (test hook), `CheckPlacement` (read-only), `PlaceBlock`
and `Deconstruct` (both return PlacementResult and notify the owner). `ApplyDesign` replaces a peer's whole
ship with a validated design before the match starts (starter templates, the remembered last design); it
refuses, changing nothing, for an illegal or over-budget design. `TryPlaceBlock` and
`TryRemoveBlock` wrap them. `Join` can now return `DesignTooLarge` or `OverBudget`.
Welded cost is not enforced over the wire (the Welded flag is not carried in snapshots).
