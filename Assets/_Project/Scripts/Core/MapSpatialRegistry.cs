using System.Collections.Generic;
using UnityEngine;

namespace GameTycoon.Core
{
    public enum MapOccupancyKind
    {
        Highway,
        Connector,
        TownStreet,
        River,
        Bridge,
        Plaza,
        Building
    }

    public static class MapSpatialRegistry
    {
        const float CellSize = 16f;

        struct RectXZ
        {
            public float minX, maxX, minZ, maxZ;

            public RectXZ(float minX, float maxX, float minZ, float maxZ)
            {
                this.minX = minX;
                this.maxX = maxX;
                this.minZ = minZ;
                this.maxZ = maxZ;
            }

            public bool Intersects(RectXZ other) =>
                minX < other.maxX && maxX > other.minX &&
                minZ < other.maxZ && maxZ > other.minZ;
        }

        sealed class Reservation
        {
            public int serial;
            public string id;
            public MapOccupancyKind kind;
            public RectXZ bounds;
            public readonly List<Vector2Int> cells =
                new List<Vector2Int>();
        }

        static readonly Dictionary<Vector2Int, List<Reservation>> Grid =
            new Dictionary<Vector2Int, List<Reservation>>();
        static readonly Dictionary<string, Reservation> Entries =
            new Dictionary<string, Reservation>();
        static int _nextSerial;
        static bool _initialized;

        public static int ReservationCount => Entries.Count;

        public static void Reset()
        {
            Grid.Clear();
            Entries.Clear();
            _nextSerial = 0;
            _initialized = false;
        }

        public static void Initialize()
        {
            if (_initialized) return;
            _initialized = true;
            MapLayoutDefinition layout = MapLayoutData.Current;

            foreach (MapRoutePath road in
                     MapLayoutData.BuildRoadPaths(layout))
                RegisterPath(road, layout.safeMargin);
            foreach (MapRoutePath river in
                     MapLayoutData.BuildRiverPaths(layout))
                RegisterPath(river, layout.safeMargin);
            foreach (MapBridgeDefinition bridge in
                     MapLayoutData.BuildBridges(layout))
                RegisterRect(bridge.id, MapOccupancyKind.Bridge,
                    bridge.center.x, bridge.center.y,
                    bridge.width * 0.5f, bridge.length * 0.5f,
                    layout.safeMargin);
            foreach (MapRegionDefinition region in layout.regions)
                RegisterRect("plaza-" + region.id,
                    MapOccupancyKind.Plaza, region.cityX, region.cityZ,
                    layout.plazaHalf, layout.plazaHalf,
                    layout.safeMargin);
        }

        public static bool CanPlaceBuilding(Vector3 center,
                                            Vector2 footprint,
                                            float safeMargin,
                                            string ignoreId = null)
        {
            Initialize();
            RectXZ bounds = FootprintBounds(center, footprint, safeMargin);
            return FindConflict(bounds, ignoreId) == null;
        }

        public static bool TryRegisterCityBuilding(string id, Vector3 center,
                                                   Vector2 footprint,
                                                   float safeMargin)
        {
            Initialize();
            Remove(id);
            RectXZ bounds = FootprintBounds(center, footprint, safeMargin);
            if (FindConflict(bounds, null) != null) return false;
            Add(id, MapOccupancyKind.Building, bounds);
            return true;
        }

        public static string RegisterGameplayBuilding(string id,
                                                      Vector3 center,
                                                      Vector2 footprint,
                                                      float safeMargin)
        {
            Initialize();
            Remove(id);
            RectXZ bounds = FootprintBounds(center, footprint, safeMargin);
            Reservation conflict = FindConflict(bounds, null);
            Add(id, MapOccupancyKind.Building, bounds);
            return conflict != null ? conflict.id : null;
        }

        public static void RemoveGameplayBuilding(string id) => Remove(id);

        public static void ClearGameplayBuildings()
        {
            var ids = new List<string>();
            foreach (string id in Entries.Keys)
                if (id.StartsWith("gameplay-building-"))
                    ids.Add(id);
            foreach (string id in ids) Remove(id);
        }

        static void RegisterPath(MapRoutePath path, float safeMargin)
        {
            float expand = path.width * 0.5f + safeMargin;
            for (int i = 1; i < path.points.Count; i++)
            {
                Vector2 a = path.points[i - 1];
                Vector2 b = path.points[i];
                RegisterRect(path.id + "-" + i, path.kind,
                    (a.x + b.x) * 0.5f, (a.y + b.y) * 0.5f,
                    Mathf.Abs(a.x - b.x) * 0.5f + expand,
                    Mathf.Abs(a.y - b.y) * 0.5f + expand, 0f);
            }
        }

        static RectXZ FootprintBounds(Vector3 center, Vector2 footprint,
                                      float margin) =>
            new RectXZ(center.x - footprint.x * 0.5f - margin,
                       center.x + footprint.x * 0.5f + margin,
                       center.z - footprint.y * 0.5f - margin,
                       center.z + footprint.y * 0.5f + margin);

        static void RegisterRect(string id, MapOccupancyKind kind,
                                 float centerX, float centerZ,
                                 float halfX, float halfZ, float margin)
        {
            RectXZ bounds = new RectXZ(
                centerX - halfX - margin, centerX + halfX + margin,
                centerZ - halfZ - margin, centerZ + halfZ + margin);
            Add(id, kind, bounds);
        }

        static Reservation FindConflict(RectXZ bounds, string ignoreId)
        {
            var checkedEntries = new HashSet<int>();
            int minX = Cell(bounds.minX), maxX = Cell(bounds.maxX);
            int minZ = Cell(bounds.minZ), maxZ = Cell(bounds.maxZ);
            for (int x = minX; x <= maxX; x++)
            for (int z = minZ; z <= maxZ; z++)
            {
                if (!Grid.TryGetValue(new Vector2Int(x, z),
                                      out List<Reservation> bucket))
                    continue;
                foreach (Reservation entry in bucket)
                {
                    if (entry.id == ignoreId ||
                        !checkedEntries.Add(entry.serial))
                        continue;
                    if (bounds.Intersects(entry.bounds)) return entry;
                }
            }
            return null;
        }

        static void Add(string id, MapOccupancyKind kind, RectXZ bounds)
        {
            var entry = new Reservation
            {
                serial = ++_nextSerial,
                id = id,
                kind = kind,
                bounds = bounds
            };
            int minX = Cell(bounds.minX), maxX = Cell(bounds.maxX);
            int minZ = Cell(bounds.minZ), maxZ = Cell(bounds.maxZ);
            for (int x = minX; x <= maxX; x++)
            for (int z = minZ; z <= maxZ; z++)
            {
                var cell = new Vector2Int(x, z);
                if (!Grid.TryGetValue(cell, out List<Reservation> bucket))
                {
                    bucket = new List<Reservation>();
                    Grid.Add(cell, bucket);
                }
                bucket.Add(entry);
                entry.cells.Add(cell);
            }
            Entries[id] = entry;
        }

        static void Remove(string id)
        {
            if (string.IsNullOrEmpty(id) ||
                !Entries.TryGetValue(id, out Reservation entry))
                return;
            Entries.Remove(id);
            foreach (Vector2Int cell in entry.cells)
            {
                if (!Grid.TryGetValue(cell, out List<Reservation> bucket))
                    continue;
                bucket.Remove(entry);
                if (bucket.Count == 0) Grid.Remove(cell);
            }
        }

        static int Cell(float coordinate) =>
            Mathf.FloorToInt(coordinate / CellSize);
    }
}
