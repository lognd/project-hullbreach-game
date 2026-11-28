using System;
using System.Text;
using Hullbreach.Match;
using Unity.Mathematics;
using Hullbreach.Platform;
using Hullbreach.World;

namespace Hullbreach.Net
{
    // Wire formats. Governing rule and message table: docs/netcode.md.
    // frob:doc docs/reference/hullbreach-net.md#netmessages
    public static class NetMessages
    {
        // See Wire.cs/ITransport/ServerSimulation/ClientReplica for the pieces.
    }

    // Kept as its own byte, not a discriminated union, for single-switch dispatch.
    // frob:doc docs/reference/hullbreach-net.md#messagekind
    public enum MessageKind : byte
    {
        Input = 1,
        ShipSnapshot = 2,
        ShipState = 3,
        BlockPlaced = 4,
        BlockDestroyed = 5,
        FragmentSpawned = 6,
        BlockDamaged = 7,
        PowerupApplied = 8,
        GravityWellSpawned = 9,
        ShipRemoved = 10,
        MatchEnded = 11,
        ReadyUp = 12,
        MatchStarted = 13,
        ProjectileState = 14,
        JoinTicket = 15,
        StormStarted = 16,
        PickupSpawned = 17,
        PickupDespawned = 18,
        InventorySnapshot = 19,
        PlacementResult = 20,
        Leave = 21,
    }

    // Client -> server, unreliable: this tick's intent. Latest-wins on drop.
    // frob:doc docs/reference/hullbreach-net.md#inputmessage
    public readonly struct InputMessage
    {
        // frob:doc docs/reference/hullbreach-net.md#inputmessage
        public readonly ushort NetId;

        // frob:doc docs/reference/hullbreach-net.md#inputmessage
        public readonly uint Tick;

        // Quantized -127..127, unpacked to -1f..1f by /127f (-128 clamps to -1f).
        // frob:doc docs/reference/hullbreach-net.md#inputmessage
        public readonly sbyte ThrustAxis;

        // Quantized -127..127, unpacked to -1f..1f by /127f.
        // frob:doc docs/reference/hullbreach-net.md#inputmessage
        public readonly sbyte Steer;

        // Bit0 = fire pressed. Other bits reserved.
        // frob:doc docs/reference/hullbreach-net.md#inputmessage
        public readonly byte Flags;

        // frob:doc docs/reference/hullbreach-net.md#inputmessage
        public const byte FireBit = 0x01;
        public const byte BuildModeBit = 0x02;
        // Hold-to-disable flight assist.
        // frob:doc docs/reference/hullbreach-net.md#inputmessage
        public const byte AssistOffBit = 0x04;
        public const byte FireHeldBit = 0x08;
        public const byte FireReleasedBit = 0x10;

        // frob:doc docs/reference/hullbreach-net.md#inputmessage
        public InputMessage(ushort netId, uint tick, sbyte thrustAxis, sbyte steer, byte flags)
        {
            NetId = netId;
            Tick = tick;
            ThrustAxis = thrustAxis;
            Steer = steer;
            Flags = flags;
        }

        // frob:doc docs/reference/hullbreach-net.md#inputmessage
        public static InputMessage FromFloats(ushort netId, uint tick, float thrustAxis, float steer, bool firePressed, bool assistOff = false)
        {
            sbyte QuantizeAxis(float v)
            {
                float clamped = Math.Max(-1f, Math.Min(1f, v));
                return (sbyte)Math.Round(clamped * 127f, MidpointRounding.AwayFromZero);
            }
            byte flags = firePressed ? FireBit : (byte)0;
            if (assistOff) flags |= AssistOffBit;
            return new InputMessage(netId, tick, QuantizeAxis(thrustAxis), QuantizeAxis(steer), flags);
        }

        // frob:doc docs/reference/hullbreach-net.md#inputmessage
        public float ThrustAxisFloat => Math.Max(-1f, ThrustAxis / 127f);

        // frob:doc docs/reference/hullbreach-net.md#inputmessage
        public float SteerFloat => Math.Max(-1f, Steer / 127f);

        // frob:doc docs/reference/hullbreach-net.md#inputmessage
        public bool FirePressed => (Flags & FireBit) != 0;
        public bool FireHeld => (Flags & FireHeldBit) != 0;
        public bool FireReleased => (Flags & FireReleasedBit) != 0;

        public bool BuildMode => (Flags & BuildModeBit) != 0;

        // True while the player holds the flight-assist-off key.
        // frob:doc docs/reference/hullbreach-net.md#inputmessage
        public bool AssistOff => (Flags & AssistOffBit) != 0;

        // frob:doc docs/reference/hullbreach-net.md#inputmessage
        public void Write(ref ByteWriter w)
        {
            w.WriteU8((byte)MessageKind.Input);
            w.WriteU16(NetId);
            w.WriteU32(Tick);
            w.WriteI8(ThrustAxis);
            w.WriteI8(Steer);
            w.WriteU8(Flags);
        }

        // Reads the MessageKind byte too, mirroring Write.
        // frob:doc docs/reference/hullbreach-net.md#inputmessage
        public static InputMessage Read(ref ByteReader r)
        {
            r.ReadU8(); // MessageKind
            ushort netId = r.ReadU16();
            uint tick = r.ReadU32();
            sbyte thrust = r.ReadI8();
            sbyte steer = r.ReadI8();
            byte flags = r.ReadU8();
            return new InputMessage(netId, tick, thrust, steer, flags);
        }
    }

    // One block as carried by ShipSnapshot: grid-local position (fits an
    // sbyte per BlockKey's -128..127 range), type, modifiers and damage.
    // frob:doc docs/reference/hullbreach-net.md#snapshotblock
    public readonly struct SnapshotBlock
    {
        // frob:doc docs/reference/hullbreach-net.md#snapshotblock
        public readonly sbyte X;

        // frob:doc docs/reference/hullbreach-net.md#snapshotblock
        public readonly sbyte Y;

        // frob:doc docs/reference/hullbreach-net.md#snapshotblock
        public readonly byte TypeId;

        // frob:doc docs/reference/hullbreach-net.md#snapshotblock
        public readonly byte Mods;

        // frob:doc docs/reference/hullbreach-net.md#snapshotblock
        public readonly byte Damage;

        // frob:doc docs/reference/hullbreach-net.md#snapshotblock
        public SnapshotBlock(sbyte x, sbyte y, byte typeId, byte mods, byte damage)
        {
            X = x;
            Y = y;
            TypeId = typeId;
            Mods = mods;
            Damage = damage;
        }
    }

