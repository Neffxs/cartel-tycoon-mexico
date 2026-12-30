using System;
using System.Collections.Generic;
using UnityEngine;

namespace GameTycoon.Core
{
    [Serializable]
    public sealed class MapLayoutDefinition
    {
        public int version;
        public float worldHalf;
        public float safeMargin;
        public float bridgeLength;
        public float plazaHalf;
        public float buildingHalfWidth;
        public float buildingHalfDepth;
        public float cityStreetHalfSpan;
        public float cityStreetWidth;
        public float[] houseOffsets;
        public MapRegionDefinition[] regions;
        public MapCurveDefinition[] highways;
        public MapCurveDefinition[] rivers;
    }

    [Serializable]
    public sealed class MapRegionDefinition
    {
        public string id;
        public string name;
        public string label;
        public float centerX;
        public float centerZ;
        public float halfX;
        public float halfZ;
        public float cityX;
        public float cityZ;
        public int cityXSide;
    }

    [Serializable]
    public sealed class MapCurveDefinition
    {
        public string id;
        public string axis;
        public float offset;
        public float amplitude;
        public float frequency;
        public float phase;
        public float width;
    }

    public sealed class MapRoutePath
    {
        public readonly string id;
        public readonly MapOccupancyKind kind;
        public readonly float width;
        public readonly List<Vector2> points;

        public MapRoutePath(string id, MapOccupancyKind kind, float width,
                            List<Vector2> points)
        {
            this.id = id;
            this.kind = kind;
            this.width = width;
            this.points = points;
        }
    }

    public static class MapLayoutData
    {
        static MapLayoutDefinition _current;

        public static MapLayoutDefinition Current
        {
            get
            {
                if (_current != null) return _current;
                TextAsset source = Resources.Load<TextAsset>("MapLayout");
                if (source == null)
                    throw new InvalidOperationException(
                        "Missing Assets/_Project/Resources/MapLayout.json");
                _current = JsonUtility.FromJson<MapLayoutDefinition>(
                    source.text);
                Validate(_current);
                return _current;
            }
        }

        public static float Evaluate(MapCurveDefinition curve, float value)
        {
            if (curve == null)
                throw new ArgumentNullException(nameof(curve));
            return curve.offset + curve.amplitude *
                Mathf.Sin(value * curve.frequency + curve.phase);
        }

        public static MapCurveDefinition Highway(string id)
        {
            MapCurveDefinition curve = FindCurve(Current.highways, id);
            if (curve == null)
                throw new InvalidOperationException(
                    "MapLayout highway not found: " + id);
            return curve;
        }

        public static MapCurveDefinition River(string id)
        {
            MapCurveDefinition curve = FindCurve(Current.rivers, id);
            if (curve == null)
                throw new InvalidOperationException(
                    "MapLayout river not found: " + id);
            return curve;
        }

        public static float HighwayX(float z) =>
            Evaluate(Highway("north-south"), z);

        public static float HighwayNorthZ(float x) =>
            Evaluate(Highway("east-west-north"), x);

        public static float HighwaySouthZ(float x) =>
            Evaluate(Highway("east-west-south"), x);

        public static float RiverNorthZ(float x) =>
            Evaluate(River("rio-norte"), x);

        public static float RiverSouthZ(float x) =>
            Evaluate(River("rio-sur"), x);

