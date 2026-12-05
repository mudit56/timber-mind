using System;
using System.Collections.Generic;
using System.Linq;
using Mudit.TimberMind.Core;
using UnityEngine;
using Timberborn.BaseComponentSystem;
using Timberborn.BlockSystem;
using Timberborn.BlockingSystem;
using Timberborn.Buildings;
using Timberborn.BuilderPrioritySystem;
using Timberborn.ConstructionSites;
using Timberborn.DwellingSystem;
using Timberborn.EntitySystem;
using Timberborn.GameDistricts;
using Timberborn.GoodConsumingBuildingSystem;
using Timberborn.Goods;
using Timberborn.Hauling;
using Timberborn.InventorySystem;
using Timberborn.MechanicalSystem;
using Timberborn.StatusSystem;
using Timberborn.StockpilePrioritySystem;
using Timberborn.Stockpiles;
using Timberborn.WaterBuildings;
using Timberborn.WaterSystem;
using Timberborn.WorkSystem;
using Timberborn.Workshops;
using Timberborn.Characters;
using Timberborn.PowerManagement;
using Timberborn.Forestry;
using Timberborn.Fields;
using Timberborn.WaterSourceSystem;
using Timberborn.AutomationBuildings;
using Timberborn.Demolishing;
using Timberborn.Growing;
using Timberborn.NaturalResourcesLifecycle;

namespace Mudit.TimberMind.Capabilities {
  public static class Bld {
    public static bool IsBuilding(EntityComponent e) => e.GetComponent<BlockObject>() && (e.GetComponent<Building>() || e.GetComponent<BlockObject>());
    public static List<string> Statuses(BaseComponent e) {
      var s = e.GetComponent<StatusSubject>(); if (!s) return new List<string>();
      return s.ActiveStatuses.Where(x => x.IsActive).Select(x => x.StatusDescription).Where(x => !string.IsNullOrEmpty(x)).ToList();
    }
    public static bool Finished(BaseComponent e) { var b = e.GetComponent<BlockObject>(); return b && b.IsFinished; }
    public static object Brief(EntityComponent e) {
      var b = e.GetComponent<BlockObject>(); var w = e.GetComponent<Workplace>(); var p = e.GetComponent<Timberborn.Buildings.PausableBuilding>();
      var bp = e.GetComponent<BuilderPrioritizable>(); var wp = e.GetComponent<WorkplacePriority>();
      return new {
        id = BridgeContext.Id(e), template = BridgeContext.TemplateName(e), name = BridgeContext.DisplayName(e),
        coords = b ? b.Coordinates : (UnityEngine.Vector3Int?)null, orientation = b ? b.Orientation.ToString() : null,
        finished = b && b.IsFinished, paused = p ? p.Paused : (bool?)null,
        workers = w ? new[] { w.NumberOfAssignedWorkers, w.DesiredWorkers, w.MaxWorkers } : null,
        buildPriority = bp && !(b && b.IsFinished) ? bp.Priority.ToString() : null,
        workPriority = wp ? wp.Priority.ToString() : null,
        district = GameState.DistrictOf(e), statuses = Statuses(e)
      };
    }
    public static IEnumerable<EntityComponent> Buildings(BridgeContext c) => c.Entities().Where(e => e.GetComponent<BlockObject>() && !e.GetComponent<Character>());
    public static object Inv(Inventory i) => new { name = i.ComponentName, capacity = i.Capacity, total = i.TotalAmountInStock, stock = i.Stock.Select(g => new { good = g.GoodId, amount = g.Amount }).ToList(), inputs = L(i.InputGoods), outputs = L(i.OutputGoods), unwanted = i.HasUnwantedStock };
    static List<string> L(Timberborn.Common.ReadOnlyHashSet<string> s) { var l = new List<string>(); foreach (var x in s) l.Add(x); return l; }
    /// <summary>Remaining materials still to deliver: required (site inventory capacity per good) minus AmountInStock. RemainingRequiredGoods reports unreserved stock (often 0) and is the wrong source.</summary>
    public static List<object> MissingMaterials(ConstructionSite cs) {
      var list = new List<object>();
      var inv = cs == null ? null : cs.Inventory; if (inv == null) return list;
      foreach (var ag in inv.AllowedGoods) {
        var id = ag.StorableGood.GoodId; int required = ag.Amount, delivered = inv.AmountInStock(id);
        int missing = required - delivered; if (missing < 0) missing = 0;
        list.Add(new { good = id, required, delivered, missing });
      }
      return list;
    }
    public static bool IsNatural(BaseComponent e) => Nature.IsNatural(e);
    public static bool InBox(BlockObject b, int[] box) => box == null || box.Length < 4 || (b.Coordinates.x >= box[0] && b.Coordinates.y >= box[1] && b.Coordinates.x <= box[2] && b.Coordinates.y <= box[3]);
  }