    // Server -> client, reliable, sent once on join/respawn: the full design.
    // frob:doc docs/reference/hullbreach-net.md#shipsnapshot
    public readonly struct ShipSnapshot
    {
        // frob:doc docs/reference/hullbreach-net.md#shipsnapshot
        public readonly uint Sequence;

        // frob:doc docs/reference/hullbreach-net.md#shipsnapshot
        public readonly ushort NetId;

        // frob:doc docs/reference/hullbreach-net.md#shipsnapshot
        public readonly SnapshotBlock[] Blocks;

        // frob:doc docs/reference/hullbreach-net.md#shipsnapshot
        public readonly short Px;

        // frob:doc docs/reference/hullbreach-net.md#shipsnapshot
        public readonly short Py;

        // frob:doc docs/reference/hullbreach-net.md#shipsnapshot
        public readonly ushort Rot;

        // frob:doc docs/reference/hullbreach-net.md#shipsnapshot
        public readonly short Vx;

        // frob:doc docs/reference/hullbreach-net.md#shipsnapshot
        public readonly short Vy;

        // frob:doc docs/reference/hullbreach-net.md#shipsnapshot
        public readonly ushort Av;

        // Hard cap on blocks per snapshot: bounds what a Read will allocate and
        // what Join will accept, far above any buildable ship (INV-001).
        // frob:doc docs/reference/hullbreach-net.md#shipsnapshot
        // frob:invariant INV-001
        public const int MaxBlocks = 4096;

        // Bytes one SnapshotBlock occupies on the wire.
        const int BlockWireBytes = 5;

        // frob:doc docs/reference/hullbreach-net.md#shipsnapshot
        public ShipSnapshot(uint sequence, ushort netId, SnapshotBlock[] blocks,
                             short px, short py, ushort rot, short vx, short vy, ushort av)
        {
            Sequence = sequence;
            NetId = netId;
            Blocks = blocks;
            Px = px;
            Py = py;
            Rot = rot;
            Vx = vx;
            Vy = vy;
            Av = av;
        }

        // So a caller can size its send buffer without writing twice.
        // frob:doc docs/reference/hullbreach-net.md#shipsnapshot
        public int ByteSize => 1 + 4 + 2 + 2 + (Blocks.Length * BlockWireBytes) + 2 + 2 + 2 + 2 + 2 + 2;

        // frob:doc docs/reference/hullbreach-net.md#shipsnapshot
        public void Write(ref ByteWriter w)
        {
            // A longer list would silently wrap the u16 count; callers validate first.
            if (Blocks.Length > MaxBlocks)
                throw new ArgumentOutOfRangeException(nameof(Blocks), "snapshot exceeds MaxBlocks");
            w.WriteU8((byte)MessageKind.ShipSnapshot);
            w.WriteU32(Sequence);
            w.WriteU16(NetId);
            w.WriteU16((ushort)Blocks.Length);
            for (int i = 0; i < Blocks.Length; i++)
            {
                var b = Blocks[i];
                w.WriteI8(b.X);
                w.WriteI8(b.Y);
                w.WriteU8(b.TypeId);
                w.WriteU8(b.Mods);
                w.WriteU8(b.Damage);
            }
            w.WriteI16(Px);
            w.WriteI16(Py);
            w.WriteU16(Rot);
            w.WriteI16(Vx);
            w.WriteI16(Vy);
            w.WriteU16(Av);
        }

        // frob:doc docs/reference/hullbreach-net.md#shipsnapshot
        public static ShipSnapshot Read(ref ByteReader r)
        {
            r.ReadU8(); // MessageKind
            uint seq = r.ReadU32();
            ushort netId = r.ReadU16();
            int wireCount = r.ReadU16();
            // Never size an allocation from the wire: the count must be
            // plausible AND fit in the bytes actually received (INV-001).
            if (r.Failed || wireCount > MaxBlocks || wireCount * BlockWireBytes > r.Remaining)
            {
                r.Fail();
                return new ShipSnapshot(seq, netId, Array.Empty<SnapshotBlock>(), 0, 0, 0, 0, 0, 0);
            }
            var blocks = new SnapshotBlock[wireCount];
            for (int i = 0; i < blocks.Length; i++)
            {
                sbyte x = r.ReadI8();
                sbyte y = r.ReadI8();
                byte typeId = r.ReadU8();
                byte mods = r.ReadU8();
                byte damage = r.ReadU8();
                blocks[i] = new SnapshotBlock(x, y, typeId, mods, damage);
            }
            short px = r.ReadI16();
            short py = r.ReadI16();
            ushort rot = r.ReadU16();
            short vx = r.ReadI16();
            short vy = r.ReadI16();
            ushort av = r.ReadU16();
            return new ShipSnapshot(seq, netId, blocks, px, py, rot, vx, vy, av);
        }
    }

    // Server -> client, reliable ordered: a ship left (leave or timeout).
    // frob:doc docs/reference/hullbreach-net.md#shipremoved
    public readonly struct ShipRemoved
    {
        // frob:doc docs/reference/hullbreach-net.md#shipremoved
        public readonly uint Sequence;

        // frob:doc docs/reference/hullbreach-net.md#shipremoved
        public readonly ushort NetId;

        // frob:doc docs/reference/hullbreach-net.md#shipremoved
        public ShipRemoved(uint sequence, ushort netId)
        {
            Sequence = sequence;
            NetId = netId;
        }

        // frob:doc docs/reference/hullbreach-net.md#shipremoved
        public void Write(ref ByteWriter w)
        {
            w.WriteU8((byte)MessageKind.ShipRemoved);
            w.WriteU32(Sequence);
            w.WriteU16(NetId);
        }

        // frob:doc docs/reference/hullbreach-net.md#shipremoved
        public static ShipRemoved Read(ref ByteReader r)
        {
            r.ReadU8();
            uint seq = r.ReadU32();
            ushort netId = r.ReadU16();
            return new ShipRemoved(seq, netId);
        }
    }