        public static List<MapRoutePath> BuildRoadPaths(
            MapLayoutDefinition layout)
        {
            var paths = new List<MapRoutePath>();
            foreach (MapCurveDefinition curve in layout.highways)
            {
                paths.Add(new MapRoutePath(
                    curve.id, MapOccupancyKind.Highway, curve.width,
                    SampleCurve(curve, -layout.worldHalf,
                        layout.worldHalf, 12f)));
            }

            foreach (MapRegionDefinition region in layout.regions)
            {
                float x = region.cityX, z = region.cityZ;
                float span = layout.cityStreetHalfSpan;
                Vector2 start;
                Vector2 end;

                if (region.id == "paso" || region.id == "rio")
                {
                    start = new Vector2(x - span, z);
                    end = new Vector2(HighwayX(z), z);
                }
                else if (region.id == "frontera" ||
                         region.id == "mesa")
                {
                    start = new Vector2(x, z - span);
                    end = new Vector2(x, HighwayNorthZ(x));
                }
                else if (region.id == "bahia" ||
                         region.id == "canon")
                {
                    start = new Vector2(x, z + span);
                    end = new Vector2(x, HighwaySouthZ(x));
                }
                else if (region.id == "costa" ||
                         region.id == "valle")
                {
                    start = new Vector2(x, z + span);
                    end = new Vector2(x, HighwayNorthZ(x));
                }
                else
                {
                    start = new Vector2(x, z - span);
                    end = new Vector2(x, HighwaySouthZ(x));
                }

                paths.Add(new MapRoutePath(
                    "connector-" + region.id, MapOccupancyKind.Connector,
                    7.2f, new List<Vector2> { start, end }));
                AddTownStreetPaths(paths, region, layout);
            }
            return paths;
        }

        public static List<MapRoutePath> BuildRiverPaths(
            MapLayoutDefinition layout)
        {
            var paths = new List<MapRoutePath>();
            foreach (MapCurveDefinition curve in layout.rivers)
                paths.Add(new MapRoutePath(
                    curve.id, MapOccupancyKind.River, curve.width,
                    SampleCurve(curve, -layout.worldHalf,
                        layout.worldHalf, 12f)));
            return paths;
        }

        public static List<MapBridgeDefinition> BuildBridges(
            MapLayoutDefinition layout)
        {
            var bridges = new List<MapBridgeDefinition>();
            MapCurveDefinition northSouth = Highway("north-south");
            foreach (MapCurveDefinition river in layout.rivers)
            {
                float x = 0f;
                float z = 0f;
                for (int i = 0; i < 16; i++)
                {
                    z = Evaluate(river, x);
                    x = Evaluate(northSouth, z);
                }
                bridges.Add(new MapBridgeDefinition(
                    "bridge-" + river.id + "-main",
                    new Vector2(x, z), northSouth.width + 1.1f,
                    layout.bridgeLength));
            }

            foreach (MapRegionDefinition region in layout.regions)
            {
                bool north = region.id == "frontera" ||
                             region.id == "mesa";
                bool south = region.id == "bahia" ||
                             region.id == "canon";
                if (!north && !south) continue;
                float riverZ = Evaluate(
                    River(north ? "rio-norte" : "rio-sur"),
                    region.cityX);
                float highwayZ = north
                    ? HighwayNorthZ(region.cityX)
                    : HighwaySouthZ(region.cityX);
                float cityEdgeZ = region.cityZ +
                    (north ? -layout.cityStreetHalfSpan
                           : layout.cityStreetHalfSpan);
                if (riverZ < Mathf.Min(cityEdgeZ, highwayZ) ||
                    riverZ > Mathf.Max(cityEdgeZ, highwayZ))
                    continue;
                bridges.Add(new MapBridgeDefinition(
                    "bridge-" + region.id,
                    new Vector2(region.cityX, riverZ), 8.3f,
                    layout.bridgeLength));
            }
            return bridges;
        }

        public static List<Vector2> SampleCurve(MapCurveDefinition curve,
                                                float from, float to,
                                                float step)
        {
            var points = new List<Vector2>();
            bool vertical = curve.axis == "vertical";
            for (float t = from; t < to; t += step)
                points.Add(vertical
                    ? new Vector2(Evaluate(curve, t), t)
                    : new Vector2(t, Evaluate(curve, t)));
            points.Add(vertical
                ? new Vector2(Evaluate(curve, to), to)
                : new Vector2(to, Evaluate(curve, to)));
            return points;
        }

