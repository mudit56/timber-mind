using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Mudit.TimberMind.Core;
using Timberborn.BaseComponentSystem;
using Timberborn.BlockSystem;
using Timberborn.Buildings;
using Timberborn.EntitySystem;
using Timberborn.GameWaterSourceSystem;
using Timberborn.MapStateSystem;
using Timberborn.TerrainSystem;
using Timberborn.WaterSourceSystem;
using Timberborn.WaterSystem;
using UnityEngine;

namespace Mudit.TimberMind.Capabilities {
  public static class WaterMap {
    public const int MaxRegionCells = 16384;
    public const int MaxTraceSteps = 1024;

    public static int SurfaceZ(ITerrainService terrain, int x, int y) {
      int best = -1;
      foreach (var c in terrain.GetAllHeightsInCell(new Vector2Int(x, y)))
        if (c.z > best) best = c.z;
      if (best >= 0) return best;
      return terrain.GetTerrainHeightBelow(new Vector3Int(x, y, Math.Max(0, terrain.Size.z - 1)));
    }

    public static void Sample(IThreadSafeWaterMap water, ITerrainService terrain, int x, int y, out int height, out float depth, out float contamination, out float fx, out float fy, out int z) {
      height = SurfaceZ(terrain, x, y);
      z = height;
      var cell = new Vector3Int(x, y, z);
      depth = water.WaterDepth(cell);
      contamination = water.ColumnContamination(cell);
      var flow = water.WaterFlowDirection(cell);
      fx = flow.x; fy = flow.y;
      if (depth <= 0.001f && water.IsWaterOnAnyHeight(new Vector2Int(x, y))) {
        // water in a lower or upper column of this cell
        for (int zz = Math.Max(0, height - 4); zz <= height + 8 && zz < terrain.Size.z; zz++) {
          var at = new Vector3Int(x, y, zz);
          var d = water.WaterDepth(at);
          if (d > depth) {
            depth = d; contamination = water.ColumnContamination(at); flow = water.WaterFlowDirection(at);
            fx = flow.x; fy = flow.y; z = zz;
          }
        }
      }
    }

    public static string SourceKind(float def, bool seasonal, bool currentlyBadtide, float currentContamination = 0f) {
      if (def >= 0.5f || (seasonal && def >= 0.05f)) return "badwater";
      if (currentlyBadtide && currentContamination < 0.05f && !seasonal) return "clean";
      return "turnsBadDuringBadtide";
    }

    /// <summary>Read DefaultContamination from AllComponents (or a private spec field). Do not call GetComponents&lt;BaseComponent&gt; — the game throws.</summary>
    public static float DefaultContamination(BaseComponent src) {
      if (src == null) return 0f;
      try { return DefaultContaminationOf(src.AllComponents); } catch { return 0f; }
    }

    public static float DefaultContaminationOf(IEnumerable<object> components) {
      if (components == null) return 0f;
      foreach (var comp in components) {
        if (comp == null) continue;
        var found = DefaultContaminationOn(comp);
        if (found.HasValue) return found.Value;
        foreach (var f in comp.GetType().GetFields(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance)) {
          object sv;
          try { sv = f.GetValue(comp); } catch { continue; }
          if (sv == null || ReferenceEquals(sv, comp)) continue;
          found = DefaultContaminationOn(sv);
          if (found.HasValue) return found.Value;
        }
      }
      return 0f;
    }

    static float? DefaultContaminationOn(object o) {
      var p = o.GetType().GetProperty("DefaultContamination", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
      if (p == null || (p.PropertyType != typeof(float) && p.PropertyType != typeof(double))) return null;
      try { return Convert.ToSingle(p.GetValue(o)); } catch { return null; }
    }

    public static IList<string> ActiveInHazards(HazardousWeatherWaterSource seasonal) {
      if (seasonal == null) return null;
      try {
        var f = typeof(HazardousWeatherWaterSource).GetField("_hazardousWeatherWaterSourceSpec", BindingFlags.NonPublic | BindingFlags.Instance);
        var spec = f?.GetValue(seasonal);
        var p = spec?.GetType().GetProperty("ActiveInHazardousWeather");
        var arr = p?.GetValue(spec) as IEnumerable<string>;
        return arr?.Select(Planning.HazardKind).ToList();
      } catch { return null; }
    }
  }