    // Server -> client, reliable ordered: the match ended (win, forfeit, time limit or draw), with
    // the stats the results screen shows. Clients raise their local MatchEndFeed from it.
    // frob:ticket 01M5VGS9DWNF85ZAQ0GD5X8A1J
    // frob:doc docs/reference/hullbreach-net.md#matchended
    public readonly struct MatchEnded
    {
        // Longest match id carried; longer ids are cut (ids are uuids, 36 chars).
        // frob:doc docs/reference/hullbreach-net.md#matchended
        public const int MaxIdLength = 64;

        // Upper bound of the encoded size, for buffer allocation.
        // frob:doc docs/reference/hullbreach-net.md#matchended
        public const int MaxByteSize = 1 + 4 + 1 + 4 * 4 + 2 * 5 * 4 + 1 + MaxIdLength;

        // frob:doc docs/reference/hullbreach-net.md#matchended
        public readonly uint Sequence;

        // The same args the server's feed carried; stats user ids are not sent (empty on the client).
        // frob:doc docs/reference/hullbreach-net.md#matchended
        public readonly MatchEndedArgs Args;

        // frob:doc docs/reference/hullbreach-net.md#matchended
        public MatchEnded(uint sequence, MatchEndedArgs args)
        {
            Sequence = sequence;
            Args = args;
        }

        // frob:doc docs/reference/hullbreach-net.md#matchended
        public void Write(ref ByteWriter w)
        {
            w.WriteU8((byte)MessageKind.MatchEnded);
            w.WriteU32(Sequence);
            w.WriteU8((byte)Args.Result);
            w.WriteI32(Args.WinnerPeer);
            w.WriteI32(Args.PeerA);
            w.WriteI32(Args.PeerB);
            w.WriteI32(Args.DurationSeconds);
            WriteStats(ref w, Args.StatsA);
            WriteStats(ref w, Args.StatsB);
            string id = Args.MatchId ?? string.Empty;
            byte[] idBytes = Encoding.ASCII.GetBytes(id.Length > MaxIdLength ? id.Substring(0, MaxIdLength) : id);
            w.WriteU8((byte)idBytes.Length);
            foreach (byte b in idBytes) w.WriteU8(b);
        }

        // Reads the MessageKind byte too, mirroring Write; check r.Failed afterwards.
        // frob:doc docs/reference/hullbreach-net.md#matchended
        public static MatchEnded Read(ref ByteReader r)
        {
            r.ReadU8(); // MessageKind
            uint seq = r.ReadU32();
            byte result = r.ReadU8();
            int winner = r.ReadI32();
            int peerA = r.ReadI32();
            int peerB = r.ReadI32();
            int duration = r.ReadI32();
            PlayerMatchStats statsA = ReadStats(ref r);
            PlayerMatchStats statsB = ReadStats(ref r);
            int idLength = r.ReadU8();
            if (r.Failed || idLength > MaxIdLength || idLength > r.Remaining || result > (byte)MatchResult.TimeLimit)
            {
                r.Fail();
                return default;
            }
            var idBytes = new byte[idLength];
            for (int i = 0; i < idLength; i++) idBytes[i] = r.ReadU8();
            var args = new MatchEndedArgs(Encoding.ASCII.GetString(idBytes), winner, peerA, statsA, peerB, statsB,
                duration, (MatchResult)result);
            return new MatchEnded(seq, args);
        }

        static void WriteStats(ref ByteWriter w, PlayerMatchStats s)
        {
            w.WriteI32(s.DamageDealt);
            w.WriteI32(s.BlocksDestroyed);
            w.WriteI32(s.BlocksPlaced);
            w.WriteI32(s.TimeAliveSeconds);
            w.WriteI32(s.BlocksDeconstructed);
        }

        static PlayerMatchStats ReadStats(ref ByteReader r)
        {
            int damage = r.ReadI32();
            int destroyed = r.ReadI32();
            int placed = r.ReadI32();
            int alive = r.ReadI32();
            int deconstructed = r.ReadI32();
            return new PlayerMatchStats(string.Empty, damage, destroyed, placed, alive, deconstructed);
        }
    }

    // Client -> server, reliable: this player is ready (or no longer ready) to start the match.
    // frob:ticket 01M3DG5Y1NW8M51ENVBT7EVKQY
    // frob:doc docs/reference/hullbreach-net.md#readyup
    public readonly struct ReadyUp
    {
        // frob:doc docs/reference/hullbreach-net.md#readyup
        public const int ByteSize = 1 + 1;

        // frob:doc docs/reference/hullbreach-net.md#readyup
        public readonly bool Ready;

        // frob:doc docs/reference/hullbreach-net.md#readyup
        public ReadyUp(bool ready) => Ready = ready;

        // frob:doc docs/reference/hullbreach-net.md#readyup
        public void Write(ref ByteWriter w)
        {
            w.WriteU8((byte)MessageKind.ReadyUp);
            w.WriteU8(Ready ? (byte)1 : (byte)0);
        }

        // Reads the MessageKind byte too; a flag byte other than 0 or 1 fails the reader.
        // frob:doc docs/reference/hullbreach-net.md#readyup
        public static ReadyUp Read(ref ByteReader r)
        {
            r.ReadU8();
            byte flag = r.ReadU8();
            if (r.Failed || flag > 1)
            {
                r.Fail();
                return default;
            }
            return new ReadyUp(flag == 1);
        }
    }

    // Client -> server, reliable: the player is leaving on purpose (Back to lobby, Quit), sent just before the
    // client closes its connection. The server removes the ship at once (ServerSimulation.Leave) instead of holding
    // it for the reconnect grace window that a bare transport drop gets. A server that predates this kind ignores it
    // (HostInbox returns false) and falls back to the grace window, so an old server and a new client still work.
    // frob:doc docs/reference/hullbreach-net.md#leavemessage
    public readonly struct LeaveMessage
    {
        // frob:doc docs/reference/hullbreach-net.md#leavemessage
        public const int ByteSize = 1;

        // frob:doc docs/reference/hullbreach-net.md#leavemessage
        public void Write(ref ByteWriter w) => w.WriteU8((byte)MessageKind.Leave);

        // Reads the MessageKind byte; fails the reader on any other kind. Bytes after it are ignored so a later
        // version can append fields.
        // frob:doc docs/reference/hullbreach-net.md#leavemessage
        public static LeaveMessage Read(ref ByteReader r)
        {
            byte kind = r.ReadU8();
            if (r.Failed || kind != (byte)MessageKind.Leave)
            {
                r.Fail();
                return default;
            }
            return new LeaveMessage();
        }
    }

