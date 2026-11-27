using System.Collections.Generic;
using Hullbreach.Core;
using Hullbreach.Game;
using Hullbreach.Net;
using Hullbreach.Ship;
using UnityEngine;

namespace Hullbreach.NetCode.Entities
{
    /// <summary>
    /// Online counterpart of what ShipController and the projectile spawner do offline: turns the replica's applied
    /// events (BlockDamaged / BlockDestroyed / BlockPlaced / PowerupApplied) and newly seen projectiles into
    /// <see cref="FeelFx"/> impacts, muzzle flashes and shake, and shows the planet-impact warning and assist
    /// indicator for the local replicated ship. Created once at start-up; idle outside an online match.
    /// </summary>
    public sealed class HullbreachOnlineFeel : MonoBehaviour
    {
        readonly Dictionary<(ushort, int), byte> _damage = new Dictionary<(ushort, int), byte>();
        readonly HashSet<uint> _seenProjectiles = new HashSet<uint>();
        readonly List<uint> _scratch = new List<uint>();
        bool _hud;
        float _nextCoreHitNotice;

        // Diagnostics for Play Mode checks: how many events and shots were turned into effects.
        public static int EventsHandled, ImpactsFired, MuzzlesFired;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Create()
        {
            var go = new GameObject("OnlineFeel");
            DontDestroyOnLoad(go);
            go.AddComponent<HullbreachOnlineFeel>();
        }

        static ShipBody LocalShip()
        {
            var replica = HullbreachNetCodeClient.Replica;
            return replica != null && replica.Ships.TryGetValue(HullbreachNetCodeClient.LocalNetworkId, out ShipBody ship) ? ship : null;
        }

        void Update()
        {
            var replica = HullbreachNetCodeClient.Replica;
            if (replica == null || !HullbreachNetworkGameplayController.Active || !HullbreachNetCodeClient.IsConnected)
            {
                _damage.Clear(); _seenProjectiles.Clear(); _hud = false; _nextCoreHitNotice = 0f;
                return;
            }

            if (!_hud)
            {
                _hud = true;
                FlightHudView.Ensure(
                    () => HullbreachNetworkGameplayController.IsBuildMode ? null : LocalShip(),
                    () => !HullbreachNetworkGameplayController.IsBuildMode && !Input.GetKey(KeyCode.LeftShift),
                    () => HullbreachNetCodeClient.LocalChargeFraction);
            }

            ushort local = HullbreachNetCodeClient.LocalNetworkId;
            while (replica.TryDequeueEvent(out ReplicaEvent evt))
            {
                Vector2 pos = new Vector2(evt.WorldPosition.x, evt.WorldPosition.y);
                Vector2 dir = Vector2.up;
                if (replica.Ships.TryGetValue(evt.NetId, out ShipBody owner))
                {
                    Vector2 away = pos - new Vector2(owner.Position.x, owner.Position.y);
                    if (away.sqrMagnitude > 0.01f) dir = away;
                }
                bool mine = evt.NetId == local;
                EventsHandled++;
                switch (evt.Kind)
                {
                    case ReplicaEventKind.BlockDamaged:
                        ImpactsFired++;
                        if (IsCore(replica, evt) && Time.unscaledTime >= _nextCoreHitNotice)
                        {
                            _nextCoreHitNotice = Time.unscaledTime + 0.6f;
                            HullbreachMatchHudView.Feed.Push(mine ? "YOUR CORE HIT" : "ENEMY CORE HIT", mine ? Hullbreach.Hud.HudColor.WarningCriticalRed : Hullbreach.Hud.HudColor.ReverseGreen, Time.unscaledTime);
                        }
                        FeelFx.Impact(pos, -dir, DamageDealt(replica, evt), mine);
                        break;
                    case ReplicaEventKind.BlockDestroyed:
                        // Before the match a destroyed block is the builder or a starter-ship swap taking blocks off, not damage.
                        if (!HullbreachNetworkGameplayController.MatchRunning) break;
                        HullbreachMatchHudView.Feed.Push(mine ? "You lost a block" : "Enemy block destroyed", mine ? Hullbreach.Hud.HudColor.WarningStrainYellow : Hullbreach.Hud.HudColor.SteerWhite, Time.unscaledTime);
                        FeelFx.Impact(pos, -dir, 90f, mine);
                        break;
                    case ReplicaEventKind.BlockPlaced:
                        if (mine) HullbreachTrialProbe.BlocksPlaced++;
                        FeelFx.PlayClick();
                        break;
                    case ReplicaEventKind.PowerupApplied:
                        FeelFx.PlayClick();
                        break;
                }
            }

            // Remember every block's damage so the next BlockDamaged can say how much it was.
            foreach (var shipPair in replica.Ships)
                foreach (var block in shipPair.Value.Grid.All)
                    _damage[(shipPair.Key, block.Key)] = block.Value.Damage;

            var projectiles = HullbreachNetCodeClient.Projectiles;
            if (projectiles == null) return;
            foreach (var pair in projectiles)
            {
                if (!_seenProjectiles.Add(pair.Key)) continue;
                var v = pair.Value;
                if (!v.RecentlySpawned) continue;
                MuzzlesFired++;
                if (v.OwnerNetId == local) HullbreachTrialProbe.ShotsFired++;
                FeelFx.Muzzle(new Vector2(v.MuzzleOrigin.x, v.MuzzleOrigin.y),
                    new Vector2(v.MuzzleDirection.x, v.MuzzleDirection.y));
            }
            if (_seenProjectiles.Count > 256)
            {
                _scratch.Clear();
                foreach (uint id in _seenProjectiles) if (!projectiles.ContainsKey(id)) _scratch.Add(id);
                foreach (uint id in _scratch) _seenProjectiles.Remove(id);
            }
        }

        static bool IsCore(ClientReplica replica, ReplicaEvent evt) =>
            replica.Ships.TryGetValue(evt.NetId, out ShipBody ship) && ship.Grid.TryGet(BlockKey.Pack(evt.X, evt.Y), out Block block) && block.TypeId == BlockTypes.Core;

        float DamageDealt(ClientReplica replica, ReplicaEvent evt)
        {
            if (!replica.Ships.TryGetValue(evt.NetId, out ShipBody ship)) return 25f;
            int key = BlockKey.Pack(evt.X, evt.Y);
            if (!ship.Grid.TryGet(key, out Block block)) return 25f;
            return _damage.TryGetValue((evt.NetId, key), out byte before) && block.Damage > before ? block.Damage - before : 25f;
        }
    }
}