  public class BuildingsListQ : Query<BuildingsListQ.In> {
    public class In {
      [Doc("exact template name (e.g. LumberjackFlag.Folktails) or substring")] public string Template { get; set; }
      [EntityId] public string District { get; set; }
      [Doc("only entities with this component type name, e.g. Workplace, Manufactory, Floodgate, Stockpile, Dwelling")] public string Component { get; set; }
      public bool? Finished { get; set; } public bool? Paused { get; set; }
      [Doc("only entities with at least one active status (blocker)")] public bool? HasStatus { get; set; }
      [Doc("axis-aligned area as 4 integers [x0,y0,x1,y1] (not a 3D box). When set, paths/levees/dams in those cells are included unless includePaths is false. Use includeNatural for trees, bushes and crops (or call nature.list). For a single cell, entity.at returns every entity.")] public int[] Bbox { get; set; }
      [Bounds(1, 2000)] public int? Limit { get; set; } [Bounds(0, 100000)] public int? Offset { get; set; }
      [Doc("include paths, levees, dams and other plain blocks. Default false, except when bbox is set (a cell or area query includes those blocks so a 1-cell bbox is not empty). Does not include trees or bushes; use includeNatural.")] public bool? IncludePaths { get; set; }
      [Doc("include trees, bushes, crops and other natural resources detected from the game's components (default false). Independent of includePaths. Prefer nature.list to inspect crop/tree/bush health.")] public bool? IncludeNatural { get; set; }
    }
    public override string Name => "buildings.list"; public override string Cost => "medium";
    public override string Description => "List buildings (and optionally paths or natural resources) with id, template, coords, finished, paused, workers, priorities, district and statuses. Natural resources (trees, bushes, crops) are excluded by default; pass includeNatural:true to include them, or use nature.list. bbox is [x0,y0,x1,y1]. For one cell use entity.at.";
    public override string[] Tags => new[] { "core", "buildings" };
    protected override object Get(In a, BridgeContext c) {
      var q = Bld.Buildings(c);
      bool spatial = a.Bbox != null;
      bool paths = a.IncludePaths ?? spatial;   // bbox defaults to including plain blocks in the cell/area
      bool nature = a.IncludeNatural == true;
      if (!nature) q = q.Where(e => !Bld.IsNatural(e));
      if (!paths) q = q.Where(e => e.GetComponent<Building>() || e.GetComponent<DistrictCenter>() || (nature && Bld.IsNatural(e)));
      if (!string.IsNullOrEmpty(a.Template)) q = q.Where(e => { var t = BridgeContext.TemplateName(e) ?? ""; return t == a.Template || t.IndexOf(a.Template, StringComparison.OrdinalIgnoreCase) >= 0; });
      if (!string.IsNullOrEmpty(a.Component)) q = q.Where(e => e.AllComponents.Any(x => x.GetType().Name == a.Component));
      if (!string.IsNullOrEmpty(a.District)) q = q.Where(e => GameState.DistrictOf(e) == a.District);
      if (a.Finished.HasValue) q = q.Where(e => Bld.Finished(e) == a.Finished.Value);
      if (a.Paused.HasValue) q = q.Where(e => { var p = e.GetComponent<Timberborn.Buildings.PausableBuilding>(); return p && p.Paused == a.Paused.Value; });
      if (a.HasStatus == true) q = q.Where(e => Bld.Statuses(e).Count > 0);
      if (a.Bbox != null) q = q.Where(e => Bld.InBox(e.GetComponent<BlockObject>(), a.Bbox));
      var all = q.ToList();
      var items = all.Skip(a.Offset ?? 0).Take(a.Limit ?? 300).Select(Bld.Brief).ToList();
      return new { total = all.Count, returned = items.Count, byTemplate = all.GroupBy(e => BridgeContext.TemplateName(e)).ToDictionary(g => g.Key ?? "?", g => g.Count()), items };
    }
  }