    // Client -> server, reliable: the queue match id the client was sent to play (S29-3c).
    // The server compares it with the id it was allocated before it accepts a ship.
    // frob:ticket 01M5XACF0K75AVMM0MCNDDWXNE
    // frob:doc docs/reference/hullbreach-net.md#jointicket
    public readonly struct JoinTicket
    {
        // frob:doc docs/reference/hullbreach-net.md#jointicket
        public const int ByteSize = 1 + 16;

        // Canonical lowercase UUID (QueueMatchId form).
        // frob:doc docs/reference/hullbreach-net.md#jointicket
        public readonly string MatchId;

        // Longest skin slug on the wire.
        // frob:doc docs/reference/hullbreach-net.md#jointicket
        public const int MaxSkinLength = 64;

        // The equipped hull-skin slug; empty (and then not written at all, so the message stays the
        // original 17 bytes) for the default skin.
        // frob:doc docs/reference/hullbreach-net.md#jointicket
        public readonly string Skin;

        // frob:doc docs/reference/hullbreach-net.md#jointicket
        public JoinTicket(string matchId, string skin = null)
        {
            MatchId = matchId;
            Skin = skin ?? string.Empty;
        }

        // False (writing nothing) when the id is not a UUID, so a bad id never reaches the wire.
        // frob:doc docs/reference/hullbreach-net.md#jointicket
        public bool TryWrite(ref ByteWriter w)
        {
            if (!QueueMatchId.Normalize(MatchId).IsOk) return false;
            string skin = Skin ?? string.Empty;
            if (skin.Length > MaxSkinLength) return false;
            foreach (char c in skin) if (c < 0x20 || c > 0x7E) return false;
            w.WriteU8((byte)MessageKind.JoinTicket);
            foreach (byte b in Guid.ParseExact(MatchId.Trim(), "D").ToByteArray()) w.WriteU8(b);
            if (skin.Length > 0)
            {
                w.WriteU8((byte)skin.Length);
                foreach (char c in skin) w.WriteU8((byte)c);
            }
            return true;
        }

        // Reads the MessageKind byte too; a truncated body or the all-zero id fails the reader.
        // frob:doc docs/reference/hullbreach-net.md#jointicket
        public static JoinTicket Read(ref ByteReader r)
        {
            r.ReadU8();
            var bytes = new byte[16];
            for (int i = 0; i < bytes.Length; i++) bytes[i] = r.ReadU8();
            if (r.Failed) return default;
            var guid = new Guid(bytes);
            if (guid == Guid.Empty)
            {
                r.Fail();
                return default;
            }
            string skin = string.Empty;
            if (r.Remaining > 0)
            {
                int length = r.ReadU8();
                if (length > MaxSkinLength || length > r.Remaining)
                {
                    r.Fail();
                    return default;
                }
                var text = new System.Text.StringBuilder(MaxSkinLength);
                for (int i = 0; i < length; i++) text.Append((char)r.ReadU8());
                skin = text.ToString();
            }
            return new JoinTicket(guid.ToString("D"), skin);
        }
    }
    // Server -> client, reliable ordered: everything a client needs to rebuild the match's StormZone.
    // The ring is a pure function of this plus the tick, so nothing else is replicated (S41).
    // frob:ticket 01M7EXAGAAS0CRAVC1BEXJ5598
    // frob:doc docs/reference/hullbreach-net.md#stormstarted
    public readonly struct StormStarted
    {
        // frob:doc docs/reference/hullbreach-net.md#stormstarted
        public const int MaxPhases = 16;
        // frob:doc docs/reference/hullbreach-net.md#stormstarted
        public const int MaxCandidates = 16;
        // kind, seq, seed, startTick, arena centre, candidate count, 16 candidates,
        // six config floats, phase count, 16 phases of four floats.
        // frob:doc docs/reference/hullbreach-net.md#stormstarted
        public const int MaxByteSize = 1 + 4 + 4 + 4 + 8 + 1 + MaxCandidates * 8 + 6 * 4 + 1 + MaxPhases * 16;

        // frob:doc docs/reference/hullbreach-net.md#stormstarted
        public readonly uint Sequence;
        // Picks the planet the last ring drifts toward; derived from the match id.
        // frob:doc docs/reference/hullbreach-net.md#stormstarted
        public readonly uint Seed;
        // Server tick the match began on; storm tick = server tick - StartTick.
        // frob:doc docs/reference/hullbreach-net.md#stormstarted
        public readonly uint StartTick;
        // frob:doc docs/reference/hullbreach-net.md#stormstarted
        public readonly float2 ArenaCenter;
        // Planet centres the final ring may drift toward.
        // frob:doc docs/reference/hullbreach-net.md#stormstarted
        public readonly float2[] Candidates;
        // frob:doc docs/reference/hullbreach-net.md#stormstarted
        public readonly StormConfig Config;

        // frob:doc docs/reference/hullbreach-net.md#stormstarted
        public StormStarted(uint sequence, uint seed, uint startTick, float2 arenaCenter,
            float2[] candidates, StormConfig config)
        {
            Sequence = sequence; Seed = seed; StartTick = startTick; ArenaCenter = arenaCenter;
            Candidates = candidates ?? new float2[0]; Config = config;
        }

        // The same zone the server built.
        // frob:doc docs/reference/hullbreach-net.md#stormstarted
        public StormZone BuildZone() => new StormZone(Config, ArenaCenter, Candidates, Seed);

        // False (writing nothing) when the config is invalid or over the wire caps.
        // frob:doc docs/reference/hullbreach-net.md#stormstarted
        public bool TryWrite(ref ByteWriter w)
        {
            if (Config.Validate() != null || Config.Phases.Length > MaxPhases
                || Candidates.Length > MaxCandidates) return false;
            w.WriteU8((byte)MessageKind.StormStarted);
            w.WriteU32(Sequence);
            w.WriteU32(Seed);
            w.WriteU32(StartTick);
            w.WriteF32(ArenaCenter.x); w.WriteF32(ArenaCenter.y);
            w.WriteU8((byte)Candidates.Length);
            foreach (float2 c in Candidates) { w.WriteF32(c.x); w.WriteF32(c.y); }
            w.WriteF32(Config.TickRate); w.WriteF32(Config.StartRadius); w.WriteF32(Config.GraceSeconds);
            w.WriteF32(Config.WarningFraction); w.WriteF32(Config.HardLimitMargin);
            w.WriteF32(Config.SuddenDeathDamagePerSecond);
            w.WriteU8((byte)Config.Phases.Length);
            foreach (StormPhase p in Config.Phases)
            {
                w.WriteF32(p.HoldSeconds); w.WriteF32(p.ShrinkSeconds);
                w.WriteF32(p.TargetRadius); w.WriteF32(p.DamagePerSecond);
            }
            return true;
        }

        // Reads the MessageKind byte too; counts over the caps or a config that fails Validate fail the reader.
        // frob:doc docs/reference/hullbreach-net.md#stormstarted
        public static StormStarted Read(ref ByteReader r)
        {
            r.ReadU8();
            uint seq = r.ReadU32(), seed = r.ReadU32(), start = r.ReadU32();
            var center = new float2(r.ReadF32(), r.ReadF32());
            int nc = r.ReadU8();
            if (r.Failed || nc > MaxCandidates || r.Remaining < nc * 8) { r.Fail(); return default; }
            var cands = new float2[nc];
            for (int i = 0; i < nc; i++) cands[i] = new float2(r.ReadF32(), r.ReadF32());
            float tick = r.ReadF32(), radius = r.ReadF32(), grace = r.ReadF32();
            float warn = r.ReadF32(), margin = r.ReadF32(), sd = r.ReadF32();
            int np = r.ReadU8();
            if (r.Failed || np > MaxPhases || r.Remaining < np * 16) { r.Fail(); return default; }
            var phases = new StormPhase[np];
            for (int i = 0; i < np; i++)
                phases[i] = new StormPhase(r.ReadF32(), r.ReadF32(), r.ReadF32(), r.ReadF32());
            if (r.Failed) return default;
            var config = new StormConfig(tick, radius, grace, warn, margin, sd, phases);
            bool finite = math.all(math.isfinite(center));
            foreach (float2 c in cands) finite &= math.all(math.isfinite(c));
            if (!finite || config.Validate() != null) { r.Fail(); return default; }
            return new StormStarted(seq, seed, start, center, cands, config);
        }
    }

