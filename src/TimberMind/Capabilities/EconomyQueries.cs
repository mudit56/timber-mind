using System;
using System.Collections.Generic;
using System.Linq;
using Mudit.TimberMind.Core;
using Timberborn.BlockSystem;
using Timberborn.Buildings;
using Timberborn.DistributionSystem;
using Timberborn.EntitySystem;
using Timberborn.GameDistricts;
using Timberborn.Goods;
using Timberborn.Localization;
using Timberborn.ResourceCountingSystem;
using Timberborn.ScienceSystem;
using Timberborn.TemplateSystem;
using Timberborn.WorkSystem;
using Timberborn.Workshops;
using Timberborn.DwellingSystem;
using Timberborn.Characters;
using Timberborn.NeedSystem;
using Timberborn.Wellbeing;
using Timberborn.BeaverContaminationSystem;

namespace Mudit.TimberMind.Capabilities {
  public class GoodsArg { [Doc("good ids; omit for all")] public string[] Goods { get; set; } }
  public class DistrictGoodsArg { [EntityId, Doc("district center id; if omitted and there is exactly one district, that one is used")] public string District { get; set; } [Doc("good ids; omit for all")] public string[] Goods { get; set; } }

  public class GoodsSpecQ : Query<NoInput> {
    public override string Name => "specs.goods"; public override string Cost => "medium";
    public override string Description => "All goods in this faction: id, name, type, group, weight, and which need they satisfy (Hunger/Thirst/...).";
    public override string[] Tags => new[] { "specs", "economy" };
    protected override object Get(NoInput a, BridgeContext c) => GameState.Goods(c).Select(id => { var g = c.Get<IGoodService>().GetGood(id);
      return new { id, name = g.DisplayName?.Value, type = g.GoodType, group = g.GoodGroupId, weight = g.Weight, effects = g.ConsumptionEffects.Select(x => new { need = x.NeedId, points = x.Points }).ToList() }; }).ToList();
  }
  public class StocksGlobalQ : Query<GoodsArg> {
    public override string Name => "stocks.global"; public override string Description => "Global stock per good: available, all, capacity, fillRate, underProcessing.";
    public override string[] Tags => new[] { "core", "economy" };
    protected override object Get(GoodsArg a, BridgeContext c) { foreach (var g in a.Goods ?? new string[0]) GameState.Good(c, g); return GameState.Stocks(c, a.Goods ?? GameState.Goods(c).ToArray(), null); }
  }
  public class DistrictStocksQ : Query<DistrictGoodsArg> {
    public override string Name => "district.stocks"; public override string Description => "Stock per good within one district.";
    public override string[] Tags => new[] { "economy" };
    protected override object Get(DistrictGoodsArg a, BridgeContext c) { foreach (var g in a.Goods ?? new string[0]) GameState.Good(c, g); return GameState.Stocks(c, a.Goods ?? GameState.Goods(c).ToArray(), GameState.DistrictOrOnly(c, a.District)); }
  }
  public class GoodsBalanceQ : Query<DistrictGoodsArg> {
    public override string Name => "district.goodsBalance"; public override string Description => "Production and consumption per good recorded by the district (current sampling window) and net.";
    public override string[] Tags => new[] { "core", "economy", "survival" };
    protected override object Get(DistrictGoodsArg a, BridgeContext c) {
      var dc = GameState.DistrictOrOnly(c, a.District); var b = dc.GetComponent<DistrictGoodsBalance>();
      if (!b) throw new BridgeException(409, "wrong_entity", "district has no goods balance");
      var d = new Dictionary<string, object>();
      foreach (var g in a.Goods ?? GameState.Goods(c).ToArray()) { GameState.Good(c, g); int p = b.GetProduction(g), q = b.GetConsumption(g); if (a.Goods != null || p != 0 || q != 0) d[g] = new { production = p, consumption = q, net = p - q }; }
      return d;
    }
  }
  public class DistrictsQ : Query<NoInput> {
    public override string Name => "districts.list"; public override string Description => "Districts: id, name, center coords, population, wellbeing, connected districts, default worker type.";
    public override string[] Tags => new[] { "core", "districts" };
    protected override object Get(NoInput a, BridgeContext c) {
      var conn = c.TryGet<DistrictConnections>();
      return GameState.Districts(c).Select(d => new { id = BridgeContext.Id(d), name = d.DistrictName, coords = d.CenterCoordinates, wellbeing = GameState.Wellbeing(c, d),
        connectedTo = conn?.GetDistrictsConnectedWith(d).Where(x => x != d).Select(x => BridgeContext.Id(x)).ToList(), defaultWorkerType = d.GetComponent<DistrictDefaultWorkerType>()?.WorkerType }).ToList();
    }
  }
  public class DistributionQ : Query<DistrictGoodsArg> {
    public override string Name => "district.distribution"; public override string Description => "Per-good import option (Disabled|Auto|Forced) and export threshold for a district.";
    public override string[] Tags => new[] { "districts", "economy" };
    protected override object Get(DistrictGoodsArg a, BridgeContext c) {
      var s = GameState.DistrictOrOnly(c, a.District).GetComponent<DistrictDistributionSetting>() ?? throw new BridgeException(409, "wrong_entity", "no distribution settings");
      return s.GoodDistributionSettings.Where(g => a.Goods == null || a.Goods.Contains(g.GoodId)).Select(g => new { good = g.GoodId, importOption = g.ImportOption.ToString(), exportThreshold = Json.R(g.ExportThreshold) }).ToList();
    }
  }
  public class RecipesQ : Query<NoInput> {
    public override string Name => "specs.recipes"; public override string Cost => "medium";
    public override string Description => "Every recipe: id, hours per cycle, ingredients, products, science, fuel.";
    public override string[] Tags => new[] { "specs", "economy" };
    protected override object Get(NoInput a, BridgeContext c) => c.Get<RecipeSpecService>().GetRecipes().Select(r => new { id = r.Id, hours = r.CycleDurationInHours,
      ingredients = r.Ingredients.Select(g => new { good = g.Id, amount = g.Amount }).ToList(), products = r.Products.Select(g => new { good = g.Id, amount = g.Amount }).ToList(),
      science = r.ProducedSciencePoints, fuel = r.Fuel, fuelCycles = r.CyclesFuelLasts }).ToList();
  }