  public class IdArg { [Req, EntityId] public string Id { get; set; } }

  public class BuildingGetQ : Query<IdArg> {
    public override string Name => "building.get"; public override string Cost => "medium";
    public override string Description => "Everything curated about one building: construction, inventories, workplace, manufactory, consumer, power, storage, dwelling, water structure, automation, statuses.";
    public override string[] Tags => new[] { "core", "buildings" };
    protected override object Get(IdArg a, BridgeContext c) {
      var e = c.Entity(a.Id); var d = new Dictionary<string, object> { ["brief"] = Bld.Brief(e) };
      var bo = e.GetComponent<BlockObject>(); if (bo) d["placement"] = new { coords = bo.Coordinates, orientation = bo.Orientation.ToString(), flipped = bo.FlipMode.IsFlipped, canDelete = bo.CanDelete() };
      var cs = e.GetComponent<ConstructionSite>(); if (cs && bo && !bo.IsFinished) {
        d["construction"] = new { progress = Json.R(cs.BuildTimeProgress), hours = Json.R(cs.BuildTimeProgressInHours, 2), missing = Bld.MissingMaterials(cs), inventory = Bld.Inv(cs.Inventory) };
      }
      var invs = new List<Inventory>(); e.GetComponents(invs); if (invs.Count > 0) d["inventories"] = invs.Where(i => i.Enabled).Select(Bld.Inv).ToList();
      var w = e.GetComponent<Workplace>(); if (w) {
        var wt = e.GetComponent<WorkplaceWorkerType>(); var ws = e.GetComponent<Workshop>();
        d["workplace"] = new { assigned = w.NumberOfAssignedWorkers, desired = w.DesiredWorkers, max = w.MaxWorkers, workerType = wt ? wt.WorkerType : null, working = ws ? ws.NumberOfWorkersWorking : (int?)null,
          workers = w.AssignedWorkers.Select(x => BridgeContext.Ref(x)).ToList(), priority = e.GetComponent<WorkplacePriority>()?.Priority.ToString() };
      }
      var m = e.GetComponent<Manufactory>(); if (m) d["manufactory"] = new { recipe = m.CurrentRecipe?.Id, recipes = m.ProductionRecipes.Select(r => r.Id).ToList(), progress = Json.R(m.ProductionProgress), fuel = Json.R(m.FuelRemaining) };
      var gc = e.GetComponent<GoodConsumingBuilding>(); if (gc) d["consumer"] = new { consuming = gc.IsConsuming, paused = gc.ConsumptionPaused, canUse = gc.CanUse, goods = gc.ConsumedGoods.Select(x => x.ToString()).ToList() };
      var mn = e.GetComponent<MechanicalNode>(); if (mn) d["power"] = new { generator = mn.IsGenerator, consumer = mn.IsConsumer, battery = mn.IsBattery, output = mn.Actuals?.PowerOutput, input = mn.Actuals?.PowerInput, powered = mn.Powered, efficiency = Json.R(mn.PowerEfficiency),
        network = mn.Graph != null ? new { supply = mn.Graph.PowerSupply, demand = mn.Graph.PowerDemand, batteryCharge = mn.Graph.BatteryCharge, batteryCapacity = mn.Graph.BatteryCapacity } : null };
      var cl = e.GetComponent<Clutch>(); if (cl) d["clutch"] = new { mode = cl.Mode.ToString(), engaged = cl.IsEngaged };
      var sp = e.GetComponent<Stockpile>(); if (sp) {
        var sga = e.GetComponent<SingleGoodAllower>(); var pr = e.GetComponent<StockpilePriority>();
        d["stockpile"] = new { maxCapacity = sp.MaxCapacity, goodType = sp.WhitelistedGoodType, good = sga ? sga.AllowedGood : null,
          mode = pr ? (pr.IsEmptyActive ? "empty" : pr.IsObtainActive ? "obtain" : pr.IsSupplyActive ? "supply" : "accept") : null, total = sp.Inventory?.TotalAmountInStock };
      }
      var dw = e.GetComponent<Dwelling>(); if (dw) d["dwelling"] = new { adults = dw.NumberOfAdultDwellers, adultSlots = dw.AdultSlots, children = dw.NumberOfChildDwellers, childSlots = dw.ChildSlots, max = dw.MaxBeavers };
      var fg = e.GetComponent<Floodgate>(); if (fg) d["floodgate"] = new { height = Json.R(fg.Height, 2), maxHeight = fg.MaxHeight, automationHeight = Json.R(fg.AutomationHeight, 2), synchronized = fg.IsSynchronized, automated = fg.IsAutomated };
      var fv = e.GetComponent<FillValve>(); if (fv) d["fillValve"] = new { targetEnabled = fv.TargetHeightEnabled, targetHeight = Json.R(fv.TargetHeight, 2), automationEnabled = fv.AutomationTargetHeightEnabled, automationTargetHeight = Json.R(fv.AutomationTargetHeight, 2), actualHeight = Json.R(fv.ActualHeight, 2), maxTargetHeight = fv.MaxTargetHeight, synchronized = fv.IsSynchronized };
      var tv = e.GetComponent<ThrottlingValve>(); if (tv) d["throttlingValve"] = new { outflowEnabled = tv.OutflowLimitEnabled, outflowLimit = Json.R(tv.OutflowLimit, 2), automationEnabled = tv.AutomationOutflowLimitEnabled, automationOutflowLimit = Json.R(tv.AutomationOutflowLimit, 2), reactionSpeed = Json.R(tv.ReactionSpeed, 2), max = tv.MaxOutflowLimit, step = tv.OutflowLimitStep, synchronized = tv.IsSynchronized };
      var wm = e.GetComponent<WaterMover>(); if (wm) d["pump"] = new { flowRate = Json.R(wm.FlowRate, 2), maxFlowRate = Json.R(wm.MaxFlowRate, 2), effective = Json.R(wm.EffectiveFlowRate, 2), clean = wm.CleanWaterMovement, contaminated = wm.ContaminatedWaterMovement };
      var rg = e.GetComponent<WaterSourceRegulator>(); if (rg) d["regulator"] = new { open = rg.IsOpen, mode = rg.OpenMode ? "open" : rg.ClosedMode ? "closed" : "automated" };
      var gt = e.GetComponent<Gate>(); if (gt) d["gate"] = new { mode = gt.OpenMode ? "open" : gt.ClosedMode ? "closed" : "automated", conflict = gt.IsConflict };
      var lv = e.GetComponent<Lever>(); if (lv) d["lever"] = new { on = lv.IsOn, springReturn = lv.IsSpringReturn, pinned = lv.IsPinned, name = lv.LeverName };
      var fo = e.GetComponent<Forester>(); if (fo) d["forester"] = new { replantDeadTrees = fo.ReplantDeadTrees };
      var fh = e.GetComponent<FarmHouse>(); if (fh) d["farmhouse"] = new { plantingPrioritized = fh.PlantingPrioritized };
      var hp = e.GetComponent<HaulPrioritizable>(); if (hp) d["haulPrioritized"] = hp.Prioritized;
      var dm = e.GetComponent<Demolishable>(); if (dm) d["demolishable"] = new { marked = dm.IsMarked };
      d["components"] = e.AllComponents.Select(x => x.GetType().Name).Distinct().OrderBy(x => x).ToList();
      return d;
    }
  }