    // Server -> client, reliable ordered: both peers were ready and the match is now running.
    // frob:ticket 01M3DG5Y1NW8M51ENVBT7EVKQY
    // frob:doc docs/reference/hullbreach-net.md#matchstarted
    public readonly struct MatchStarted
    {
        // frob:doc docs/reference/hullbreach-net.md#matchstarted
        public const int ByteSize = 1 + 4 + 4 + 4 + 4;

        // frob:doc docs/reference/hullbreach-net.md#matchstarted
        public readonly uint Sequence;

        // The two peers (ship NetIds) the match was started for, lower id first.
        // frob:doc docs/reference/hullbreach-net.md#matchstarted
        public readonly int PeerA;

        // frob:doc docs/reference/hullbreach-net.md#matchstarted
        public readonly int PeerB;

        // frob:doc docs/reference/hullbreach-net.md#matchstarted
        public readonly uint PlanetLayoutSeed;

        public MatchStarted(uint sequence, int peerA, int peerB, uint planetLayoutSeed = 0)
        {
            Sequence = sequence;
            PeerA = peerA;
            PeerB = peerB;
            PlanetLayoutSeed = planetLayoutSeed;
        }

        // frob:doc docs/reference/hullbreach-net.md#matchstarted
        public void Write(ref ByteWriter w)
        {
            w.WriteU8((byte)MessageKind.MatchStarted);
            w.WriteU32(Sequence);
            w.WriteI32(PeerA);
            w.WriteI32(PeerB);
            if (PlanetLayoutSeed != 0) w.WriteU32(PlanetLayoutSeed);
        }

        // Reads the MessageKind byte too, mirroring Write; check r.Failed afterwards.
        // frob:doc docs/reference/hullbreach-net.md#matchstarted
        public static MatchStarted Read(ref ByteReader r)
        {
            r.ReadU8();
            uint seq = r.ReadU32();
            int a = r.ReadI32();
            int b = r.ReadI32();
            return new MatchStarted(seq, a, b, r.Remaining > 0 ? r.ReadU32() : 0);
        }
    }

    // Server -> client, unreliable, ~30-50 Hz: this tick's pose.
    // frob:doc docs/reference/hullbreach-net.md#shipstate
    public readonly struct ShipState
    {
        // frob:doc docs/reference/hullbreach-net.md#shipstate
        public readonly ushort NetId;

        // frob:doc docs/reference/hullbreach-net.md#shipstate
        public readonly short Px;

        // frob:doc docs/reference/hullbreach-net.md#shipstate
        public readonly short Py;

        // frob:doc docs/reference/hullbreach-net.md#shipstate
        public readonly ushort Rot;

        // frob:doc docs/reference/hullbreach-net.md#shipstate
        public readonly short Vx;

        // frob:doc docs/reference/hullbreach-net.md#shipstate
        public readonly short Vy;

        // frob:doc docs/reference/hullbreach-net.md#shipstate
        public readonly ushort Av;

        // frob:doc docs/reference/hullbreach-net.md#shipstate
        public const int ByteSize = 1 + 2 + 2 + 2 + 2 + 2 + 2 + 2 + 4 + 4;

        // Newest input tick the server had applied to this ship; 0 if none (S48-1).
        // frob:doc docs/reference/hullbreach-net.md#shipstate
        public readonly uint AckedInputTick;

        // Server tick this pose was sampled on; the replica's interpolation clock.
        // frob:ticket 01M5VP8KEQGKSSKWC0NFXE2KNB
        // frob:doc docs/reference/hullbreach-net.md#shipstate
        public readonly uint ServerTick;

        // frob:doc docs/reference/hullbreach-net.md#shipstate
        public ShipState(ushort netId, short px, short py, ushort rot, short vx, short vy, ushort av, uint ackedInputTick = 0, uint serverTick = 0)
        {
            AckedInputTick = ackedInputTick;
            ServerTick = serverTick;
            NetId = netId;
            Px = px;
            Py = py;
            Rot = rot;
            Vx = vx;
            Vy = vy;
            Av = av;
        }

        // frob:doc docs/reference/hullbreach-net.md#shipstate
        public void Write(ref ByteWriter w)
        {
            w.WriteU8((byte)MessageKind.ShipState);
            w.WriteU16(NetId);
            w.WriteI16(Px);
            w.WriteI16(Py);
            w.WriteU16(Rot);
            w.WriteI16(Vx);
            w.WriteI16(Vy);
            w.WriteU16(Av);
            w.WriteU32(AckedInputTick);
            w.WriteU32(ServerTick);
        }

        // frob:doc docs/reference/hullbreach-net.md#shipstate
        public static ShipState Read(ref ByteReader r)
        {
            r.ReadU8();
            ushort netId = r.ReadU16();
            short px = r.ReadI16();
            short py = r.ReadI16();
            ushort rot = r.ReadU16();
            short vx = r.ReadI16();
            short vy = r.ReadI16();
            ushort av = r.ReadU16();
            uint acked = r.ReadU32();
            uint serverTick = r.ReadU32();
            return new ShipState(netId, px, py, rot, vx, vy, av, acked, serverTick);
        }
    }

