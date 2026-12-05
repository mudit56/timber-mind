using System;
using System.Collections.Generic;
using System.Linq;
using Mudit.TimberMind.Core;
using Timberborn.BlockObjectTools;
using Timberborn.BlockSystem;
using Timberborn.Buildings;
using Timberborn.Coordinates;
using Timberborn.EntitySystem;
using Timberborn.ScienceSystem;
using UnityEngine;
using Timberborn.WaterBuildings;
using Timberborn.WaterSystem;
using Timberborn.TerrainSystem;
using Timberborn.Growing;
using Timberborn.NaturalResourcesLifecycle;

namespace Mudit.TimberMind.Capabilities {
  public class PlacementArg {
    [Req] public int X { get; set; } [Req] public int Y { get; set; } [Req, Doc("height (terrain top surface level the object sits on)")] public int Z { get; set; }
    public Orientation? Orientation { get; set; } public bool? Flip { get; set; }
  }

  public class PlaceA : GameAction<PlaceA.In> {
    public class In {
      [Req, Doc("template name from specs.templates, e.g. Path, LumberjackFlag.Folktails")] public string Template { get; set; }
      [Req] public List<PlacementArg> Placements { get; set; }
      [Doc("if the template is locked, spend science to unlock it first")] public bool? Unlock { get; set; }
      [Doc("place a building with a dry water intake anyway; without this, a non-dry place is refused when the intake is not underwater")] public bool? Force { get; set; }
    }
    public override string Name => "place"; public override bool SupportsDryRun => true; public override string Cost => "medium";
    public override string Description => "Place buildings/paths/dams/etc. like the build tool. Returns each new entity id. dryRun reports the entrance doorstep (spec coordinates after the orientation transform), pathTilesNeeded plus a suggested straight path line to the existing network, and, for any building with a water intake (WaterInputSpec), a noWaterAtIntake warning and the intake depth. A non-dry place of a dry intake is refused unless force:true.";
    public override string[] Tags => new[] { "core", "build" };
    public override object Example => new { template = "Path", placements = new[] { new { x = 10, y = 10, z = 2, orientation = "Cw0", flip = false } } };

    static PreviewPlacer Placer(BridgeContext c, PlaceableBlockObjectSpec spec) {
      var key = "placer:" + Templates.Name(spec);
      if (c.SessionCache.TryGetValue(key, out var o) && o is PreviewPlacer pp) return pp;
      pp = c.Get<PreviewPlacerFactory>().Create(spec); c.SessionCache[key] = pp; return pp;
    }
    public static (bool ok, string reason) Check(BridgeContext c, PlaceableBlockObjectSpec spec, Placement p, bool explain = true) {
      var pl = Placer(c, spec);
      try {
        var ok = pl.GetBuildableCoordinates(new[] { p }).ToList();
        if (ok.Count > 0) return (true, null);
        if (!explain) return (false, "not buildable here");
        pl.ShowPreviews(new[] { p }); var w = pl.WarningText;
        return (false, string.IsNullOrEmpty(w) ? "not buildable here (blocked, unsupported, out of map, or terrain/water mismatch)" : w);
      } finally { try { pl.HideAllPreviews(); } catch { } }
    }