  public class WaterSourcesQ : Query<NoInput> {
    public override string Name => "water.sources";
    public override string Description => "Every water source: position, strength, current output, contamination, and whether it is clean, dedicated badwater, or a fresh source that turns bad during a badtide.";
    public override string[] Tags => new[] { "core", "water", "map" };
    public override object Example => new { };
    protected override object Get(NoInput a, BridgeContext c) {
      var weather = GameState.WeatherForecast(c);
      bool badtide = weather != null && weather.currentSeason == "Badtide";
      var items = new List<object>();
      foreach (var e in c.Entities()) {
        var src = e.GetComponent<WaterSource>();
        if (!src) continue;
        var bo = e.GetComponent<BlockObject>();
        var seasonal = e.GetComponent<HazardousWeatherWaterSource>();
        var coords = src.Coordinates.IsDefaultOrEmpty
          ? (bo ? new[] { new[] { bo.Coordinates.x, bo.Coordinates.y, bo.Coordinates.z } } : Array.Empty<int[]>())
          : src.Coordinates.Select(p => new[] { p.x, p.y, p.z }).ToArray();
        var origin = coords.Length > 0 ? coords[0] : (bo ? new[] { bo.Coordinates.x, bo.Coordinates.y, bo.Coordinates.z } : new[] { 0, 0, 0 });
        var def = WaterMap.DefaultContamination(src);
        items.Add(new {
          id = BridgeContext.Id(e), template = BridgeContext.TemplateName(e),
          x = origin[0], y = origin[1], z = origin.Length > 2 ? origin[2] : 0,
          cells = coords,
          specifiedStrength = Json.R(src.SpecifiedStrength, 2),
          currentOutput = Json.R(src.CurrentStrength, 2),
          contamination = Json.R(src.Contamination, 3),
          defaultContamination = Json.R(def, 3),
          kind = WaterMap.SourceKind(def, seasonal, badtide, src.Contamination),
          active = src.CurrentStrength > 0.001f,
          seasonal = (bool)seasonal,
          activeInHazards = WaterMap.ActiveInHazards(seasonal)
        });
      }
      return new { count = items.Count, sources = items,
        note = "During a badtide, regular fresh sources (kind=turnsBadDuringBadtide) also emit badwater, not only dedicated badwater sources. Use water.trace from a source to follow the river." };
    }
  }