    // Server -> client, reliable ordered: a block was placed.
    // frob:doc docs/reference/hullbreach-net.md#blockplaced
    public readonly struct BlockPlaced
    {
        // frob:doc docs/reference/hullbreach-net.md#blockplaced
        public readonly uint Sequence;

        // frob:doc docs/reference/hullbreach-net.md#blockplaced
        public readonly ushort NetId;

        // frob:doc docs/reference/hullbreach-net.md#blockplaced
        public readonly sbyte X;

        // frob:doc docs/reference/hullbreach-net.md#blockplaced
        public readonly sbyte Y;

        // frob:doc docs/reference/hullbreach-net.md#blockplaced
        public readonly byte TypeId;

        // frob:doc docs/reference/hullbreach-net.md#blockplaced
        public readonly byte Mods;

        // frob:doc docs/reference/hullbreach-net.md#blockplaced
        public readonly byte InitialDamage;

        public BlockPlaced(uint sequence, ushort netId, sbyte x, sbyte y, byte typeId, byte mods, byte initialDamage = 0)
        {
            Sequence = sequence;
            NetId = netId;
            X = x;
            Y = y;
            TypeId = typeId;
            Mods = mods;
            InitialDamage = initialDamage;
        }

        // frob:doc docs/reference/hullbreach-net.md#blockplaced
        public void Write(ref ByteWriter w)
        {
            w.WriteU8((byte)MessageKind.BlockPlaced);
            w.WriteU32(Sequence);
            w.WriteU16(NetId);
            w.WriteI8(X);
            w.WriteI8(Y);
            w.WriteU8(TypeId);
            w.WriteU8(Mods);
            if (InitialDamage > 0) w.WriteU8(InitialDamage);
        }

        // frob:doc docs/reference/hullbreach-net.md#blockplaced
        public static BlockPlaced Read(ref ByteReader r)
        {
            r.ReadU8();
            uint seq = r.ReadU32();
            ushort netId = r.ReadU16();
            sbyte x = r.ReadI8();
            sbyte y = r.ReadI8();
            byte typeId = r.ReadU8();
            byte mods = r.ReadU8();
            return new BlockPlaced(seq, netId, x, y, typeId, mods, r.Remaining > 0 ? r.ReadU8() : (byte)0);
        }
    }

    // Server -> client, reliable ordered: a block died; see the reference page.
    // frob:doc docs/reference/hullbreach-net.md#blockdestroyed
    public readonly struct BlockDestroyed
    {
        // frob:doc docs/reference/hullbreach-net.md#blockdestroyed
        public readonly uint Sequence;

        // frob:doc docs/reference/hullbreach-net.md#blockdestroyed
        public readonly ushort NetId;

        // frob:doc docs/reference/hullbreach-net.md#blockdestroyed
        public readonly sbyte X;

        // frob:doc docs/reference/hullbreach-net.md#blockdestroyed
        public readonly sbyte Y;

        // frob:doc docs/reference/hullbreach-net.md#blockdestroyed
        public BlockDestroyed(uint sequence, ushort netId, sbyte x, sbyte y)
        {
            Sequence = sequence;
            NetId = netId;
            X = x;
            Y = y;
        }

        // frob:doc docs/reference/hullbreach-net.md#blockdestroyed
        public void Write(ref ByteWriter w)
        {
            w.WriteU8((byte)MessageKind.BlockDestroyed);
            w.WriteU32(Sequence);
            w.WriteU16(NetId);
            w.WriteI8(X);
            w.WriteI8(Y);
        }

        // frob:doc docs/reference/hullbreach-net.md#blockdestroyed
        public static BlockDestroyed Read(ref ByteReader r)
        {
            r.ReadU8();
            uint seq = r.ReadU32();
            ushort netId = r.ReadU16();
            sbyte x = r.ReadI8();
            sbyte y = r.ReadI8();
            return new BlockDestroyed(seq, netId, x, y);
        }
    }

    // Server -> client, reliable ordered: a detached component is spawned.
    // frob:doc docs/reference/hullbreach-net.md#fragmentspawned
    public readonly struct FragmentSpawned
    {
        // frob:doc docs/reference/hullbreach-net.md#fragmentspawned
        public readonly uint Sequence;

        // frob:doc docs/reference/hullbreach-net.md#fragmentspawned
        public readonly ushort ParentId;

        // frob:doc docs/reference/hullbreach-net.md#fragmentspawned
        public readonly ushort NewId;

        // frob:doc docs/reference/hullbreach-net.md#fragmentspawned
        public readonly short Px;

        // frob:doc docs/reference/hullbreach-net.md#fragmentspawned
        public readonly short Py;

        // frob:doc docs/reference/hullbreach-net.md#fragmentspawned
        public readonly ushort Rot;

        // frob:doc docs/reference/hullbreach-net.md#fragmentspawned
        public readonly short Vx;

        // frob:doc docs/reference/hullbreach-net.md#fragmentspawned
        public readonly short Vy;

        // frob:doc docs/reference/hullbreach-net.md#fragmentspawned
        public readonly ushort Av;

        // frob:doc docs/reference/hullbreach-net.md#fragmentspawned
        public FragmentSpawned(uint sequence, ushort parentId, ushort newId,
                                short px, short py, ushort rot, short vx, short vy, ushort av)
        {
            Sequence = sequence;
            ParentId = parentId;
            NewId = newId;
            Px = px;
            Py = py;
            Rot = rot;
            Vx = vx;
            Vy = vy;
            Av = av;
        }

        // frob:doc docs/reference/hullbreach-net.md#fragmentspawned
        public void Write(ref ByteWriter w)
        {
            w.WriteU8((byte)MessageKind.FragmentSpawned);
            w.WriteU32(Sequence);
            w.WriteU16(ParentId);
            w.WriteU16(NewId);
            w.WriteI16(Px);
            w.WriteI16(Py);
            w.WriteU16(Rot);
            w.WriteI16(Vx);
            w.WriteI16(Vy);
            w.WriteU16(Av);
        }

        // frob:doc docs/reference/hullbreach-net.md#fragmentspawned
        public static FragmentSpawned Read(ref ByteReader r)
        {
            r.ReadU8();
            uint seq = r.ReadU32();
            ushort parentId = r.ReadU16();
            ushort newId = r.ReadU16();
            short px = r.ReadI16();
            short py = r.ReadI16();
            ushort rot = r.ReadU16();
            short vx = r.ReadI16();
            short vy = r.ReadI16();
            ushort av = r.ReadU16();
            return new FragmentSpawned(seq, parentId, newId, px, py, rot, vx, vy, av);
        }
    }