    protected override object Run(In a, BridgeContext c, bool dry) {
      if (a.Placements.Count == 0 || a.Placements.Count > 500) throw new BridgeException(400, "out_of_range", "placements must have 1..500 items");
      var spec = Templates.Find(c, a.Template); var bs = spec.GetSpec<BuildingSpec>();
      bool flippable = spec.GetSpec<BlockObjectSpec>()?.Flippable ?? false;
      var unl = c.Get<BuildingUnlockingService>(); bool unlocked = bs == null || unl.Unlocked(bs); bool willUnlock = false;
      if (!unlocked) {
        if (a.Unlock != true) throw new BridgeException(409, "locked", $"{a.Template} is locked (science cost {bs.ScienceCost}, have {c.Get<ScienceService>().SciencePoints}). Pass unlock:true or call unlock.building.", new { scienceCost = bs.ScienceCost });
        if (!unl.Unlockable(bs)) throw new BridgeException(409, "not_enough_science", $"need {bs.ScienceCost} science to unlock {a.Template}, have {c.Get<ScienceService>().SciencePoints}");
        willUnlock = true;
      }
      var results = new List<PR>(); var placer = c.Get<BlockObjectPlacerService>().GetMatchingPlacer(spec.GetSpec<BlockObjectSpec>());
      if (!dry && willUnlock) unl.Unlock(bs);
      int placed = 0;
      foreach (var p in a.Placements) {
        if (p.Flip == true && !flippable) { results.Add(new PR { x = p.X, y = p.Y, z = p.Z, ok = false, reason = "template is not flippable" }); continue; }
        var pl = new Placement(new Vector3Int(p.X, p.Y, p.Z), p.Orientation ?? Orientation.Cw0, p.Flip == true ? FlipMode.Flipped : FlipMode.Unflipped);
        var (ok, reason) = Check(c, spec, pl);
        var row = new PR { x = p.X, y = p.Y, z = p.Z, orientation = pl.Orientation.ToString(), flip = p.Flip == true, ok = ok, reason = reason };
        FillEntrance(c, spec, pl, row);
        FillIntake(c, spec, pl, row);
        FillPathPlan(c, row);
        if (!dry && ok && row.warning == "noWaterAtIntake" && a.Force != true) {
          row.ok = false;
          row.reason = "noWaterAtIntake";
          ok = false;
        }
        if (ok && !dry) {
          var known = new HashSet<string>(c.Entities().Select(BridgeContext.Id));
          placer.Place(new EntitySetup.Builder(spec.Blueprint), pl); placed++;
          var created = c.Entities().FirstOrDefault(e => !known.Contains(BridgeContext.Id(e)) && CoordsMatch(e, p))
                     ?? c.Entities().FirstOrDefault(e => !known.Contains(BridgeContext.Id(e)));
          if (created) row.id = BridgeContext.Id(created);
        }
        results.Add(row);
      }
      return new { template = Templates.Name(spec), dryRun = dry, unlocked = !dry && willUnlock, placed, valid = results.Count(r => r.ok), invalid = results.Count(r => !r.ok), costEach = bs?.BuildingCost.Select(g => new { good = g.Id, amount = g.Amount }).ToList(), results,
        note = dry ? "dry-run: each placement is validated independently (overlaps between them are not checked). Check pathConnected, doorstep (the entrance spec after the orientation transform — not one tile inward), pathTilesNeeded (new path tiles to the existing network plus suggestedPath, a straight or L-shaped line), hint, and warning (noWaterAtIntake plus intakeDepth for buildings with a water intake). The game allows placing without a path; a dry intake is a warning here and is refused on a real place unless force:true." : "placed as construction sites; use each result.id for follow-up actions. Builders need materials delivered (see construction.sites)." };
    }
    static bool CoordsMatch(EntityComponent e, PlacementArg p) { var b = e.GetComponent<BlockObject>(); return b && b.Coordinates.x == p.X && b.Coordinates.y == p.Y && b.Coordinates.z == p.Z; }
    /// <summary>Doorstep / path / occupancy hint. Placement validation does not require a path, so dry-run can be ok and the building still ends up 'not connected'.</summary>
    public static void FillEntrance(BridgeContext c, PlaceableBlockObjectSpec spec, Placement pl, PR r) {
      try {
        var bos = spec.GetSpec<BlockObjectSpec>();
        if (bos == null || bos.Entrance == null || !bos.Entrance.HasEntrance) return;
        var pe = PositionedEntrance.From(bos.GetBlocks(), bos.Entrance, pl);
        if (pe == null) return;
        // PositionedEntrance.Coordinates is the entrance spec after the orientation transform — the path-side tile a path must reach.
        // DoorstepCoordinates is one step inward (often inside the footprint) and must not be used as the path hint.
        var tile = pe.Coordinates;
        r.entrance = new[] { tile.x, tile.y, tile.z };
        r.doorstep = new[] { tile.x, tile.y, tile.z };
        var svc = c.TryGet<IBlockService>(); if (svc == null) return;
        var path = svc.GetPathObjectAt(tile);
        r.pathConnected = path;
        if (r.pathConnected) return;
        string blocker = null;
        foreach (var o in svc.GetObjectsAt(tile)) {
          if (!o || o == path) continue;
          var name = BridgeContext.TemplateName(o);
          if (o.GetComponent<LivingNaturalResource>() || o.GetComponent<Growable>()) { blocker = name; break; }
          if (blocker == null) blocker = name;
        }
        r.blockedBy = blocker;
        var ds = string.Format("[{0},{1},{2}]", tile.x, tile.y, tile.z);
        r.hint = blocker != null
          ? "entrance doorstep at " + ds + " is occupied by " + blocker + " and does not touch a path; the finished building will be 'not connected' until a path reaches the doorstep"
          : "entrance does not touch a path at " + ds + "; the finished building will be 'not connected' until you add a path to the doorstep";
      } catch { }
    }
    public class PR { public int x, y, z; public string orientation, id, reason, hint, blockedBy, warning; public bool flip, ok, pathConnected; public int[] entrance, doorstep, intake; public float? intakeDepth; public bool? intakeUnderwater; public int? pathTilesNeeded; public bool? pathReachable; public int[][] suggestedPath; }