  public static class Templates {
    public static IEnumerable<PlaceableBlockObjectSpec> All(BridgeContext c) => c.Get<TemplateService>().GetAll<PlaceableBlockObjectSpec>().Where(s => !s.DevModeTool && s.UsableWithCurrentFeatureToggles);
    public static string Name(PlaceableBlockObjectSpec s) => s.GetSpec<TemplateSpec>()?.TemplateName;
    public static PlaceableBlockObjectSpec Find(BridgeContext c, string template) {
      var all = c.Get<TemplateService>().GetAll<PlaceableBlockObjectSpec>().ToList();
      var s = all.FirstOrDefault(x => Name(x) == template) ?? all.FirstOrDefault(x => string.Equals(Name(x), template, StringComparison.OrdinalIgnoreCase));
      if (s == null) {
        var near = all.Select(Name).Where(n => n != null && n.IndexOf(template ?? "", StringComparison.OrdinalIgnoreCase) >= 0).Take(20).ToArray();
        throw new BridgeException(400, "bad_id", $"unknown template '{template}'", near.Length > 0 ? near : all.Select(Name).Take(50).ToArray());
      }
      if (s.DevModeTool && !TimberMindConfig.Current.allowDev) throw new BridgeException(403, "dev_disabled", $"{template} is a dev-mode tool");
      return s;
    }
    public static object Describe(BridgeContext c, PlaceableBlockObjectSpec s) {
      var loc = c.TryGet<ILoc>(); var bs = s.GetSpec<BuildingSpec>(); var bos = s.GetSpec<BlockObjectSpec>(); var ws = s.GetSpec<WorkplaceSpec>(); var ms = s.GetSpec<ManufactorySpec>();
      var lab = s.GetSpec<LabeledEntitySpec>(); var unl = c.TryGet<BuildingUnlockingService>();
      string name = null; try { name = lab != null && loc != null ? loc.T(lab.DisplayNameLocKey) : null; } catch { }
      return new { template = Name(s), name, toolGroup = s.ToolGroupId, order = s.ToolOrder, shape = s.ToolShape.ToString(), size = bos?.Size, flippable = bos?.Flippable,
        cost = bs?.BuildingCost.Select(g => new { good = g.Id, amount = g.Amount }).ToList(), scienceCost = bs?.ScienceCost ?? 0,
        unlocked = bs == null || unl == null || unl.Unlocked(bs), placeFinished = bs?.PlaceFinished,
        maxWorkers = ws?.MaxWorkers, workerType = ws?.DefaultWorkerType, recipes = ms?.ProductionRecipeIds.ToList() };
    }
  }

  public class TemplatesQ : Query<TemplatesQ.In> {
    public class In { [Doc("tool group id filter, e.g. Food, Wood, Water, Storage")] public string Group { get; set; } public bool? UnlockedOnly { get; set; } [Doc("substring match on template name")] public string Search { get; set; } }
    public override string Name => "specs.templates"; public override string Cost => "medium";
    public override string Description => "Everything you can place: template name (use in place), tool group, size, build cost, science cost, unlocked, workers, dwelling slots, recipes.";
    public override string[] Tags => new[] { "core", "specs", "build" };
    protected override object Get(In a, BridgeContext c) {
      var unl = c.TryGet<BuildingUnlockingService>();
      return Templates.All(c).Where(s => a.Group == null || s.ToolGroupId == a.Group)
        .Where(s => a.Search == null || (Templates.Name(s) ?? "").IndexOf(a.Search, StringComparison.OrdinalIgnoreCase) >= 0)
        .Where(s => a.UnlockedOnly != true || s.GetSpec<BuildingSpec>() == null || unl == null || unl.Unlocked(s.GetSpec<BuildingSpec>()))
        .OrderBy(s => s.ToolGroupId).ThenBy(s => s.ToolOrder).Select(s => Templates.Describe(c, s)).ToList();
    }
  }

