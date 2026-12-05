using System;
using System.Collections.Generic;
using System.Linq;
using Mudit.TimberMind.Core;
using Timberborn.AutomationBuildings;
using Timberborn.BuilderPrioritySystem;
using Timberborn.Buildings;
using Timberborn.Demolishing;
using Timberborn.EntityNaming;
using Timberborn.EntitySystem;
using Timberborn.Fields;
using Timberborn.Forestry;
using Timberborn.Hauling;
using Timberborn.InventorySystem;
using Timberborn.PowerManagement;
using Timberborn.PrioritySystem;
using Timberborn.StockpilePrioritySystem;
using Timberborn.Stockpiles;
using Timberborn.WaterBuildings;
using Timberborn.WaterSourceSystem;
using Timberborn.WorkSystem;
using Timberborn.Workshops;
using Timberborn.BlockSystem;

namespace Mudit.TimberMind.Capabilities {
  static class Each {
    /// <summary>Apply to each id; per-id errors are reported, not thrown. Validation (check) runs in dry-run too.</summary>
    public static object Do<T>(BridgeContext c, IdsArg ids, bool dry, Func<T, EntityComponent, object> check, Action<T, EntityComponent> apply) where T : class {
      var res = new List<object>(); int changed = 0;
      foreach (var id in ids.All()) {
        try {
          var e = c.Entity(id); var comp = e.GetComponent<T>();
          if (comp == null) { res.Add(new { id, ok = false, code = "wrong_entity", reason = $"{BridgeContext.TemplateName(e)} has no {typeof(T).Name}" }); continue; }
          var before = check?.Invoke(comp, e);
          if (!dry) { apply(comp, e); changed++; }
          res.Add(new { id, template = BridgeContext.TemplateName(e), ok = true, before });
        } catch (BridgeException be) { res.Add(new { id, ok = false, code = be.Code, reason = be.Message }); }
      }
      return new { dryRun = dry, changed, results = res };
    }
  }

  public abstract class EntityAction<TIn> : GameAction<TIn> where TIn : class, new() { public override bool SupportsDryRun => true; }