  public class WaterRegionQ : Query<WaterRegionQ.In> {
    public class In {
      [Doc("axis-aligned area as 4 integers [x0,y0,x1,y1]. Omit with summary=true or step>1 to scan the whole map.")] public int[] Bbox { get; set; }
      [Bounds(1, 64), Doc("sample every Nth cell for a coarse scan (1 = every cell). Use this or summary=true for a whole-map call.")] public int? Step { get; set; }
      [Doc("return only wet cells plus per-chunk aggregates, not packed per-tile arrays. bbox may be omitted (the whole map). One call can cover the map.")] public bool? Summary { get; set; }
      [Bounds(2, 64), Doc("chunk size in cells for summary aggregates (default 16)")] public int? Chunk { get; set; }
    }
    public override string Name => "water.region"; public override string Cost => "high";
    public override string Description => "Water depth, contamination and flow. Default: packed per-tile arrays for a bbox (max 16384 cells). For a whole-map scan, pass summary=true (wet cells + per-chunk aggregates; bbox optional) and/or step=N to sample every Nth cell.";
    public override string[] Tags => new[] { "core", "water", "map" };
    public override object Example => new { summary = true };
    protected override object Get(In a, BridgeContext c) {
      var map = c.Get<MapSize>().TerrainSize;
      bool summary = a.Summary == true;
      int step = a.Step ?? 1; if (step < 1) step = 1;
      int chunk = a.Chunk ?? 16; if (chunk < 2) chunk = 16;
      int[] bbox = a.Bbox;
      if (bbox == null) {
        if (!summary && step <= 1) throw new BridgeException(400, "missing_field", "bbox is required unless summary=true or step>1 (those can omit bbox to scan the whole map)");
        bbox = new[] { 0, 0, Math.Max(0, map.x - 1), Math.Max(0, map.y - 1) };
      }
      int maxCells = (summary || step > 1) ? 0 : WaterMap.MaxRegionCells;
      if (!Planning.TryBbox(bbox, map.x, map.y, maxCells, out var x0, out var y0, out var x1, out var y1, out var err))
        throw new BridgeException(400, "bad_bbox", err);
      int w = Planning.Width(x0, x1), h = Planning.Width(y0, y1);
      int sw = (w + step - 1) / step, sh = (h + step - 1) / step, n = sw * sh;
      if (!summary && n > WaterMap.MaxRegionCells)
        throw new BridgeException(400, "bad_bbox", $"sampled grid is {n} cells; raise step or enable summary=true (max {WaterMap.MaxRegionCells} without summary)");
      var water = c.Get<IThreadSafeWaterMap>();
      var terrain = c.Get<ITerrainService>();
      var wet = new List<object>();
      int[] height = null; float[] depth = null, cont = null, flowX = null, flowY = null;
      if (!summary) {
        height = new int[n]; depth = new float[n]; cont = new float[n]; flowX = new float[n]; flowY = new float[n];
      }
      int chunksX = (w + chunk - 1) / chunk, chunksY = (h + chunk - 1) / chunk;
      var chunkWet = new int[chunksX * chunksY];
      var chunkMaxD = new float[chunksX * chunksY];
      var chunkSumD = new float[chunksX * chunksY];
      var chunkMaxC = new float[chunksX * chunksY];
      var chunkSumC = new float[chunksX * chunksY];
      var chunkCells = new int[chunksX * chunksY];
      for (int y = y0; y <= y1; y += step)
      for (int x = x0; x <= x1; x += step) {
        WaterMap.Sample(water, terrain, x, y, out var ht, out var d, out var co, out var fx, out var fy, out var z);
        int cx = (x - x0) / chunk, cy = (y - y0) / chunk;
        int ci = cy * chunksX + cx;
        chunkCells[ci]++;
        if (d > 0.001f) {
          chunkWet[ci]++; chunkSumD[ci] += d; if (d > chunkMaxD[ci]) chunkMaxD[ci] = d;
          chunkSumC[ci] += co; if (co > chunkMaxC[ci]) chunkMaxC[ci] = co;
          wet.Add(new { x, y, z, depth = Json.R(d, 2), contamination = Json.R(co, 3), flow = new[] { Json.R(fx, 3), Json.R(fy, 3) } });
        }
        if (!summary) {
          int i = Planning.Index(x, y, x0, y0, sw); // wrong if step>1 — use sample indices
          int sx = (x - x0) / step, sy = (y - y0) / step;
          i = sy * sw + sx;
          height[i] = ht; depth[i] = Json.R(d, 2); cont[i] = Json.R(co, 3); flowX[i] = Json.R(fx, 3); flowY[i] = Json.R(fy, 3);
        }
      }
      var chunks = new List<object>(chunksX * chunksY);
      for (int cy = 0; cy < chunksY; cy++)
      for (int cx = 0; cx < chunksX; cx++) {
        int ci = cy * chunksX + cx;
        int cx0 = x0 + cx * chunk, cy0 = y0 + cy * chunk;
        int cx1 = Math.Min(x1, cx0 + chunk - 1), cy1 = Math.Min(y1, cy0 + chunk - 1);
        int wc = chunkWet[ci];
        chunks.Add(new {
          bbox = new[] { cx0, cy0, cx1, cy1 }, samples = chunkCells[ci], wetCount = wc,
          maxDepth = Json.R(chunkMaxD[ci], 2), meanDepth = wc > 0 ? Json.R(chunkSumD[ci] / wc, 2) : 0f,
          maxContamination = Json.R(chunkMaxC[ci], 3), meanContamination = wc > 0 ? Json.R(chunkSumC[ci] / wc, 3) : 0f
        });
      }
      if (summary) {
        return new {
          mode = "summary", step, chunk, bbox = new[] { x0, y0, x1, y1 },
          width = w, height = h, samples = n, wetCount = wet.Count, wet,
          chunksX, chunksY, chunks,
          note = "Whole-map or large-area scan: wet lists every sampled cell with water; chunks are aggregates. Raise step to thin the wet list."
        };
      }
      return new {
        mode = step > 1 ? "coarse" : "grid", step, bbox = new[] { x0, y0, x1, y1 },
        width = sw, height = sh, count = n,
        encoding = step > 1
          ? "row-major sampled arrays (y then x); index=(sampleY)*width+(sampleX); sample at x0+sampleX*step, y0+sampleY*step"
          : "row-major arrays (y then x); index=(y-y0)*width+(x-x0)",
        terrainHeight = height, depth, contamination = cont, flowX, flowY,
        terrainHeightRle = Planning.Rle(height),
        wetCount = wet.Count, wet,
        chunks
      };
    }
  }