    // Server -> client, reliable ordered: damage, a CAUSE the client can't derive.
    // frob:doc docs/reference/hullbreach-net.md#blockdamaged
    public readonly struct BlockDamaged
    {
        // frob:doc docs/reference/hullbreach-net.md#blockdamaged
        public readonly uint Sequence;

        // frob:doc docs/reference/hullbreach-net.md#blockdamaged
        public readonly ushort NetId;

        // frob:doc docs/reference/hullbreach-net.md#blockdamaged
        public readonly sbyte X;

        // frob:doc docs/reference/hullbreach-net.md#blockdamaged
        public readonly sbyte Y;

        // frob:doc docs/reference/hullbreach-net.md#blockdamaged
        public readonly byte Damage;

        // frob:doc docs/reference/hullbreach-net.md#blockdamaged
        public BlockDamaged(uint sequence, ushort netId, sbyte x, sbyte y, byte damage)
        {
            Sequence = sequence;
            NetId = netId;
            X = x;
            Y = y;
            Damage = damage;
        }

        // frob:doc docs/reference/hullbreach-net.md#blockdamaged
        public void Write(ref ByteWriter w)
        {
            w.WriteU8((byte)MessageKind.BlockDamaged);
            w.WriteU32(Sequence);
            w.WriteU16(NetId);
            w.WriteI8(X);
            w.WriteI8(Y);
            w.WriteU8(Damage);
        }

        // frob:doc docs/reference/hullbreach-net.md#blockdamaged
        public static BlockDamaged Read(ref ByteReader r)
        {
            r.ReadU8();
            uint seq = r.ReadU32();
            ushort netId = r.ReadU16();
            sbyte x = r.ReadI8();
            sbyte y = r.ReadI8();
            byte damage = r.ReadU8();
            return new BlockDamaged(seq, netId, x, y, damage);
        }
    }

    // Server -> client, reliable ordered: a powerup transform landed.
    // frob:doc docs/reference/hullbreach-net.md#powerupapplied
    public readonly struct PowerupApplied
    {
        // frob:doc docs/reference/hullbreach-net.md#powerupapplied
        public readonly uint Sequence;

        // frob:doc docs/reference/hullbreach-net.md#powerupapplied
        public readonly ushort NetId;

        // frob:doc docs/reference/hullbreach-net.md#powerupapplied
        public readonly sbyte X;

        // frob:doc docs/reference/hullbreach-net.md#powerupapplied
        public readonly sbyte Y;

        // frob:doc docs/reference/hullbreach-net.md#powerupapplied
        public readonly byte Variant;

        // frob:doc docs/reference/hullbreach-net.md#powerupapplied
        public readonly ushort Seconds10;

        // frob:doc docs/reference/hullbreach-net.md#powerupapplied
        public PowerupApplied(uint sequence, ushort netId, sbyte x, sbyte y, byte variant, ushort seconds10)
        {
            Sequence = sequence;
            NetId = netId;
            X = x;
            Y = y;
            Variant = variant;
            Seconds10 = seconds10;
        }

        // frob:doc docs/reference/hullbreach-net.md#powerupapplied
        public float Seconds => Seconds10 / 10f;

        // frob:doc docs/reference/hullbreach-net.md#powerupapplied
        public void Write(ref ByteWriter w)
        {
            w.WriteU8((byte)MessageKind.PowerupApplied);
            w.WriteU32(Sequence);
            w.WriteU16(NetId);
            w.WriteI8(X);
            w.WriteI8(Y);
            w.WriteU8(Variant);
            w.WriteU16(Seconds10);
        }

        // frob:doc docs/reference/hullbreach-net.md#powerupapplied
        public static PowerupApplied Read(ref ByteReader r)
        {
            r.ReadU8();
            uint seq = r.ReadU32();
            ushort netId = r.ReadU16();
            sbyte x = r.ReadI8();
            sbyte y = r.ReadI8();
            byte variant = r.ReadU8();
            ushort seconds10 = r.ReadU16();
            return new PowerupApplied(seq, netId, x, y, variant, seconds10);
        }
    }