    /// <summary>If the template has a WaterInputSpec, report the transformed intake tile and current water depth. No template-name lists.</summary>
    public static void FillIntake(BridgeContext c, PlaceableBlockObjectSpec spec, Placement pl, PR r) {
      try {
        var input = spec.GetSpec<WaterInputSpec>();
        if (input == null) return;
        var bos = spec.GetSpec<BlockObjectSpec>();
        if (bos == null) return;
        var start = bos.GetBlocks().Transform(input.WaterInputCoordinates, pl);
        var pipe = spec.GetSpec<WaterInputPipeSpec>();
        var tile = start;
        if (pipe != null) {
          var from = start + new Vector3Int(0, 0, bos.BaseZ + 1);
          int bottom = from.z - Math.Max(1, pipe.MaxDepth);
          var terrain = c.TryGet<ITerrainService>();
          var blocks = c.TryGet<IBlockService>();
          tile = from;
          for (int z = from.z - 1; z >= bottom; z--) {
            var at = new Vector3Int(from.x, from.y, z);
            if (IntakeCellOccupied(terrain, blocks, at)) { tile = new Vector3Int(from.x, from.y, z + 1); break; }
            tile = at;
          }
        }
        r.intake = new[] { tile.x, tile.y, tile.z };
        var water = c.TryGet<IThreadSafeWaterMap>();
        if (water == null) return;
        float depth = water.WaterDepth(tile);
        bool under = water.CellIsUnderwater(tile);
        r.intakeDepth = Json.R(depth, 2);
        r.intakeUnderwater = under;
        if (!under || depth <= 0f) {
          r.warning = "noWaterAtIntake";
          var where = string.Format("[{0},{1},{2}]", tile.x, tile.y, tile.z);
          var extra = "intake at " + where + " has depth " + r.intakeDepth + " and is not underwater";
          r.hint = string.IsNullOrEmpty(r.hint) ? extra : r.hint + "; " + extra;
        }
      } catch { }
    }

    static bool IntakeCellOccupied(ITerrainService terrain, IBlockService blocks, Vector3Int at) {
      try { if (terrain != null && terrain.Underground(at)) return true; } catch { }
      if (blocks == null) return false;
      try {
        if (!blocks.Contains(at)) return false;
        var found = new List<BlockObject>();
        blocks.GetIntersectingObjectsAt(at, WaterInputPipeCoordinates.InvalidOccupations, found);
        foreach (var o in found) {
          if (o && !o.Overridable) return true;
        }
      } catch { }
      return false;
    }


    public static PlaceableBlockObjectSpec GroundPathSpec(BridgeContext c) {
      try {
        PlaceableBlockObjectSpec best = null;
        foreach (var s in Templates.All(c)) {
          if (s.GetSpec<Timberborn.PathSystem.PathSpec>() == null) continue;
          var sz = s.GetSpec<BlockObjectSpec>()?.Size;
          if (sz.HasValue && sz.Value.x == 1 && sz.Value.y == 1) return s;
          if (best == null) best = s;
        }
        return best;
      } catch { return null; }
    }