  public class WaterTraceQ : Query<WaterTraceQ.In> {
    public class In {
      [EntityId, Doc("water source entity id (preferred). If omitted, start at x,y.")] public string Source { get; set; }
      [Doc("start x if source is omitted, or a particular cell of a multi-cell source")] public int? X { get; set; }
      [Doc("start y if source is omitted")] public int? Y { get; set; }
      [Bounds(1, 4096), Doc("max tiles to follow (default 1024)")] public int? MaxSteps { get; set; }
    }
    public override string Name => "water.trace"; public override string Cost => "medium";
    public override string Description => "Downstream path from a water source (or from x,y), following the flow, as a list of tiles with depth and contamination. Use this to find cells to dam or floodgate before a badtide.";
    public override string[] Tags => new[] { "core", "water", "map" };
    public override object Example => new { source = "00000000-0000-0000-0000-000000000000" };
    protected override object Get(In a, BridgeContext c) {
      var water = c.Get<IThreadSafeWaterMap>();
      var terrain = c.Get<ITerrainService>();
      var map = c.Get<MapSize>().TerrainSize;
      var starts = new List<int[]>();
      object sourceInfo = null;
      if (!string.IsNullOrEmpty(a.Source)) {
        var e = c.Entity(a.Source);
        var src = e.GetComponent<WaterSource>() ?? throw new BridgeException(409, "wrong_entity", "entity is not a water source");
        sourceInfo = new { id = a.Source, template = BridgeContext.TemplateName(e), kind = WaterMap.SourceKind(WaterMap.DefaultContamination(src), e.GetComponent<HazardousWeatherWaterSource>(), false, src.Contamination) };
        if (!src.Coordinates.IsDefaultOrEmpty)
          foreach (var p in src.Coordinates) starts.Add(new[] { p.x, p.y });
        else {
          var bo = e.GetComponent<BlockObject>();
          if (bo) starts.Add(new[] { bo.Coordinates.x, bo.Coordinates.y });
        }
      }
      if (a.X.HasValue && a.Y.HasValue) starts.Insert(0, new[] { a.X.Value, a.Y.Value });
      if (starts.Count == 0) throw new BridgeException(400, "missing_field", "provide source or x and y");
      int max = a.MaxSteps ?? WaterMap.MaxTraceSteps;
      float[] Sample(int x, int y) {
        if (x < 0 || y < 0 || x >= map.x || y >= map.y) return null;
        WaterMap.Sample(water, terrain, x, y, out _, out var d, out _, out var fx, out var fy, out _);
        return new[] { fx, fy, d };
      }
      // Follow from the first start; if the source has several cells, pick the one with the strongest outflow
      int[] start = starts[0];
      if (starts.Count > 1) {
        float best = -1;
        foreach (var s in starts) {
          var v = Sample(s[0], s[1]);
          var mag = v == null ? -1 : Math.Abs(v[0]) + Math.Abs(v[1]) + (v[2] > 0 ? 0.01f : 0);
          if (mag > best) { best = mag; start = s; }
        }
      }
      var coords = Planning.FollowFlow(start[0], start[1], Sample, max);
      var tiles = new List<object>(coords.Count);
      foreach (var p in coords) {
        WaterMap.Sample(water, terrain, p[0], p[1], out var height, out var d, out var co, out var fx, out var fy, out var z);
        tiles.Add(new { x = p[0], y = p[1], z, height, depth = Json.R(d, 2), contamination = Json.R(co, 3), flow = new[] { Json.R(fx, 3), Json.R(fy, 3) } });
      }
      return new {
        source = sourceInfo, start = new { x = start[0], y = start[1] },
        length = tiles.Count, tiles,
        end = tiles.Count > 0 ? tiles[tiles.Count - 1] : null,
        note = "The path is the current downstream course. Place a dam or floodgate on this path, upstream of pumps and farms, and close it before a badtide (fresh sources also emit badwater)."
      };
    }
  }