  public class SetPausedA : EntityAction<SetPausedA.In> {
    public class In : IdsArg { [Req] public bool Paused { get; set; } }
    public override string Name => "building.setPaused"; public override string Description => "Pause or resume buildings (frees/reassigns workers, stops consumption).";
    public override string[] Tags => new[] { "core", "buildings" };
    protected override object Run(In a, BridgeContext c, bool dry) => Each.Do<PausableBuilding>(c, a, dry, (p, e) => { if (!p.IsPausable()) throw new BridgeException(409, "invalid_state", "not pausable"); return new { paused = p.Paused }; }, (p, e) => { if (a.Paused) p.Pause(); else p.Resume(); });
  }
  public class BuildPriorityA : EntityAction<BuildPriorityA.In> {
    public class In : IdsArg { [Req] public Priority Priority { get; set; } }
    public override string Name => "building.setBuildPriority"; public override string Description => "Construction priority of sites (VeryLow..VeryHigh).";
    public override string[] Tags => new[] { "core", "build" };
    protected override object Run(In a, BridgeContext c, bool dry) => Each.Do<BuilderPrioritizable>(c, a, dry, (p, e) => new { priority = p.Priority.ToString() }, (p, e) => p.SetPriority(a.Priority));
  }
  public class WorkPriorityA : EntityAction<BuildPriorityA.In> {
    public override string Name => "building.setWorkPriority"; public override string Description => "Workplace priority: who gets workers first (VeryLow..VeryHigh).";
    public override string[] Tags => new[] { "core", "buildings", "population" };
    protected override object Run(BuildPriorityA.In a, BridgeContext c, bool dry) => Each.Do<WorkplacePriority>(c, a, dry, (p, e) => new { priority = p.Priority.ToString() }, (p, e) => p.SetPriority(a.Priority));
  }
  public class HaulPriorityA : EntityAction<HaulPriorityA.In> {
    public class In : IdsArg { [Req] public bool Prioritized { get; set; } }
    public override string Name => "building.setHaulPriority"; public override string Description => "Haulers prioritize delivering to/from this building.";
    public override string[] Tags => new[] { "buildings" };
    protected override object Run(In a, BridgeContext c, bool dry) => Each.Do<HaulPrioritizable>(c, a, dry, (p, e) => new { prioritized = p.Prioritized }, (p, e) => p.Prioritized = a.Prioritized);
  }
  public class SetWorkersA : EntityAction<SetWorkersA.In> {
    public class In : IdsArg { [Req, Bounds(0, 100)] public int Desired { get; set; } }
    public override string Name => "building.setWorkers"; public override string Description => "Set desired workers (1..max) like pressing +/- in the workplace panel. desired=0 is rejected; pause the workplace with building.setPaused instead.";
    public override string[] Tags => new[] { "core", "population" };
    protected override object Run(In a, BridgeContext c, bool dry) {
      // The game clamps DecreaseDesiredWorkers at 1; desired=0 was a silent no-op.
      if (a.Desired < 1) throw new BridgeException(400, "out_of_range", "desired workers must be at least 1; the game will not set 0. To idle a workplace, use building.setPaused {paused:true}.");
      var res = new List<object>(); int changed = 0;
      foreach (var id in a.All()) {
        try {
          var e = c.Entity(id); var w = e.GetComponent<Workplace>();
          if (w == null) { res.Add(new { id, ok = false, code = "wrong_entity", reason = $"{BridgeContext.TemplateName(e)} has no Workplace" }); continue; }
          if (a.Desired > w.MaxWorkers) throw new BridgeException(400, "out_of_range", $"desired {a.Desired} > max {w.MaxWorkers}");
          int before = w.DesiredWorkers;
          if (!dry) { int guard = 0; while (w.DesiredWorkers < a.Desired && guard++ < 200) w.IncreaseDesiredWorkers(); while (w.DesiredWorkers > a.Desired && guard++ < 400) w.DecreaseDesiredWorkers(); changed++; }
          int after = dry ? a.Desired : w.DesiredWorkers;
          bool clamped = after != a.Desired;
          res.Add(new { id, template = BridgeContext.TemplateName(e), ok = true, before, desired = after, max = w.MaxWorkers, min = 1, clamped, note = clamped ? "the game clamped desired workers (minimum 1, maximum max)" : (object)null });
        } catch (BridgeException be) { res.Add(new { id, ok = false, code = be.Code, reason = be.Message }); }
      }
      return new { dryRun = dry, changed, results = res };
    }
  }
  public class SetWorkerTypeA : EntityAction<SetWorkerTypeA.In> {
    public class In : IdsArg { [Req, OneOf("Beaver", "Bot")] public string WorkerType { get; set; } }
    public override string Name => "building.setWorkerType"; public override string Description => "Beaver or Bot workers for a workplace (bot type may need unlocking).";
    public override string[] Tags => new[] { "population" };
    protected override object Run(In a, BridgeContext c, bool dry) => Each.Do<WorkplaceWorkerType>(c, a, dry, (w, e) => {
      var wu = c.TryGet<WorkplaceUnlockingService>(); var ut = new UnlockableWorkerType(BridgeContext.TemplateName(e), a.WorkerType);
      if (wu != null && wu.GetUnlockCost(ut) > 0 && !wu.Unlocked(ut)) throw new BridgeException(409, "locked", $"worker type {a.WorkerType} locked here (cost {wu.GetUnlockCost(ut)}); use unlock.workerType");
      return new { workerType = w.WorkerType }; }, (w, e) => w.SetWorkerType(a.WorkerType));
  }
  public class RenameA : EntityAction<RenameA.In> {
    public class In { [Req, EntityId] public string Id { get; set; } [Req] public string Name { get; set; } }
    public override string Name => "building.rename"; public override string Description => "Rename an entity (district, beaver, building with a name).";
    public override string[] Tags => new[] { "buildings" };
    protected override object Run(In a, BridgeContext c, bool dry) { if (a.Name.Length > 64) throw new BridgeException(400, "out_of_range", "name too long"); var n = c.Comp<NamedEntity>(a.Id); var b = n.EntityName; if (!dry) n.SetEntityName(a.Name); return Ok.Of(dry, new { before = b, after = a.Name }, a.Id); }
  }

