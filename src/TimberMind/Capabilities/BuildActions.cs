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
    }
    public override string Name => "place"; public override bool SupportsDryRun => true; public override string Cost => "medium";
    public override string Description => "Place buildings/paths/dams/etc. exactly like the build tool (same validation). Each placement is checked; invalid ones report the game's reason. dryRun=true validates only.";
    public override string[] Tags => new[] { "core", "build" };
    public override object Example => new { template = "Path", placements = new[] { new { x = 10, y = 10, z = 2, orientation = "Cw0", flip = false } } };

    static PreviewPlacer Placer(BridgeContext c, PlaceableBlockObjectSpec spec) {
      var key = "placer:" + Templates.Name(spec);
      if (c.SessionCache.TryGetValue(key, out var o) && o is PreviewPlacer pp) return pp;
      pp = c.Get<PreviewPlacerFactory>().Create(spec); c.SessionCache[key] = pp; return pp;
    }
    public static (bool ok, string reason) Check(BridgeContext c, PlaceableBlockObjectSpec spec, Placement p) {
      var pl = Placer(c, spec);
      try {
        var ok = pl.GetBuildableCoordinates(new[] { p }).ToList();
        if (ok.Count > 0) return (true, null);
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
        if (ok && !dry) { placer.Place(new EntitySetup.Builder(spec.Blueprint), pl); placed++; }
        results.Add(new PR { x = p.X, y = p.Y, z = p.Z, orientation = pl.Orientation.ToString(), flip = p.Flip == true, ok = ok, reason = reason });
      }
      return new { template = Templates.Name(spec), dryRun = dry, unlocked = !dry && willUnlock, placed, valid = results.Count(r => r.ok), invalid = results.Count(r => !r.ok), costEach = bs?.BuildingCost.Select(g => new { good = g.Id, amount = g.Amount }).ToList(), results,
        note = dry ? "dry-run: each placement validated independently against the current map (overlaps between them are not checked)" : "placed as construction sites; builders need materials delivered (see construction.sites)" };
    }
    public class PR { public int x, y, z; public string orientation; public bool flip, ok; public string reason; }
  }

  public class PlacementCheckQ : Query<PlaceA.In> {
    public override string Name => "placement.check"; public override string Cost => "medium";
    public override string Description => "Validate placements without building (same as place with dryRun).";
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