  public class AlertsQ : Query<DistrictArg> {
    public override string Name => "status.alerts";
    public override string Description => "All active status icons grouped by text (no power, lacks resources, unconnected, flooded, no workers, ...), with subjects.";
    public override string[] Tags => new[] { "core", "ai", "alerts" };
    public static List<(string text, EntityComponent e)> Collect(BridgeContext c, DistrictCenter dc) {
      var did = dc ? BridgeContext.Id(dc) : null; var list = new List<(string, EntityComponent)>();
      foreach (var e in c.Entities()) {
        var s = e.GetComponent<StatusSubject>(); if (!s) continue;
        foreach (var st in s.ActiveStatuses) if (st.IsActive && !string.IsNullOrEmpty(st.StatusDescription)) {
          if (did != null && GameState.DistrictOf(e) != did) continue; list.Add((st.StatusDescription, e)); }
      }
      return list;
    }
    protected override object Get(DistrictArg a, BridgeContext c) {
      var l = Collect(c, GameState.District(c, a.District));
      return new { total = l.Count, groups = l.GroupBy(x => x.text).OrderByDescending(g => g.Count()).Select(g => new { alert = g.Key, count = g.Count(), subjects = g.Take(25).Select(x => new { id = BridgeContext.Id(x.e), template = BridgeContext.TemplateName(x.e), coords = BridgeContext.Coords(x.e) }).ToList() }).ToList() };
    }
  }

