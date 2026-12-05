using System;
using System.Collections.Generic;
using System.Linq;
using Mudit.TimberMind.Core;
using Timberborn.BaseComponentSystem;
using Timberborn.BlockSystem;
using Timberborn.EntitySystem;
using Timberborn.Fields;
using Timberborn.Forestry;
using Timberborn.Gathering;
using Timberborn.Growing;
using Timberborn.MapStateSystem;
using Timberborn.NaturalResources;
using Timberborn.NaturalResourcesLifecycle;
using Timberborn.SoilMoistureSystem;
using Timberborn.Yielding;
using UnityEngine;

namespace Mudit.TimberMind.Capabilities {
  public static class Nature {
    public static bool IsNatural(BaseComponent e) {
      if (!e) return false;
      if (e.GetComponent<NaturalResource>()) return true;
      if (e.GetComponent<LivingNaturalResource>()) return true;
      if (e.GetComponent<Crop>()) return true;
      if (e.GetComponent<TreeComponent>()) return true;
      if (e.GetComponent<Gatherable>()) return true;
      return e.GetComponent<Growable>() && !e.GetComponent<Timberborn.Buildings.Building>();
    }

    public static string Kind(BaseComponent e) {
      if (!e) return "other";
      if (e.GetComponent<Crop>()) return "crops";
      if (e.GetComponent<TreeComponent>()) return "trees";
      if (e.GetComponent<Gatherable>()) return "bushes";
      return "other";
    }

    public static string NormalizeType(string type) {
      if (string.IsNullOrEmpty(type)) return null;
      switch (type.Trim().ToLowerInvariant()) {
        case "crop": case "crops": return "crops";
        case "tree": case "trees": return "trees";
        case "bush": case "bushes": return "bushes";
        case "other": return "other";
        default: return type.Trim().ToLowerInvariant();
      }
    }
  }

  public class NatureListQ : Query<NatureListQ.In> {
    public class In {
      [Doc("axis-aligned area as 4 integers [x0,y0,x1,y1]. Omit for the whole map.")] public int[] Bbox { get; set; }
      [Doc("filter by kind taken from the game's components: crops (Crop), trees (TreeComponent), bushes (Gatherable). Omit for all.")] public string Type { get; set; }
      [Doc("only resources that currently have yield (Yielder.IsYielding)")] public bool? ReadyToHarvest { get; set; }
      [Doc("only dying or already dead (LivingNaturalResource / DyingNaturalResource)")] public bool? Dying { get; set; }
      [Doc("only currently dry (DryObject.IsDry)")] public bool? Drying { get; set; }
      [Bounds(1, 2000)] public int? Limit { get; set; }
      [Bounds(0, 100000)] public int? Offset { get; set; }
    }
    public override string Name => "nature.list"; public override string Cost => "medium";
    public override string Description => "Trees, bushes and crops with growth, ready-to-harvest yield, dying and drying state. Kind is detected from the game's own components (Crop, TreeComponent, Gatherable), not from template names. Prefer this over buildings.list; set includeNatural:true there only if you need nature mixed into a building list.";
    public override string[] Tags => new[] { "core", "nature" };
    public override object Example => new { type = "crops" };
    protected override object Get(In a, BridgeContext c) {
      if (a.Bbox != null) {
        var map = c.Get<MapSize>().TerrainSize;
        if (!Planning.TryBbox(a.Bbox, map.x, map.y, WaterMap.MaxRegionCells, out _, out _, out _, out _, out var err))
          throw new BridgeException(400, "bad_bbox", err);
      }
      var want = Nature.NormalizeType(a.Type);
      var list = new List<object>();
      var counts = new Dictionary<string, int>();
      foreach (var e in c.Entities()) {
        if (!e || !Nature.IsNatural(e)) continue;
        var bo = e.GetComponent<BlockObject>();
        if (a.Bbox != null && !Bld.InBox(bo, a.Bbox)) continue;
        var kind = Nature.Kind(e);
        if (want != null && kind != want) continue;
        var living = e.GetComponent<LivingNaturalResource>();
        var dyingComp = e.GetComponent<DyingNaturalResource>();
        bool dead = living && living.IsDead;
        bool dying = dead || (dyingComp && dyingComp.IsDying);
        var dry = e.GetComponent<DryObject>();
        bool drying = dry && dry.IsDry;
        var growable = e.GetComponent<Growable>();
        float? growth = null; bool? grown = null;
        if (growable) { try { growth = Json.R(growable.GrowthProgress, 3); grown = growable.IsGrown; } catch { } }
        var yields = new List<object>();
        bool ready = false;
        try {
          foreach (var comp in e.AllComponents) {
            if (comp is Yielder y) {
              bool yielding = false; try { yielding = y.IsYielding; } catch { }
              if (yielding) ready = true;
              try { yields.Add(new { good = y.Yield.GoodId, amount = y.Yield.Amount, ready = yielding }); } catch { }
            }
          }
        } catch { }
        if (a.ReadyToHarvest == true && !ready) continue;
        if (a.Dying == true && !dying) continue;
        if (a.Drying == true && !drying) continue;
        if (!counts.ContainsKey(kind)) counts[kind] = 0;
        counts[kind]++;
        object dyingInfo = null;
        if (dyingComp) {
          try {
            var p = dyingComp.GetClosestDyingProgress();
            dyingInfo = new { dying = p.IsDying, dead = p.Died, progress = Json.R(p.Progress, 3), daysLeft = p.DaysLeft > 1000 ? (float?)null : Json.R(p.DaysLeft, 2) };
          } catch { }
        } else if (dead) dyingInfo = new { dying = false, dead = true, progress = 1f, daysLeft = 0f };
        list.Add(new {
          id = BridgeContext.Id(e), template = BridgeContext.TemplateName(e), kind,
          coords = bo ? BridgeContext.Coords(e) : null,
          growth, grown, readyToHarvest = ready, yield = yields.Count > 0 ? yields : null,
          dead, dying, dyingProgress = dyingInfo, drying
        });
      }
      var page = list.Skip(a.Offset ?? 0).Take(a.Limit ?? 500).ToList();
      return new { total = list.Count, returned = page.Count, byKind = counts, items = page,
        note = "Kind comes from the game's Crop, TreeComponent and Gatherable components. Use type=crops|trees|bushes, and bbox to limit the area. buildings.list excludes these unless includeNatural is true." };
    }
  }
}