    // Server -> client, reliable ordered: a temporary gravity well/anti-well
    // (IWorldSink.AddTemporaryGravity) was dropped into the world field.
    // frob:doc docs/reference/hullbreach-net.md#gravitywellspawned
    public readonly struct GravityWellSpawned
    {
        // frob:doc docs/reference/hullbreach-net.md#gravitywellspawned
        public readonly short Px;

        // frob:doc docs/reference/hullbreach-net.md#gravitywellspawned
        public readonly short Py;

        // frob:doc docs/reference/hullbreach-net.md#gravitywellspawned
        public readonly short Mu;

        // frob:doc docs/reference/hullbreach-net.md#gravitywellspawned
        public readonly byte Radius;

        // frob:doc docs/reference/hullbreach-net.md#gravitywellspawned
        public readonly ushort Seconds10;

        // 1/16 of a world Mu unit per Mu16 unit: roughly +-2048 range at
        // 1/16 resolution, covering both gravity wells and anti-wells.
        // frob:doc docs/reference/hullbreach-net.md#gravitywellspawned
        public const float MuScale = 16f;

        // frob:doc docs/reference/hullbreach-net.md#gravitywellspawned
        public GravityWellSpawned(short px, short py, short mu, byte radius, ushort seconds10)
        {
            Px = px;
            Py = py;
            Mu = mu;
            Radius = radius;
            Seconds10 = seconds10;
        }

        // frob:doc docs/reference/hullbreach-net.md#gravitywellspawned
        public static GravityWellSpawned FromFloats(float px, float py, float mu, float radius, float seconds)
        {
            short qmu = (short)Math.Round(Math.Max(short.MinValue, Math.Min(short.MaxValue, mu * MuScale)), MidpointRounding.AwayFromZero);
            byte qradius = (byte)Math.Max(0, Math.Min(255, Math.Round(radius, MidpointRounding.AwayFromZero)));
            ushort qseconds10 = (ushort)Math.Max(0, Math.Min(ushort.MaxValue, Math.Round(seconds * 10f, MidpointRounding.AwayFromZero)));
            return new GravityWellSpawned(Quantization.PackPosition(px), Quantization.PackPosition(py), qmu, qradius, qseconds10);
        }

        // frob:doc docs/reference/hullbreach-net.md#gravitywellspawned
        public float MuFloat => Mu / MuScale;

        // frob:doc docs/reference/hullbreach-net.md#gravitywellspawned
        public float RadiusFloat => Radius;

        // frob:doc docs/reference/hullbreach-net.md#gravitywellspawned
        public float SecondsFloat => Seconds10 / 10f;

        // frob:doc docs/reference/hullbreach-net.md#gravitywellspawned
        public float PxFloat => Quantization.UnpackPosition(Px);

        // frob:doc docs/reference/hullbreach-net.md#gravitywellspawned
        public float PyFloat => Quantization.UnpackPosition(Py);

        // frob:doc docs/reference/hullbreach-net.md#gravitywellspawned
        public void Write(ref ByteWriter w)
        {
            w.WriteU8((byte)MessageKind.GravityWellSpawned);
            w.WriteI16(Px);
            w.WriteI16(Py);
            w.WriteI16(Mu);
            w.WriteU8(Radius);
            w.WriteU16(Seconds10);
        }

        // frob:doc docs/reference/hullbreach-net.md#gravitywellspawned
        public static GravityWellSpawned Read(ref ByteReader r)
        {
            r.ReadU8();
            short px = r.ReadI16();
            short py = r.ReadI16();
            short mu = r.ReadI16();
            byte radius = r.ReadU8();
            ushort seconds10 = r.ReadU16();
            return new GravityWellSpawned(px, py, mu, radius, seconds10);
        }
    }

    // One in-flight projectile as carried by ProjectileState.
    // frob:ticket 01M6WVRTC724W6RQYAA9WCEK5F
    // frob:doc docs/reference/hullbreach-net.md#projectilestate
    public readonly struct ProjectileEntry
    {
        // frob:doc docs/reference/hullbreach-net.md#projectilestate
        public readonly uint Id;

        // frob:doc docs/reference/hullbreach-net.md#projectilestate
        public readonly short Px;

        // frob:doc docs/reference/hullbreach-net.md#projectilestate
        public readonly short Py;

        // frob:doc docs/reference/hullbreach-net.md#projectilestate
        public readonly short Vx;

        // frob:doc docs/reference/hullbreach-net.md#projectilestate
        public readonly short Vy;

        // frob:doc docs/reference/hullbreach-net.md#projectilestate
        public ProjectileEntry(uint id, short px, short py, short vx, short vy)
        {
            Id = id;
            Px = px;
            Py = py;
            Vx = vx;
            Vy = vy;
        }
    }

    // Server -> client, unreliable, every tick: the full set of live projectiles.
    // A projectile absent from the newest message has hit or expired.
    // frob:ticket 01M6WVRTC724W6RQYAA9WCEK5F
    // frob:doc docs/reference/hullbreach-net.md#projectilestate
    public readonly struct ProjectileState
    {
        // Most entries one message carries; the server sends the first MaxEntries and skips the rest.
        // frob:doc docs/reference/hullbreach-net.md#projectilestate
        public const int MaxEntries = 40;

        // Bytes per entry: u32 id plus four i16.
        // frob:doc docs/reference/hullbreach-net.md#projectilestate
        public const int EntryByteSize = 12;

        // frob:doc docs/reference/hullbreach-net.md#projectilestate
        public readonly uint ServerTick;

        // frob:doc docs/reference/hullbreach-net.md#projectilestate
        public readonly ProjectileEntry[] Entries;

        // frob:doc docs/reference/hullbreach-net.md#projectilestate
        public ProjectileState(uint serverTick, ProjectileEntry[] entries)
        {
            ServerTick = serverTick;
            Entries = entries ?? Array.Empty<ProjectileEntry>();
        }

        // frob:doc docs/reference/hullbreach-net.md#projectilestate
        public int ByteSize => 6 + Math.Min(Entries.Length, MaxEntries) * EntryByteSize;

        // Writes at most MaxEntries entries so the count byte always matches the body.
        // frob:doc docs/reference/hullbreach-net.md#projectilestate
        public void Write(ref ByteWriter w)
        {
            int count = Math.Min(Entries.Length, MaxEntries);
            w.WriteU8((byte)MessageKind.ProjectileState);
            w.WriteU32(ServerTick);
            w.WriteU8((byte)count);
            for (int i = 0; i < count; i++)
            {
                var e = Entries[i];
                w.WriteU32(e.Id);
                w.WriteI16(e.Px);
                w.WriteI16(e.Py);
                w.WriteI16(e.Vx);
                w.WriteI16(e.Vy);
            }
        }

        // A count above MaxEntries or a short body fails the reader (INV-001).
        // frob:doc docs/reference/hullbreach-net.md#projectilestate
        public static ProjectileState Read(ref ByteReader r)
        {
            r.ReadU8();
            uint tick = r.ReadU32();
            int entryCount = r.ReadU8();
            if (entryCount > MaxEntries || entryCount * EntryByteSize > r.Remaining)
            {
                r.Fail();
                return new ProjectileState(tick, Array.Empty<ProjectileEntry>());
            }

            var entries = new ProjectileEntry[entryCount];
            for (int i = 0; i < entryCount; i++)
                entries[i] = new ProjectileEntry(r.ReadU32(), r.ReadI16(), r.ReadI16(), r.ReadI16(), r.ReadI16());
            return new ProjectileState(tick, entries);
        }
    }
}