  public class PowerQ : Query<NoInput> {
    public override string Name => "power.networks"; public override string Cost => "medium";
    public override string Description => "Mechanical power networks: supply, demand, surplus, batteries, efficiency, member ids.";
    public override string[] Tags => new[] { "power" };
    public static List<MechanicalGraph> Graphs(BridgeContext c) {
      var set = new HashSet<MechanicalGraph>();
      foreach (var e in c.Entities()) { var n = e.GetComponent<MechanicalNode>(); if (n && n.Graph != null) set.Add(n.Graph); }
      return set.ToList();
    }
    protected override object Get(NoInput a, BridgeContext c) => Graphs(c).Select((g, i) => new {
      index = i, supply = g.PowerSupply, demand = g.PowerDemand, surplus = g.PowerSurplus, batteryCharge = g.BatteryCharge, batteryCapacity = g.BatteryCapacity,
      efficiency = Json.R(g.PowerEfficiency), generators = g.Generators.Select(n => BridgeContext.Id(n)).ToList(),
      consumers = g.Nodes.Where(n => n.IsConsumer).Select(n => BridgeContext.Ref(n)).ToList()
    }).ToList();
  }

  public class WorkplacesQ : Query<WorkplacesQ.In> {
    public class In { [EntityId] public string District { get; set; } public bool? Understaffed { get; set; } }
    public override string Name => "workplaces"; public override string Cost => "medium";
    public override string Description => "All workplaces with assigned/desired/max workers, worker type, priority, paused.";
    public override string[] Tags => new[] { "population", "buildings" };
    protected override object Get(In a, BridgeContext c) => c.Entities().Where(e => e.GetComponent<Workplace>() && Bld.Finished(e))
      .Where(e => a.District == null || GameState.DistrictOf(e) == a.District)
      .Select(e => (e, w: e.GetComponent<Workplace>())).Where(x => a.Understaffed != true || x.w.NumberOfAssignedWorkers < x.w.DesiredWorkers)
      .Select(x => new { id = BridgeContext.Id(x.e), template = BridgeContext.TemplateName(x.e), assigned = x.w.NumberOfAssignedWorkers, desired = x.w.DesiredWorkers, max = x.w.MaxWorkers,
        workerType = x.e.GetComponent<WorkplaceWorkerType>()?.WorkerType, priority = x.e.GetComponent<WorkplacePriority>()?.Priority.ToString(), paused = x.e.GetComponent<Timberborn.Buildings.PausableBuilding>()?.Paused }).ToList();
  }