  public class ScienceTreeQ : Query<NoInput> {
    public override string Name => "science.tree"; public override string Cost => "medium";
    public override string Description => "Locked/unlocked buildings with science cost and whether affordable now; worker-type (bot) unlocks.";
    public override string[] Tags => new[] { "science" };
    protected override object Get(NoInput a, BridgeContext c) {
      var u = c.Get<BuildingUnlockingService>(); var wu = c.TryGet<WorkplaceUnlockingService>();
      var b = Templates.All(c).Where(s => s.GetSpec<BuildingSpec>() != null && s.GetSpec<BuildingSpec>().ScienceCost > 0).Select(s => { var bs = s.GetSpec<BuildingSpec>();
        return new { template = Templates.Name(s), toolGroup = s.ToolGroupId, scienceCost = bs.ScienceCost, unlocked = u.Unlocked(bs), affordable = u.Unlockable(bs) }; }).OrderBy(x => x.unlocked).ThenBy(x => x.scienceCost).ToList();
      var w = new List<object>();
      if (wu != null) foreach (var s in Templates.All(c)) { var ws = s.GetSpec<WorkplaceSpec>(); if (ws == null) continue;
        foreach (var cost in ws.WorkerTypeUnlockCosts) { var ut = new UnlockableWorkerType(Templates.Name(s), cost.WorkerType); w.Add(new { template = Templates.Name(s), workerType = cost.WorkerType, cost = cost.ScienceCost, unlocked = wu.Unlocked(ut) }); } }
      return new { science = c.Get<ScienceService>().SciencePoints, buildings = b, workerTypes = w };
    }
  }

  public class EnumsQ : Query<NoInput> {
    public override string Name => "enums"; public override string Description => "Allowed enum values used by actions.";
    public override string[] Tags => new[] { "specs" }; public override bool MainThread => false;
    protected override object Get(NoInput a, BridgeContext c) => new {
      priority = Enum.GetNames(typeof(Timberborn.PrioritySystem.Priority)), orientation = Enum.GetNames(typeof(Timberborn.Coordinates.Orientation)),
      importOption = Enum.GetNames(typeof(ImportOption)), clutchMode = Enum.GetNames(typeof(Timberborn.PowerManagement.ClutchMode)),
      stockpileMode = new[] { "accept", "empty", "obtain", "supply" }, gateMode = new[] { "open", "closed", "automated" }, workerType = new[] { "Beaver", "Bot" }, speed = new[] { 0, 1, 2, 3 }
    };
  }

  public class CharactersQ : Query<CharactersQ.In> {
    public class In {
      [EntityId] public string District { get; set; }
      [OneOf("beaver", "child", "bot")] public string Type { get; set; }
      [OneOf("homeless", "unemployed", "contaminated", "critical")] public string Filter { get; set; }
      [Bounds(1, 1000)] public int? Limit { get; set; } [Bounds(0, 100000)] public int? Offset { get; set; }
    }
    public override string Name => "characters.list"; public override string Cost => "medium";
    public override string Description => "Beavers and bots: id, name, type, age, district, workplace, home, wellbeing, contaminated, critical needs.";
    public override string[] Tags => new[] { "population" };
    protected override object Get(In a, BridgeContext c) {
      var q = c.Entities().Where(e => e.GetComponent<Character>() && e.GetComponent<Character>().Alive).Select(e => {
        var ch = e.GetComponent<Character>(); var wk = e.GetComponent<Worker>(); var dw = e.GetComponent<Dweller>(); var nm = e.GetComponent<NeedManager>(); var wb = e.GetComponent<WellbeingTracker>(); var ct = e.GetComponent<Contaminable>();
        var crit = new List<string>(); if (nm) foreach (var n in nm.NeedSpecs) { try { if (nm.NeedIsInCriticalState(n.Id)) crit.Add(n.Id); } catch { } }
        return new { id = BridgeContext.Id(e), name = ch.FirstName, type = GameState.CharType(e), age = ch.Age, district = GameState.DistrictOf(e),
          workplace = wk && wk.Workplace ? BridgeContext.Id(wk.Workplace) : null, home = dw && dw.HasHome ? BridgeContext.Id(dw.Home) : null,
          wellbeing = wb ? wb.Wellbeing : (int?)null, contaminated = ct && ct.IsContaminated, criticalNeeds = crit, hasWorkerSlot = (bool)wk, hasDweller = (bool)dw };
      });
      if (a.District != null) q = q.Where(x => x.district == a.District);
      if (a.Type != null) q = q.Where(x => x.type == a.Type);
      if (a.Filter == "homeless") q = q.Where(x => x.hasDweller && x.home == null);
      if (a.Filter == "unemployed") q = q.Where(x => x.hasWorkerSlot && x.workplace == null && x.type != "child");
      if (a.Filter == "contaminated") q = q.Where(x => x.contaminated);
      if (a.Filter == "critical") q = q.Where(x => x.criticalNeeds.Count > 0);
      var all = q.ToList();
      return new { total = all.Count, items = all.Skip(a.Offset ?? 0).Take(a.Limit ?? 200).ToList() };
    }
  }
}