    public static void FillPathPlan(BridgeContext c, PR r) {
      try {
        if (r.doorstep == null || r.doorstep.Length < 2) return;
        int dx = r.doorstep[0], dy = r.doorstep[1];
        int dz = r.doorstep.Length > 2 ? r.doorstep[2] : 0;
        var blocks = c.TryGet<IBlockService>();
        var terrain = c.TryGet<ITerrainService>();
        if (blocks == null) return;
        int Z(int x, int y) {
          try { if (terrain != null) return WaterMap.SurfaceZ(terrain, x, y); } catch { }
          return dz;
        }
        bool OnNet(int x, int y) {
          try {
            var cell = new Vector3Int(x, y, Z(x, y));
            return blocks.GetPathObjectAt(cell);
          } catch { return false; }
        }
        var pathSpec = GroundPathSpec(c);
        bool CanPlace(int x, int y) {
          if (OnNet(x, y)) return true;
          if (pathSpec == null) return false;
          try {
            var (ok, _) = Check(c, pathSpec, new Placement(new Vector3Int(x, y, Z(x, y)), Orientation.Cw0, FlipMode.Unflipped), false);
            return ok;
          } catch { return false; }
        }
        var tiles = Planning.PathToNetwork(dx, dy, OnNet, CanPlace);
        if (tiles == null) { r.pathReachable = false; return; }
        r.pathReachable = true;
        r.pathTilesNeeded = tiles.Count;
        r.suggestedPath = tiles.Select(t => new[] { t[0], t[1], Z(t[0], t[1]) }).ToArray();
        if (tiles.Count > 0 && r.pathConnected != true) {
          var extra = tiles.Count == 1
            ? "needs 1 new path tile at the doorstep to reach the existing network"
            : "needs " + tiles.Count + " new path tiles (straight or L-shaped suggestedPath) to reach the existing network";
          r.hint = string.IsNullOrEmpty(r.hint) ? extra : r.hint + "; " + extra;
        }
      } catch { }
    }

  }

  public class PlacementCheckQ : Query<PlaceA.In> {
    public override string Name => "placement.check"; public override string Cost => "medium";
    public override string Description => "Validate placements without building (same as place with dryRun), including entrance path, pathTilesNeeded, and water-intake depth warnings.";
    public override string[] Tags => new[] { "build" };
    protected override object Get(PlaceA.In a, BridgeContext c) => new PlaceA().Execute(Newtonsoft.Json.Linq.JObject.FromObject(a, Json.Serializer), c, true);
  }

  public class IdsArg {
    [EntityId] public string Id { get; set; }
    [EntityId, Doc("bulk: several entity ids")] public List<string> Ids { get; set; }
    public IEnumerable<string> All() { var l = new List<string>(); if (!string.IsNullOrEmpty(Id)) l.Add(Id); if (Ids != null) l.AddRange(Ids); if (l.Count == 0) throw new BridgeException(400, "missing_field", "give id or ids"); if (l.Count > 500) throw new BridgeException(400, "out_of_range", "max 500 ids"); return l.Distinct(); }
  }

  public class DeleteA : GameAction<IdsArg> {
    public override string Name => "delete"; public override bool SupportsDryRun => true;
    public override string Description => "Delete/deconstruct buildings or cancel construction sites (like the delete tool). Respects deletion blockers.";
    public override string[] Tags => new[] { "core", "build" };
    protected override object Run(IdsArg a, BridgeContext c, bool dry) {
      var res = new List<object>(); var es = c.Get<EntityService>();
      foreach (var id in a.All()) {
        try {
          var e = c.Entity(id); var b = e.GetComponent<BlockObject>();
          if (!b) { res.Add(new { id, ok = false, reason = "not a block object" }); continue; }
          if (!b.CanDelete()) { res.Add(new { id, ok = false, reason = "deletion blocked (e.g. something stands on it or it is the last district center)" }); continue; }
          var t = BridgeContext.TemplateName(e);
          if (!dry) es.Delete(e);
          res.Add(new { id, template = t, ok = true });
        } catch (BridgeException be) { res.Add(new { id, ok = false, reason = be.Message }); }
      }
      return new { dryRun = dry, results = res };
    }
  }

  public class UnlockBuildingA : GameAction<UnlockBuildingA.In> {
    public class In { [Req] public string Template { get; set; } }
    public override string Name => "unlock.building"; public override bool SupportsDryRun => true;
    public override string Description => "Spend science to unlock a building (like clicking a locked tool).";
    public override string[] Tags => new[] { "science" };
    protected override object Run(In a, BridgeContext c, bool dry) {
      var spec = Templates.Find(c, a.Template); var bs = spec.GetSpec<BuildingSpec>() ?? throw new BridgeException(409, "wrong_entity", "not a building");
      var u = c.Get<BuildingUnlockingService>(); var sci = c.Get<ScienceService>();
      if (u.Unlocked(bs)) return new { already = true };
      if (!u.Unlockable(bs)) throw new BridgeException(409, "not_enough_science", $"need {bs.ScienceCost}, have {sci.SciencePoints}");
      if (!dry) u.Unlock(bs);
      return Ok.Of(dry, new { template = a.Template, cost = bs.ScienceCost, scienceLeft = dry ? sci.SciencePoints - bs.ScienceCost : sci.SciencePoints }, a.Template);
    }
  }
}