  public class FloodgateA : EntityAction<FloodgateA.In> {
    public class In : IdsArg {
      [Bounds(0, 10), Doc("gate height in blocks, 0..maxHeight, step 0.05 (0 = fully open/lowest)")] public float? Height { get; set; }
      [Bounds(0, 10)] public float? AutomationHeight { get; set; }
      [Doc("sync with adjacent gates (default true in game)")] public bool? Synchronize { get; set; }
    }
    public override string Name => "floodgate.set"; public override string Description => "Set floodgate height (and automation height / sync). Key tool for holding water before droughts and blocking badtide.";
    public override string[] Tags => new[] { "core", "water" };
    protected override object Run(In a, BridgeContext c, bool dry) {
      if (a.Height == null && a.AutomationHeight == null && a.Synchronize == null) throw new BridgeException(400, "missing_field", "give height, automationHeight or synchronize");
      return Each.Do<Floodgate>(c, a, dry, (f, e) => {
        if (a.Height > f.MaxHeight || a.AutomationHeight > f.MaxHeight) throw new BridgeException(400, "out_of_range", $"max height is {f.MaxHeight}");
        return new { height = Json.R(f.Height, 2), maxHeight = f.MaxHeight, synchronized = f.IsSynchronized }; },
        (f, e) => { float Snap(float v) => (float)Math.Round(v / 0.05f) * 0.05f;
          if (a.Synchronize.HasValue) f.ToggleSynchronization(a.Synchronize.Value);
          if (a.Height.HasValue) f.SetHeightAndSynchronize(Snap(a.Height.Value));
          if (a.AutomationHeight.HasValue) f.SetAutomationHeightAndSynchronize(Snap(a.AutomationHeight.Value)); });
    }
  }
  public class FillValveA : EntityAction<FillValveA.In> {
    public class In : IdsArg { public float? TargetHeight { get; set; } public bool? TargetEnabled { get; set; } public float? AutomationTargetHeight { get; set; } public bool? AutomationEnabled { get; set; } public bool? Synchronize { get; set; } }
    public override string Name => "fillValve.set"; public override string Description => "Fill valve target height / enabled / automation / sync.";
    public override string[] Tags => new[] { "water" };
    protected override object Run(In a, BridgeContext c, bool dry) => Each.Do<FillValve>(c, a, dry, (f, e) => new { targetHeight = f.TargetHeight, enabled = f.TargetHeightEnabled, max = f.MaxTargetHeight }, (f, e) => {
      if (a.Synchronize.HasValue) f.ToggleSynchronization(a.Synchronize.Value);
      if (a.TargetEnabled.HasValue) f.SetTargetHeightEnabledAndSynchronize(a.TargetEnabled.Value);
      if (a.TargetHeight.HasValue) f.SetTargetHeightAndSynchronize(a.TargetHeight.Value);
      if (a.AutomationEnabled.HasValue) f.SetAutomationTargetHeightEnabledAndSynchronize(a.AutomationEnabled.Value);
      if (a.AutomationTargetHeight.HasValue) f.SetAutomationTargetHeightAndSynchronize(a.AutomationTargetHeight.Value); });
  }
  public class PumpA : EntityAction<PumpA.In> {
    public class In : IdsArg { [Bounds(0, 1000)] public float? FlowRate { get; set; } [Doc("move clean water")] public bool? Clean { get; set; } [Doc("move contaminated water")] public bool? Contaminated { get; set; } }
    public override string Name => "pump.set"; public override string Description => "Water mover/pump flow rate and which water (clean/contaminated) it moves.";
    public override string[] Tags => new[] { "water" };
    protected override object Run(In a, BridgeContext c, bool dry) => Each.Do<WaterMover>(c, a, dry, (w, e) => { if (a.FlowRate > w.MaxFlowRate) throw new BridgeException(400, "out_of_range", $"max flow {w.MaxFlowRate}"); return new { flowRate = w.FlowRate, clean = w.CleanWaterMovement, contaminated = w.ContaminatedWaterMovement }; }, (w, e) => {
      if (a.FlowRate.HasValue) w.SetFlowRate(a.FlowRate.Value); if (a.Clean.HasValue) w.CleanWaterMovement = a.Clean.Value; if (a.Contaminated.HasValue) w.ContaminatedWaterMovement = a.Contaminated.Value; });
  }
  public class RegulatorA : EntityAction<ModeIn> {
    public override string Name => "regulator.setMode"; public override string Description => "Water source regulator (badwater/water source cap): open | closed | automated.";
    public override string[] Tags => new[] { "water" };
    protected override object Run(ModeIn a, BridgeContext c, bool dry) => Each.Do<WaterSourceRegulator>(c, a, dry, (r, e) => new { open = r.IsOpen }, (r, e) => { if (a.Mode == "open") r.Open(); else if (a.Mode == "closed") r.Close(); else r.Automate(); });
  }
  public class ModeIn : IdsArg { [Req, OneOf("open", "closed", "automated")] public string Mode { get; set; } }
  public class GateA : EntityAction<ModeIn> {
    public override string Name => "gate.setMode"; public override string Description => "Path gate: open | closed | automated.";
    public override string[] Tags => new[] { "automation" };
    protected override object Run(ModeIn a, BridgeContext c, bool dry) => Each.Do<Gate>(c, a, dry, (g, e) => new { open = g.OpenMode }, (g, e) => { if (a.Mode == "open") g.Open(); else if (a.Mode == "closed") g.Close(); else g.Automate(); });
  }
  public class LeverA : EntityAction<LeverA.In> {
    public class In : IdsArg { public bool? On { get; set; } public bool? SpringReturn { get; set; } public bool? Pinned { get; set; } }
    public override string Name => "lever.set"; public override string Description => "Switch a lever on/off, spring return, pinned.";
    public override string[] Tags => new[] { "automation" };
    protected override object Run(In a, BridgeContext c, bool dry) => Each.Do<Lever>(c, a, dry, (l, e) => new { on = l.IsOn }, (l, e) => { if (a.SpringReturn.HasValue) l.SetSpringReturn(a.SpringReturn.Value); if (a.Pinned.HasValue) l.SetPinned(a.Pinned.Value); if (a.On.HasValue) l.SwitchState(a.On.Value); });
  }
  public class ClutchA : EntityAction<ClutchA.In> {
    public class In : IdsArg { [Req] public ClutchMode Mode { get; set; } }
    public override string Name => "clutch.setMode"; public override string Description => "Clutch: Engaged | Disengaged | Automated (cut power to a part of the network).";
    public override string[] Tags => new[] { "power" };
    protected override object Run(In a, BridgeContext c, bool dry) => Each.Do<Clutch>(c, a, dry, (x, e) => new { mode = x.Mode.ToString() }, (x, e) => x.SetMode(a.Mode));
  }