  public class MapRegionQ : Query<MapRegionQ.In> {
    public class In {
      [Req, Doc("axis-aligned area as 4 integers [x0,y0,x1,y1]")] public int[] Bbox { get; set; }
    }
    public override string Name => "map.region"; public override string Cost => "medium";
    public override string Description => "Terrain height plus blocking objects on each tile of a bbox. Heights are a packed row-major array; objects are a sparse list with id and template. Split large areas (max 16384 cells).";
    public override string[] Tags => new[] { "core", "map" };
    public override object Example => new { bbox = new[] { 10, 10, 40, 40 } };
    protected override object Get(In a, BridgeContext c) {
      var map = c.Get<MapSize>().TerrainSize;
      if (!Planning.TryBbox(a.Bbox, map.x, map.y, WaterMap.MaxRegionCells, out var x0, out var y0, out var x1, out var y1, out var err))
        throw new BridgeException(400, "bad_bbox", err);
      int w = Planning.Width(x0, x1), h = Planning.Width(y0, y1), n = w * h;
      var terrain = c.Get<ITerrainService>();
      var bs = c.Get<IBlockService>();
      var height = new int[n];
      var objects = new List<object>();
      var seen = new HashSet<string>();
      for (int y = y0; y <= y1; y++)
      for (int x = x0; x <= x1; x++) {
        int i = Planning.Index(x, y, x0, y0, w);
        int hz = WaterMap.SurfaceZ(terrain, x, y);
        height[i] = hz;
        var cell = new Vector3Int(x, y, hz);
        if (!bs.Contains(cell) && !bs.Contains(new Vector2Int(x, y))) continue;
        var path = bs.Contains(cell) ? bs.GetPathObjectAt(cell) : null;
        if (bs.Contains(cell)) {
          foreach (var o in bs.GetStackedObjectsWithUndergroundAt(cell)) Add(o, x, y, path);
          foreach (var o in bs.GetObjectsAt(cell)) Add(o, x, y, path);
        }
      }
      void Add(BlockObject o, int x, int y, BlockObject path) {
        if (!o) return;
        var id = BridgeContext.Id(o);
        if (string.IsNullOrEmpty(id) || !seen.Add(id)) return;
        objects.Add(new {
          id, template = BridgeContext.TemplateName(o),
          x, y, z = o.Coordinates.z,
          coords = new[] { o.Coordinates.x, o.Coordinates.y, o.Coordinates.z },
          finished = o.IsFinished,
          isPath = path && path == o,
          isNatural = Bld.IsNatural(o),
          isBuilding = (bool)o.GetComponent<Building>()
        });
      }
      return new {
        bbox = new[] { x0, y0, x1, y1 }, width = w, height = h, count = n, encoding = "row-major arrays (y then x); index=(y-y0)*width+(x-x0)",
        terrainHeight = height, terrainHeightRle = Planning.Rle(height),
        objectCount = objects.Count, objects
      };
    }
  }
}
