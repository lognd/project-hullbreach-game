using NUnit.Framework;
using Unity.Mathematics;
using Hullbreach.Core;
using Hullbreach.World;

namespace Hullbreach.Net.Tests
{
    public class MultiplayerGameplayTests
    {
        static ShipSnapshot Ship(params SnapshotBlock[] blocks)
            => new ShipSnapshot(0, 0, blocks, 0, 0, 0, 0, 0, 0);

        static SnapshotBlock Core()
            => new SnapshotBlock(0, 0, BlockTypes.Core, 0, 0);

        [Test]
        public void Building_IsServerAuthorized_AndReplicatesTopology()
        {
            var outbox = new ServerOutbox();
            var server = new ServerSimulation(outbox);
            var replica = new ClientReplica();
            const int peer = 11;

            server.Join(peer, Ship(Core()));
            ApplyOutbox(outbox, replica);
            outbox.Clear();

            Assert.IsFalse(server.TryPlaceBlock(peer, 0, 1, BlockTypes.Hull, 0),
                "flight mode must reject build commands");

            server.SetInput(peer, new InputMessage(peer, 1, 0, 0, InputMessage.BuildModeBit));
            Assert.IsTrue(server.TryPlaceBlock(peer, 0, 1, BlockTypes.Hull, 0));
            ApplyOutbox(outbox, replica);
            outbox.Clear();

            Assert.IsTrue(server.Ships[peer].Grid.Contains(BlockKey.Pack(0, 1)));
            Assert.IsTrue(replica.Ships[peer].Grid.Contains(BlockKey.Pack(0, 1)),
                "the reliable block event must update the remote topology");

            Assert.IsTrue(server.TryRemoveBlock(peer, 0, 1));
            ApplyOutbox(outbox, replica);
            Assert.IsFalse(server.Ships[peer].Grid.Contains(BlockKey.Pack(0, 1)));
            Assert.IsFalse(replica.Ships[peer].Grid.Contains(BlockKey.Pack(0, 1)));
            Assert.IsTrue(server.Ships[peer].Grid.Contains(BlockKey.Pack(0, 0)),
                "the core cannot be removed by a build command");
        }

        [TestCase(false)]
        [TestCase(true)]
        public void Ships_CollideOnServer_AndTakeContactDamage(bool targetBuilding)
        {
            var outbox = new ServerOutbox();
            var server = new ServerSimulation(outbox) { TickRate = 50f, RequireReady = true };
            server.Join(1, Ship(Core()));
            server.Join(2, Ship(Core()));
            Assert.IsTrue(server.SetReady(1, true));
            Assert.IsTrue(server.SetReady(2, true));

            var a = server.Ships[1];
            var b = server.Ships[2];
            a.Position = new float2(0f, 0f);
            b.Position = new float2(0.8f, 0f);
            a.Velocity = new float2(5f, 0f);
            b.Velocity = new float2(-5f, 0f);
            server.SetInput(1, InputMessage.FromFloats(1, 1, 0f, 0f, false));
            server.SetInput(2, new InputMessage(2, 1, 0, 0,
                targetBuilding ? InputMessage.BuildModeBit : (byte)0));

            server.Tick();

            Assert.Less(a.Velocity.x, 0f, "the left ship should rebound from the impact");
            Assert.Greater(b.Velocity.x, 0f, "the right ship should rebound from the impact");
            Assert.GreaterOrEqual(math.distance(a.Position, b.Position), 0.99f,
                "the authority must separate overlapping block hulls");
            Assert.IsTrue(a.Grid.TryGet(BlockKey.Pack(0, 0), out var blockA));
            Assert.IsTrue(b.Grid.TryGet(BlockKey.Pack(0, 0), out var blockB));
            Assert.Greater(blockA.Damage, 0);
            Assert.Greater(blockB.Damage, 0);
        }

        [Test]
        public void FirstFireAfterGrace_SpawnsOwnedProjectileForGhostReplication()
        {
            var server = new ServerSimulation(new ServerOutbox())
            {
                TickRate = 50f,
                RequireReady = true,
                ShotGraceSeconds = 0.03125f,
                EmitPoseMessages = false,
            };
            server.Join(1, Ship(Core(), new SnapshotBlock(0, 1, BlockTypes.Cannon, 0, 0)));
            server.Join(2, Ship(Core()));
            Assert.IsTrue(server.SetReady(1, true));
            Assert.IsTrue(server.SetReady(2, true));
            server.Ships[2].Position = new float2(10f, 0f);

            server.SetInput(1, InputMessage.FromFloats(1, 1, 0f, 0f, true));
            server.Tick();
            Assert.IsEmpty(server.Projectiles, "the grace period suppresses weapons");

            server.SetInput(1, InputMessage.FromFloats(1, 2, 0f, 0f, true));
            server.Tick();
            var projectiles = server.Projectiles;
            Assert.AreEqual(1, projectiles.Count);
            Assert.AreEqual(1, projectiles[0].OwnerPeer);
            Assert.Greater(projectiles[0].Radius, 0f);
        }

        [Test]
        public void CannonProjectile_IgnoresOwner_AndDamagesOtherShip()
        {
            var outbox = new ServerOutbox();
            var server = new ServerSimulation(outbox) { TickRate = 50f };
            server.Join(1, Ship(
                Core(),
                new SnapshotBlock(0, 1, BlockTypes.Cannon, 0, 0)));
            server.Join(2, Ship(Core()));

            var shooter = server.Ships[1];
            var target = server.Ships[2];
            shooter.Position = float2.zero;
            target.Position = new float2(0f, 4f);
            server.SetInput(1, InputMessage.FromFloats(1, 1, 0f, 0f, true));
            server.SetInput(2, InputMessage.FromFloats(2, 1, 0f, 0f, false));

            for (int i = 0; i < 12; i++) server.Tick();

            Assert.IsTrue(shooter.Grid.TryGet(BlockKey.Pack(0, 0), out var shooterCore));
            Assert.AreEqual(0, shooterCore.Damage, "a projectile must not hit its owner");
            Assert.IsTrue(target.Grid.TryGet(BlockKey.Pack(0, 0), out var targetCore));
            Assert.Greater(targetCore.Damage, 0, "the server should apply projectile damage to the target");
        }