  public class IdleStaffedQ : Query<DistrictArg> {
    public override string Name => "buildings.idleStaffed"; public override string Cost => "medium";
    public override string Description => "Finished, unpaused workplaces that have assigned workers but cannot currently operate. Reasons come from the game's own active statuses (priority, notifying, or alert) and component state (BlockableObject blocked, WaterInput not underwater). No template-name lists.";
    public override string[] Tags => new[] { "core", "buildings", "population" };
    public override object Example => new { };
    protected override object Get(DistrictArg a, BridgeContext c) {
      var water = c.TryGet<IThreadSafeWaterMap>();
      var items = new List<object>();
      foreach (var e in c.Entities()) {
        var w = e.GetComponent<Workplace>();
        if (!w || !Bld.Finished(e) || w.NumberOfAssignedWorkers <= 0) continue;
        if (a.District != null && GameState.DistrictOf(e) != a.District) continue;
        var paused = e.GetComponent<Timberborn.Buildings.PausableBuilding>();
        if (paused && paused.Paused) continue;
        var reasons = new List<string>();
        var statuses = new List<object>();
        var sub = e.GetComponent<StatusSubject>();
        if (sub) {
          foreach (var st in sub.ActiveStatuses) {
            if (!st.IsActive) continue;
            statuses.Add(new { text = st.StatusDescription, alert = st.AlertDescription, priority = st.IsPriorityStatus, notifying = st.IsNotifying });
            if ((st.IsPriorityStatus || st.IsNotifying || st.ShowAlert) && !string.IsNullOrEmpty(st.StatusDescription))
              reasons.Add(st.StatusDescription);
          }
        }
        var blockable = e.GetComponent<BlockableObject>();
        bool blocked = blockable && !blockable.IsUnblocked;
        if (blocked) reasons.Add("blocked");
        object intake = null;
        var input = e.GetComponent<WaterInput>();
        if (input) {
          var tile = input.Coordinates;
          float depth = 0;
          try { if (water != null) depth = water.WaterDepth(tile); } catch { }
          bool under = false;
          try { under = input.IsUnderwater; } catch { }
          intake = new { x = tile.x, y = tile.y, z = tile.z, depth = Json.R(depth, 2), underwater = under };
          if (!under) reasons.Add("noWaterAtIntake");
        }
        if (reasons.Count == 0) continue;
        var ws = e.GetComponent<Workshop>();
        items.Add(new {
          id = BridgeContext.Id(e), template = BridgeContext.TemplateName(e), coords = BridgeContext.Coords(e),
          assigned = w.NumberOfAssignedWorkers, desired = w.DesiredWorkers, working = ws ? ws.NumberOfWorkersWorking : (int?)null,
          blocked, reasons, statuses, intake
        });
      }
      return new { count = items.Count, items,
        note = "These workplaces are holding workers but cannot operate. Pause them (building.setPaused) to free the workers, especially when labor is short." };
    }
  }

  public class HousingQ : Query<DistrictArg> {
    public override string Name => "housing"; public override string Description => "Dwellings with occupants and beds. totals.occupied/free/beds match summary.beds (MaxBeavers). adultSlotsPreferred is the adult/child split and can be lower than adults in the house.";
    public override string[] Tags => new[] { "population" };
    protected override object Get(DistrictArg a, BridgeContext c) {
      var l = c.Entities().Where(e => e.GetComponent<Dwelling>() && Bld.Finished(e) && (a.District == null || GameState.DistrictOf(e) == a.District)).Select(e => (e, d: e.GetComponent<Dwelling>())).ToList();
      // AdultSlots is the preferred adult count (e.g. Lodge 2); MaxBeavers is the real bed count the summary uses (Lodge 3). Adults can exceed AdultSlots up to MaxBeavers.
      return new {
        totals = new {
          occupied = l.Sum(x => x.d.NumberOfDwellers), free = l.Sum(x => x.d.MaxBeavers - x.d.NumberOfDwellers), beds = l.Sum(x => x.d.MaxBeavers),
          adults = l.Sum(x => x.d.NumberOfAdultDwellers), adultSlotsPreferred = l.Sum(x => x.d.AdultSlots),
          children = l.Sum(x => x.d.NumberOfChildDwellers), childSlots = l.Sum(x => x.d.ChildSlots)
        },
        note = "beds/occupied/free match summary.beds (MaxBeavers). adultSlotsPreferred is the game's adult/child split (Lodges: 2 adult + 1 child) and can be lower than adults living there.",
        items = l.Select(x => new { id = BridgeContext.Id(x.e), template = BridgeContext.TemplateName(x.e), adults = x.d.NumberOfAdultDwellers, children = x.d.NumberOfChildDwellers, occupied = x.d.NumberOfDwellers, beds = x.d.MaxBeavers, free = x.d.MaxBeavers - x.d.NumberOfDwellers, adultSlotsPreferred = x.d.AdultSlots, childSlots = x.d.ChildSlots, overpopulatedByAdults = x.d.OverpopulatedByAdults }).ToList()
      };
    }
  }

