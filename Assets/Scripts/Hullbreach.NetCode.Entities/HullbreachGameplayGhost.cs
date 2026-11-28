using Unity.Entities;
using Unity.Mathematics;
using Unity.NetCode;

namespace Hullbreach.NetCode.Entities
{
    public enum HullbreachGhostKind : byte
    {
        Ship = 1,
        Projectile = 2,
        Asteroid = 3,
    }

    /// <summary>Interpolated server-authoritative motion replicated by the ghost snapshot stream.</summary>
    [GhostComponent(PrefabType = GhostPrefabType.All)]
    public struct HullbreachGhostPose : IComponentData
    {
        [GhostField] public byte Kind;
        [GhostField] public ushort NetId;
        [GhostField] public uint SimulationId;

        // The server simulation's tick count when this pose was written; the client clock for storm and pickups.
        [GhostField] public uint SimTick;

        // ShipSkins id of the ship's owner (0 = default look); ships only.
        [GhostField] public byte Skin;

        [GhostField(Quantization = 1000, Smoothing = SmoothingAction.InterpolateAndExtrapolate)]
        public float2 Position;

        [GhostField(Quantization = 1000, Smoothing = SmoothingAction.Interpolate)]
        public float Rotation;

        [GhostField(Quantization = 1000)] public float2 Velocity;
        [GhostField(Quantization = 1000)] public float AngularVelocity;
        [GhostField(Quantization = 1000)] public float Radius;
        [GhostField(Quantization = 1000)] public float2 MuzzleOrigin;
        [GhostField(Quantization = 1000)] public float2 MuzzleDirection;
        [GhostField] public uint SpawnTick;
        [GhostField] public uint DestroyedTick;
        [GhostField] public bool IsCharged;
        [GhostField(Quantization = 100)] public float ChargeFraction;
        [GhostField(Quantization = 100)] public float2 ExhaustThrottle;
    }

    /// <summary>Singleton baked from the gameplay SubScene so both worlds know the ghost prefab.</summary>
    public struct HullbreachGhostPrefab : IComponentData
    {
        public Entity Value;
    }

}