        [Test]
        public void CannonProjectile_HitPushesTargetShip()
        {
            var server = new ServerSimulation(new ServerOutbox()) { TickRate = 50f };
            server.Join(1, Ship(
                Core(),
                new SnapshotBlock(0, 1, BlockTypes.Cannon, 0, 0)));
            server.Join(2, Ship(Core()));

            server.Ships[1].Position = float2.zero;
            server.Ships[2].Position = new float2(0f, 4f);
            server.SetInput(1, InputMessage.FromFloats(1, 1, 0f, 0f, true));
            server.SetInput(2, InputMessage.FromFloats(2, 1, 0f, 0f, false));

            for (int i = 0; i < 12; i++) server.Tick();

            // The target has no thrusters, so any velocity came from the hit impulse.
            Assert.Greater(math.length(server.Ships[2].Velocity), 0f, "a hit must transfer the shot impulse to the ship");
        }

        [Test]
        public void CannonProjectile_NearPlanetoid_CurvesTowardIt()
        {
            var server = new ServerSimulation(new ServerOutbox()) { TickRate = 50f };
            server.Join(1, Ship(
                Core(),
                new SnapshotBlock(0, 1, BlockTypes.Cannon, 0, 0)));
            server.Gravity.Add(new GravityBody(new float2(15f, 6f), 400f, 2f, 0.2f));
            server.Ships[1].Position = float2.zero;
            server.SetInput(1, InputMessage.FromFloats(1, 1, 0f, 0f, true));

            for (int i = 0; i < 6; i++) server.Tick();

            Assert.Greater(server.Projectiles.Count, 0, "the cannon should have fired");
            // A shot fired straight up has no sideways velocity without gravity.
            Assert.Greater(server.Projectiles[0].Velocity.x, 0.01f, "the shot should bend toward the planetoid");
        }

        [TestCase((byte)1, 1f)]
        [TestCase((byte)2, -1f)]
        public void GravityGunShot_CreatesWellAtImpact_ThatPullsOrPushesAndExpires(byte variant, float expectedSign)
        {
            var server = new ServerSimulation(new ServerOutbox()) { TickRate = 50f };
            server.Join(1, Ship(
                Core(),
                new SnapshotBlock(0, 1, BlockTypes.Cannon, BlockVariants.With(0, variant), 0)));
            server.Join(2, Ship(Core()));
            server.Ships[1].Position = float2.zero;
            server.Ships[2].Position = new float2(0f, 4f);
            server.SetInput(1, InputMessage.FromFloats(1, 1, 0f, 0f, true));
            server.SetInput(2, InputMessage.FromFloats(2, 1, 0f, 0f, false));

            Assert.AreEqual(0, server.Gravity.Count);
            for (int i = 0; i < 12; i++) server.Tick();
            server.SetInput(1, InputMessage.FromFloats(1, 2, 0f, 0f, false));

            Assert.GreaterOrEqual(server.Gravity.Count, 1, "the hit should leave a well behind");
            float2 pull = server.Gravity.AccelerationAt(new float2(6f, 4f));
            Assert.AreEqual(expectedSign, math.sign(-pull.x), "gun variant sets pull or push direction");

            for (int i = 0; i < 600; i++) server.Tick();
            Assert.AreEqual(0, server.Gravity.Count, "the well must expire after its lifetime");
        }

        [Test]
        public void ProjectileHit_LeavesBothPlayersReplicasAgreeingWithServer()
        {
            var outbox = new ServerOutbox();
            var server = new ServerSimulation(outbox) { TickRate = 50f };
            var replicaOne = new ClientReplica();
            var replicaTwo = new ClientReplica();
            server.Join(1, Ship(
                Core(),
                new SnapshotBlock(0, 1, BlockTypes.Cannon, 0, 0)));
            server.Join(2, Ship(Core()));
            server.Ships[1].Position = float2.zero;
            server.Ships[2].Position = new float2(0f, 4f);
            server.SetInput(1, InputMessage.FromFloats(1, 1, 0f, 0f, true));
            server.SetInput(2, InputMessage.FromFloats(2, 1, 0f, 0f, false));

            for (int i = 0; i < 12; i++) server.Tick();
            ApplyOutbox(outbox, replicaOne);
            ApplyOutbox(outbox, replicaTwo);

            int key = BlockKey.Pack(0, 0);
            Assert.IsTrue(server.Ships[2].Grid.TryGet(key, out var authoritative));
            Assert.Greater(authoritative.Damage, 0, "the shot must have landed");
            Assert.IsTrue(replicaOne.Ships[2].Grid.TryGet(key, out var seenByOne));
            Assert.IsTrue(replicaTwo.Ships[2].Grid.TryGet(key, out var seenByTwo));
            Assert.AreEqual(authoritative.Damage, seenByOne.Damage, "player one must see the server's damage");
            Assert.AreEqual(authoritative.Damage, seenByTwo.Damage, "player two must see the server's damage");
        }

        static void ApplyOutbox(ServerOutbox outbox, ClientReplica replica)
        {
            foreach (var entry in outbox.Entries)
                replica.ApplyReceived(entry.Bytes, entry.Bytes.Length);
        }
    }
}