  public class ConstructionQ : Query<DistrictArg> {
    public override string Name => "construction.sites"; public override string Cost => "medium";
    public override string Description => "Unfinished construction sites with progress, priority and missing materials.";
    public override string[] Tags => new[] { "buildings" };
    protected override object Get(DistrictArg a, BridgeContext c) => c.Entities().Where(e => { var b = e.GetComponent<BlockObject>(); return b && b.IsUnfinished && e.GetComponent<ConstructionSite>(); })
      .Where(e => a.District == null || GameState.DistrictOf(e) == a.District).Select(e => {
        var cs = e.GetComponent<ConstructionSite>();
        return new { id = BridgeContext.Id(e), template = BridgeContext.TemplateName(e), coords = BridgeContext.Coords(e), progress = Json.R(cs.BuildTimeProgress), priority = e.GetComponent<BuilderPrioritizable>()?.Priority.ToString(),
          missing = Bld.MissingMaterials(cs), statuses = Bld.Statuses(e) };
      }).ToList();
  }

  public class StorageQ : Query<StorageQ.In> {
    public class In { [EntityId] public string District { get; set; } public string Good { get; set; } }
    public override string Name => "storage"; public override string Cost => "medium";
    public override string Description => "Stockpiles/warehouses/tanks with allowed good, amount, capacity and mode (accept|empty|obtain|supply).";
    public override string[] Tags => new[] { "economy", "buildings" };
    protected override object Get(In a, BridgeContext c) => c.Entities().Where(e => e.GetComponent<Stockpile>() && Bld.Finished(e) && (a.District == null || GameState.DistrictOf(e) == a.District)).Select(e => {
      var sp = e.GetComponent<Stockpile>(); var sga = e.GetComponent<SingleGoodAllower>(); var pr = e.GetComponent<StockpilePriority>();
      return new { id = BridgeContext.Id(e), template = BridgeContext.TemplateName(e), goodType = sp.WhitelistedGoodType, good = sga ? sga.AllowedGood : null, amount = sp.Inventory?.TotalAmountInStock, capacity = sp.MaxCapacity,
        mode = pr ? (pr.IsEmptyActive ? "empty" : pr.IsObtainActive ? "obtain" : pr.IsSupplyActive ? "supply" : "accept") : null };
    }).Where(x => a.Good == null || x.good == a.Good).ToList();
  }

  public class ManufactoriesQ : Query<DistrictArg> {
    public override string Name => "manufactories"; public override string Cost => "medium";
    public override string Description => "Production buildings with current recipe, available recipes, progress, workers working, statuses.";
    public override string[] Tags => new[] { "economy", "buildings" };
    protected override object Get(DistrictArg a, BridgeContext c) => c.Entities().Where(e => e.GetComponent<Manufactory>() && Bld.Finished(e) && (a.District == null || GameState.DistrictOf(e) == a.District)).Select(e => {
      var m = e.GetComponent<Manufactory>(); var ws = e.GetComponent<Workshop>();
      return new { id = BridgeContext.Id(e), template = BridgeContext.TemplateName(e), recipe = m.CurrentRecipe?.Id, recipes = m.ProductionRecipes.Select(r => r.Id).ToList(), progress = Json.R(m.ProductionProgress), working = ws ? ws.NumberOfWorkersWorking : 0, statuses = Bld.Statuses(e) };
    }).ToList();
  }

