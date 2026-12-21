using System.Collections.Generic;
using Colossal.Mathematics;
using Game;
using Game.Common;
using Game.Net;
using Game.Prefabs;
using Unity.Entities;
using Unity.Mathematics;

namespace MedianGrassReplacement.Systems
{
    // The "Default parking bay markings" choice. Values are stored by name so the setting file does not
    // depend on the order of ParkingBayStyle.
    internal static class DefaultParkingBayPolicy
    {
        internal const string None = "None";
        internal static readonly string[] Names = { None, "BoundaryAndTs", "TsOnly", "CurbDividers", "FullDepthTs", "DividersOnly" };

        internal static string Normalize(string value)
        {
            foreach (var name in Names) if (name == value) return name;
            return None;
        }

        // MGRParkingSides mode for the choice: 0 = none, otherwise 2 + ParkingBayStyle (the same
        // numbers the parking tools store: 2 boundary/T, 3 T only, 4 dividers to curb, 5 full-depth T, 6 dividers only).
        internal static byte Mode(string value)
        {
            string name = Normalize(value);
            for (int i = 1; i < Names.Length; i++) if (Names[i] == name) return (byte)(2 + (i - 1));
            return 0;
        }

        internal static string Label(string value)
        {
            switch (Normalize(value))
            {
                case "BoundaryAndTs": return "Parking: boundary and T-marks";
                case "TsOnly": return "Parking: T-marks";
                case "CurbDividers": return "Parking: dividers to curb";
                case "FullDepthTs": return "Full-depth T parking bays";
                case "DividersOnly": return "Parking dividers only";
                default: return "None";
            }
        }
    }

    // Applies the chosen default parking bay markings to roads the player builds. Existing roads, and roads
    // loaded from a save, are never touched. A side only gets the markings when it has real parking lanes.
    public partial class DefaultParkingBaySystem : GameSystemBase
    {
        private const int Tries = 8;
        private EntityQuery _created;
        private readonly Dictionary<Entity, int> _pending = new Dictionary<Entity, int>();
        private readonly List<Entity> _work = new List<Entity>();

        protected override void OnCreate()
        {
            base.OnCreate();
            _created = GetEntityQuery(new EntityQueryDesc
            {
                All = new[] { ComponentType.ReadOnly<Road>(), ComponentType.ReadOnly<Edge>(), ComponentType.ReadOnly<Created>() },
                None = new[] { ComponentType.ReadOnly<Game.Tools.Temp>(), ComponentType.ReadOnly<Deleted>(), ComponentType.ReadOnly<Owner>() }
            });
            RequireForUpdate(_created);
        }

        protected override void OnGamePreload(Colossal.Serialization.Entities.Purpose purpose, GameMode mode)
        {
            base.OnGamePreload(purpose, mode);
            _pending.Clear();
        }

        protected override void OnUpdate()
        {
            var settings = Mod.Settings;
            if (settings == null || Mod.Saving) return;
            byte mode = DefaultParkingBayPolicy.Mode(settings.DefaultParkingBayStyle);
            if (mode == 0) { _pending.Clear(); return; }

            using (var created = _created.ToEntityArray(Unity.Collections.Allocator.Temp))
                foreach (var road in created)
                    if (!_pending.ContainsKey(road)) _pending[road] = Tries;

            _work.Clear();
            _work.AddRange(_pending.Keys);
            foreach (var road in _work)
            {
                if (!Live(road) || EntityManager.HasComponent<MGRParkingSides>(road) || EntityManager.HasComponent<MGRParkingUpgrade>(road))
                { _pending.Remove(road); continue; }
                bool left = HasParking(road, true), right = HasParking(road, false);
                if (left || right)
                {
                    Apply(road, left ? mode : (byte)0, right ? mode : (byte)0);
                    _pending.Remove(road);
                }
                else if (--_pending[road] <= 0) _pending.Remove(road);
            }
        }

        private bool Live(Entity road)
            => EntityManager.Exists(road) && !EntityManager.HasComponent<Deleted>(road) && !EntityManager.HasComponent<Game.Tools.Temp>(road)
               && EntityManager.HasComponent<Road>(road) && EntityManager.HasComponent<Curve>(road) && EntityManager.HasBuffer<Game.Net.SubLane>(road);

        // Same test the parking tools use to decide a side can take bays.
        private bool HasParking(Entity road, bool left)
        {
            foreach (var entry in EntityManager.GetBuffer<Game.Net.SubLane>(road, true))
            {
                var lane = entry.m_SubLane;
                if (!EntityManager.HasComponent<Game.Net.ParkingLane>(lane) || !EntityManager.HasComponent<Curve>(lane)) continue;
                var flags = EntityManager.GetComponentData<Game.Net.ParkingLane>(lane).m_Flags;
                if ((flags & (ParkingLaneFlags.ParkingDisabled | ParkingLaneFlags.VirtualLane | ParkingLaneFlags.SpecialVehicles)) != 0) continue;
                if (RoadSideUpgrades.IsLeft(EntityManager, road, MathUtils.Position(EntityManager.GetComponentData<Curve>(lane).m_Bezier, .5f)) == left) return true;
            }
            return false;
        }

        private void Apply(Entity road, byte left, byte right)
        {
            EntityManager.AddComponent<MGRParkingSides>(road);
            EntityManager.SetComponentData(road, new MGRParkingSides { Left = left, Right = right });
            EntityManager.AddComponent<MGRParkingUpgrade>(road);
            EntityManager.SetComponentData(road, new MGRParkingUpgrade { Marked = true });
            FixedParkingSystem.QueueRoad(World, road);
            CurbLineEmissionSystem.QueueRoad(road);
            SegmentUpgradePolicy.QueuePaint(EntityManager, road);
        }
    }
}