        static void AddTownStreetPaths(List<MapRoutePath> paths,
                                       MapRegionDefinition region,
                                       MapLayoutDefinition layout)
        {
            float x = region.cityX, z = region.cityZ;
            float span = layout.cityStreetHalfSpan;
            float width = layout.cityStreetWidth;
            AddPath(paths, region.id + "-street-north",
                MapOccupancyKind.TownStreet, width,
                new Vector2(x - span, z + span),
                new Vector2(x + span, z + span));
            AddPath(paths, region.id + "-street-south",
                MapOccupancyKind.TownStreet, width,
                new Vector2(x - span, z - span),
                new Vector2(x + span, z - span));
            AddPath(paths, region.id + "-street-west",
                MapOccupancyKind.TownStreet, width,
                new Vector2(x - span, z - span),
                new Vector2(x - span, z + span));
            AddPath(paths, region.id + "-street-east",
                MapOccupancyKind.TownStreet, width,
                new Vector2(x + span, z - span),
                new Vector2(x + span, z + span));

            foreach (float offset in new[] { -68f, -40f, 40f, 68f })
            {
                AddPath(paths, region.id + "-street-x-" + offset,
                    MapOccupancyKind.TownStreet, width,
                    new Vector2(x + offset, z - span),
                    new Vector2(x + offset, z + span));
                AddPath(paths, region.id + "-street-z-" + offset,
                    MapOccupancyKind.TownStreet, width,
                    new Vector2(x - span, z + offset),
                    new Vector2(x + span, z + offset));
            }

            float centralStart = layout.plazaHalf + layout.safeMargin * 2f +
                                 width * 0.5f;
            foreach (float sign in new[] { -1f, 1f })
            {
                AddPath(paths, region.id + "-street-center-x-" + sign,
                    MapOccupancyKind.TownStreet, width,
                    new Vector2(x, z + sign * centralStart),
                    new Vector2(x, z + sign * span));
                AddPath(paths, region.id + "-street-center-z-" + sign,
                    MapOccupancyKind.TownStreet, width,
                    new Vector2(x + sign * centralStart, z),
                    new Vector2(x + sign * span, z));
            }
        }

        static void AddPath(List<MapRoutePath> paths, string id,
                            MapOccupancyKind kind, float width,
                            Vector2 from, Vector2 to) =>
            paths.Add(new MapRoutePath(id, kind, width,
                new List<Vector2> { from, to }));

        static MapCurveDefinition FindCurve(MapCurveDefinition[] curves,
                                            string id)
        {
            if (curves == null) return null;
            foreach (MapCurveDefinition curve in curves)
                if (curve != null && curve.id == id) return curve;
            return null;
        }

        static void Validate(MapLayoutDefinition layout)
        {
            if (layout == null || layout.version != 1 ||
                layout.regions == null || layout.regions.Length != 10 ||
                layout.highways == null || layout.highways.Length != 3 ||
                layout.rivers == null || layout.rivers.Length != 2 ||
                layout.houseOffsets == null || layout.houseOffsets.Length != 3)
                throw new InvalidOperationException(
                    "MapLayout.json has an invalid schema.");

            var ids = new HashSet<string>();
            foreach (MapRegionDefinition region in layout.regions)
            {
                if (region == null || string.IsNullOrEmpty(region.id) ||
                    string.IsNullOrEmpty(region.label) ||
                    !ids.Add(region.id))
                    throw new InvalidOperationException(
                        "MapLayout.json contains an invalid region.");
            }
        }
    }

    public sealed class MapBridgeDefinition
    {
        public readonly string id;
        public readonly Vector2 center;
        public readonly float width;
        public readonly float length;

        public MapBridgeDefinition(string id, Vector2 center,
                                   float width, float length)
        {
            this.id = id;
            this.center = center;
            this.width = width;
            this.length = length;
        }
    }
}