  public class WaterStructuresQ : Query<WaterStructuresQ.In> {
    public class In { [Doc("axis-aligned area as 4 integers [x0,y0,x1,y1] (not a 3D box). When set, paths/levees/dams in those cells are included unless includePaths is false. Use includeNatural for trees, bushes and crops (or call nature.list). For a single cell, entity.at returns every entity.")] public int[] Bbox { get; set; } }
    public override string Name => "water.structures"; public override string Cost => "medium";
    public override string Description => "Floodgates, valves, pumps, regulators with their settings.";
    public override string[] Tags => new[] { "water" };
    protected override object Get(In a, BridgeContext c) => c.Entities().Where(e => (e.GetComponent<Floodgate>() || e.GetComponent<FillValve>() || e.GetComponent<ThrottlingValve>() || e.GetComponent<WaterMover>() || e.GetComponent<WaterSourceRegulator>()) && Bld.InBox(e.GetComponent<BlockObject>(), a.Bbox))
      .Select(e => {
        var fg = e.GetComponent<Floodgate>(); var wm = e.GetComponent<WaterMover>(); var fv = e.GetComponent<FillValve>(); var tv = e.GetComponent<ThrottlingValve>(); var rg = e.GetComponent<WaterSourceRegulator>();
        return new { id = BridgeContext.Id(e), template = BridgeContext.TemplateName(e), coords = BridgeContext.Coords(e), finished = Bld.Finished(e),
          kind = fg ? "floodgate" : fv ? "fillValve" : tv ? "throttlingValve" : wm ? "pump" : "regulator",
          height = fg ? Json.R(fg.Height, 2) : (float?)null, maxHeight = fg ? fg.MaxHeight : (int?)null, synchronized = fg ? fg.IsSynchronized : (bool?)null,
          flowRate = wm ? Json.R(wm.FlowRate, 2) : (float?)null, targetHeight = fv ? Json.R(fv.TargetHeight, 2) : (float?)null, outflowLimit = tv ? Json.R(tv.OutflowLimit, 2) : (float?)null,
          regulator = rg ? (rg.OpenMode ? "open" : rg.ClosedMode ? "closed" : "automated") : null };
      }).ToList();
  }

  public class EntityAtQ : Query<EntityAtQ.In> {
    public class In {
      [Req] public int X { get; set; }
      [Req] public int Y { get; set; }
      [Doc("height (z). Omit to list every entity in the column (all z at this x,y).")] public int? Z { get; set; }
    }
    public override string Name => "entity.at"; public override string Description => "Every entity in a map cell (or the whole column if z is omitted): buildings, paths, trees, bushes, construction sites.";
    public override string[] Tags => new[] { "core", "map", "buildings" };
    protected override object Get(In a, BridgeContext c) {
      var bs = c.Get<IBlockService>();
      var cells = new List<Vector3Int>();
      if (a.Z.HasValue) cells.Add(new Vector3Int(a.X, a.Y, a.Z.Value));
      else { int zMax = bs.Size.z; for (int z = 0; z < zMax; z++) cells.Add(new Vector3Int(a.X, a.Y, z)); }
      var seen = new HashSet<string>(); var items = new List<object>();
      foreach (var cell in cells) {
        if (!bs.Contains(cell)) continue;
        var path = bs.GetPathObjectAt(cell);
        foreach (var o in bs.GetStackedObjectsWithUndergroundAt(cell)) Add(o, cell, path);
        foreach (var o in bs.GetObjectsAt(cell)) Add(o, cell, path);
      }
      void Add(BlockObject o, Vector3Int cell, BlockObject path) {
        if (!o) return; var id = BridgeContext.Id(o); if (string.IsNullOrEmpty(id) || !seen.Add(id)) return;
        items.Add(new { id, template = BridgeContext.TemplateName(o), name = BridgeContext.DisplayName(o), coords = new[] { o.Coordinates.x, o.Coordinates.y, o.Coordinates.z }, at = new[] { cell.x, cell.y, cell.z },
          finished = o.IsFinished, isPath = path && path == o, isNatural = Bld.IsNatural(o), isBuilding = (bool)o.GetComponent<Building>() });
      }
      return new { x = a.X, y = a.Y, z = a.Z, count = items.Count, items };
    }
  }
}