  public class RecipeA : EntityAction<RecipeA.In> {
    public class In : IdsArg { [Doc("recipe id from building.get/manufactories; null or empty = no recipe")] public string Recipe { get; set; } }
    public override string Name => "manufactory.setRecipe"; public override string Description => "Choose what a production building makes.";
    public override string[] Tags => new[] { "core", "economy" };
    protected override object Run(In a, BridgeContext c, bool dry) => Each.Do<Manufactory>(c, a, dry, (m, e) => {
      if (!string.IsNullOrEmpty(a.Recipe) && !m.ProductionRecipes.Any(r => r.Id == a.Recipe)) throw new BridgeException(400, "bad_enum", $"recipe '{a.Recipe}' not available here; options: {string.Join(", ", m.ProductionRecipes.Select(r => r.Id))}");
      return new { recipe = m.CurrentRecipe?.Id }; },
      (m, e) => m.SetRecipe(string.IsNullOrEmpty(a.Recipe) ? null : m.ProductionRecipes.First(r => r.Id == a.Recipe)));
  }
  public class StockpileGoodA : EntityAction<StockpileGoodA.In> {
    public class In : IdsArg { [Doc("good id; null/empty = clear")] public string Good { get; set; } }
    public override string Name => "stockpile.setGood"; public override string Description => "Which good a single-good storage (warehouse, pile, tank) holds.";
    public override string[] Tags => new[] { "economy" };
    protected override object Run(In a, BridgeContext c, bool dry) {
      if (!string.IsNullOrEmpty(a.Good)) GameState.Good(c, a.Good);
      return Each.Do<SingleGoodAllower>(c, a, dry, (s, e) => {
        var sp = e.GetComponent<Stockpile>(); if (sp && !string.IsNullOrEmpty(a.Good)) { var gt = c.Get<Timberborn.Goods.IGoodService>().GetGood(a.Good).GoodType; if (sp.WhitelistedGoodType != null && gt != sp.WhitelistedGoodType) throw new BridgeException(400, "bad_enum", $"{a.Good} is {gt}; this storage holds {sp.WhitelistedGoodType}"); }
        return new { good = s.AllowedGood }; }, (s, e) => { if (string.IsNullOrEmpty(a.Good)) s.Disallow(); else s.Allow(a.Good); });
    }
  }
  public class StockpileModeA : EntityAction<StockpileModeA.In> {
    public class In : IdsArg { [Req, OneOf("accept", "empty", "obtain", "supply")] public string Mode { get; set; } }
    public override string Name => "stockpile.setMode"; public override string Description => "Storage mode: accept (normal), empty, obtain (pull from others), supply (push to others).";
    public override string[] Tags => new[] { "economy" };
    protected override object Run(In a, BridgeContext c, bool dry) => Each.Do<StockpilePriority>(c, a, dry, (p, e) => new { mode = p.IsEmptyActive ? "empty" : p.IsObtainActive ? "obtain" : p.IsSupplyActive ? "supply" : "accept" },
      (p, e) => { switch (a.Mode) { case "accept": p.Accept(); break; case "empty": p.Empty(); break; case "obtain": p.Obtain(); break; default: p.Supply(); break; } });
  }
  public class ForesterA : EntityAction<BoolIn> {
    public override string Name => "forester.setReplantDead"; public override string Description => "Forester replants dead trees.";
    public override string[] Tags => new[] { "nature" };
    protected override object Run(BoolIn a, BridgeContext c, bool dry) => Each.Do<Forester>(c, a, dry, (f, e) => new { value = f.ReplantDeadTrees }, (f, e) => f.SetReplantDeadTrees(a.Value));
  }
  public class BoolIn : IdsArg { [Req] public bool Value { get; set; } }
  public class FarmhouseA : EntityAction<BoolIn> {
    public override string Name => "farmhouse.setPrioritizePlanting"; public override string Description => "Farmhouse prioritizes planting over harvesting.";
    public override string[] Tags => new[] { "nature", "food" };
    protected override object Run(BoolIn a, BridgeContext c, bool dry) => Each.Do<FarmHouse>(c, a, dry, (f, e) => new { value = f.PlantingPrioritized }, (f, e) => { if (a.Value) f.PrioritizePlanting(); else f.UnprioritizePlanting(); });
  }
  public class DemolishA : EntityAction<BoolIn> {
    public override string Name => "demolish.mark"; public override string Description => "Mark (value=true) or unmark ruins/natural resources for demolition.";
    public override string[] Tags => new[] { "nature", "build" };
    protected override object Run(BoolIn a, BridgeContext c, bool dry) => Each.Do<Demolishable>(c, a, dry, (d, e) => new { marked = d.IsMarked }, (d, e) => { if (a.Value) d.Mark(); else d.Unmark(); });
  }
  public class ConstructionDeliveryA : EntityAction<ConstructionDeliveryA.In> {
    public class In : IdsArg { [Req] public bool Enabled { get; set; } }
    public override string Name => "construction.setDeliveryEnabled"; public override string Description => "Allow/stop material delivery and building on a construction site (the site's pause button).";
    public override string[] Tags => new[] { "build" };
    protected override object Run(In a, BridgeContext c, bool dry) => Each.Do<BuilderPrioritizable>(c, a, dry, (b, e) => { var bo = e.GetComponent<BlockObject>(); if (bo && bo.IsFinished) throw new BridgeException(409, "invalid_state", "already finished"); return new { enabled = b.Enabled }; },
      (b, e) => { var inv = e.GetComponent<Timberborn.ConstructionSites.ConstructionSite>()?.Inventory; if (a.Enabled) { b.Enable(); inv?.Enable(); } else { b.Disable(); inv?.Disable(); } });
  }
}
