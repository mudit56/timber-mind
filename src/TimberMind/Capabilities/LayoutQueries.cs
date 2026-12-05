using System;
using System.Collections.Generic;
using System.Linq;
using Mudit.TimberMind.Core;
using Timberborn.BlockSystem;
using Timberborn.Buildings;
using Timberborn.Coordinates;
using Timberborn.MapStateSystem;
using Timberborn.TerrainSystem;
using UnityEngine;

namespace Mudit.TimberMind.Capabilities {
  public class LayoutSlotsQ : Query<LayoutSlotsQ.In> {
    public class In {
      [Req, Doc("template name from specs.templates")] public string Template { get; set; }
      [Doc("search area as [x0,y0,x1,y1]. Required unless near is set.")] public int[] Bbox { get; set; }
      [Doc("preferred center as [x,y] or [x,y,z]. Used with radius when bbox is omitted, and to rank closer slots first.")] public int[] Near { get; set; }
      [Bounds(1, 48), Doc("search radius around near when bbox is omitted (default 16)")] public int? Radius { get; set; }
      [Doc("try only this orientation (Cw0, Cw90, Cw180, Cw270). Omit to try all.")] public string Orientation { get; set; }
      public bool? Flip { get; set; }
      [Bounds(1, 100)] public int? Limit { get; set; }
    }
    public override string Name => "layout.slots"; public override string Cost => "high";
    public override string Description => "Free, valid placements for a template whose doorstep sits on (or closest to) the existing path network, ranked by fewest new path tiles and alignment with neighbouring buildings of the same tool group. Search with bbox and/or near. Uses the game's grid, terrain and blocking data.";
    public override string[] Tags => new[] { "core", "build", "layout" };
    public override object Example => new { template = "Lodge", near = new[] { 20, 20 }, radius = 16 };
    protected override object Get(In a, BridgeContext c) {
      var map = c.Get<MapSize>().TerrainSize;
      int[] bbox = a.Bbox;
      int nx = 0, ny = 0; bool hasNear = a.Near != null && a.Near.Length >= 2;
      if (hasNear) { nx = a.Near[0]; ny = a.Near[1]; }
      if (bbox == null) {
        if (!hasNear) throw new BridgeException(400, "missing_field", "give bbox and/or near");
        int r = a.Radius ?? 16;
        bbox = new[] { nx - r, ny - r, nx + r, ny + r };
      }
      if (!Planning.TryBbox(bbox, map.x, map.y, WaterMap.MaxRegionCells, out var x0, out var y0, out var x1, out var y1, out var err))
        throw new BridgeException(400, "bad_bbox", err);
      var spec = Templates.Find(c, a.Template);
      var bos = spec.GetSpec<BlockObjectSpec>() ?? throw new BridgeException(409, "wrong_entity", "template has no BlockObjectSpec");
      bool flippable = bos.Flippable;
      if (a.Flip == true && !flippable) throw new BridgeException(400, "out_of_range", "template is not flippable");
      var orients = new List<Orientation>();
      if (!string.IsNullOrEmpty(a.Orientation)) {
        if (!Enum.TryParse(a.Orientation, true, out Orientation one)) throw new BridgeException(400, "bad_enum", "orientation must be Cw0, Cw90, Cw180 or Cw270");
        orients.Add(one);
      } else {
        orients.AddRange(new[] { Orientation.Cw0, Orientation.Cw90, Orientation.Cw180, Orientation.Cw270 });
      }
      var flips = new List<bool> { false };
      if (flippable) { if (a.Flip == true) flips = new List<bool> { true }; else if (a.Flip == null) flips.Add(true); }
      var terrain = c.Get<ITerrainService>();
      var blocks = c.Get<IBlockService>();
      var pathSpec = PlaceA.GroundPathSpec(c);
      var canPlacePath = new Dictionary<long, bool>();
      long K(int x, int y) => ((long)x << 32) ^ (uint)y;
      int Z(int x, int y) { try { return WaterMap.SurfaceZ(terrain, x, y); } catch { return 0; } }
      bool OnNet(int x, int y) {
        try { return blocks.GetPathObjectAt(new Vector3Int(x, y, Z(x, y))); } catch { return false; }
      }
      bool CanPath(int x, int y) {
        if (OnNet(x, y)) return true;
        long k = K(x, y);
        if (canPlacePath.TryGetValue(k, out var cached)) return cached;
        bool ok = false;
        if (pathSpec != null) {
          try { (ok, _) = PlaceA.Check(c, pathSpec, new Placement(new Vector3Int(x, y, Z(x, y)), Orientation.Cw0, FlipMode.Unflipped), false); } catch { }
        }
        canPlacePath[k] = ok;
        return ok;
      }
      var groupRects = new List<int[]>();
      string groupId = spec.ToolGroupId;
      var byName = new Dictionary<string, PlaceableBlockObjectSpec>(StringComparer.OrdinalIgnoreCase);
      try {
        foreach (var s in Templates.All(c)) {
          var n = Templates.Name(s);
          if (!string.IsNullOrEmpty(n) && !byName.ContainsKey(n)) byName[n] = s;
        }
      } catch { }
      if (!string.IsNullOrEmpty(groupId)) {
        foreach (var e in c.Entities()) {
          if (!Bld.Finished(e) || Bld.IsNatural(e)) continue;
          var bo = e.GetComponent<BlockObject>(); if (!bo) continue;
          try {
            var name = BridgeContext.TemplateName(e);
            if (string.IsNullOrEmpty(name) || !byName.TryGetValue(name, out var ts) || ts.ToolGroupId != groupId) continue;
            var sz = ts.GetSpec<BlockObjectSpec>()?.Size ?? Vector3Int.one;
            groupRects.Add(new[] { bo.Coordinates.x, bo.Coordinates.y, Math.Max(1, sz.x), Math.Max(1, sz.y) });
          } catch { }
        }
      }
      var slots = new List<(int path, int align, int dist, object row)>();
      foreach (var flip in flips)
      foreach (var ori in orients)
      for (int y = y0; y <= y1; y++)
      for (int x = x0; x <= x1; x++) {
        int z = Z(x, y);
        var pl = new Placement(new Vector3Int(x, y, z), ori, flip ? FlipMode.Flipped : FlipMode.Unflipped);
        var (ok, _) = PlaceA.Check(c, spec, pl, false);
        if (!ok) continue;
        int[] door = null;
        try {
          if (bos.Entrance != null && bos.Entrance.HasEntrance) {
            var pe = PositionedEntrance.From(bos.GetBlocks(), bos.Entrance, pl);
            if (pe != null) door = new[] { pe.Coordinates.x, pe.Coordinates.y, pe.Coordinates.z };
          }
        } catch { }
        int needed = 0; bool reachable = true; int[][] suggested = Array.Empty<int[]>();
        if (door != null) {
          var tiles = Planning.PathToNetwork(door[0], door[1], OnNet, CanPath);
          if (tiles == null) { reachable = false; needed = Planning.MaxPathSearch + 1; }
          else { needed = tiles.Count; suggested = tiles.Select(t => new[] { t[0], t[1], Z(t[0], t[1]) }).ToArray(); }
        }
        int align = Planning.AlignmentScore(x, y, Math.Max(1, bos.Size.x), Math.Max(1, bos.Size.y), groupRects);
        int dist = hasNear ? Math.Abs(x - nx) + Math.Abs(y - ny) : 0;
        slots.Add((needed, -align, dist, new {
          x, y, z, orientation = ori.ToString(), flip,
          ok = true, pathConnected = needed == 0 && reachable, pathTilesNeeded = reachable ? needed : (int?)null, pathReachable = reachable,
          doorstep = door, suggestedPath = suggested, alignment = align, toolGroup = groupId, nearDistance = hasNear ? dist : (int?)null
        }));
      }
      var ranked = slots.OrderBy(s => s.path).ThenBy(s => s.align).ThenBy(s => s.dist).Take(a.Limit ?? 25).Select(s => s.row).ToList();
      return new {
        template = a.Template, toolGroup = groupId, bbox = new[] { x0, y0, x1, y1 },
        considered = slots.Count, returned = ranked.Count, items = ranked,
        note = "Ranked by fewest new path tiles to the existing network, then alignment with neighbouring buildings of the same tool group (the game's ToolGroupId), then distance to near. doorstep is the entrance spec after the orientation transform. Prefer slots with pathTilesNeeded=0 and high alignment, and extend existing straight paths."
      };
    }
  }
}
