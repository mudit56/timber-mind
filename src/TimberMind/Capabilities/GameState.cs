using System;
using System.Collections.Generic;
using System.Linq;
using Mudit.TimberMind.Core;
using Timberborn.BaseComponentSystem;
using Timberborn.Characters;
using Timberborn.EntitySystem;
using Timberborn.GameCycleSystem;
using Timberborn.GameDistricts;
using Timberborn.GameFactionSystem;
using Timberborn.Goods;
using Timberborn.HazardousWeatherSystem;
using Timberborn.Population;
using Timberborn.ResourceCountingSystem;
using Timberborn.ScienceSystem;
using Timberborn.SettlementNameSystem;
using Timberborn.TimeSystem;
using Timberborn.WeatherSystem;
using Timberborn.WorkSystem;
using Timberborn.Wellbeing;
using Timberborn.WaterBuildings;
using Timberborn.Buildings;
using Timberborn.BlockSystem;
using Timberborn.Beavers;
using Timberborn.Bots;
using Timberborn.Fields;
using Timberborn.Growing;
using Timberborn.MapStateSystem;
using Timberborn.TerrainSystem;
using Timberborn.WaterSystem;
using UnityEngine;

namespace Mudit.TimberMind.Capabilities {
  /// <summary>Shared readers. All return plain data (never live game objects) so JSON serialization off-thread is safe.</summary>
  public static class GameState {
    public const float FoodPerBeaverDay = SurvivalConstants.FoodPerBeaverDay, WaterPerBeaverDay = SurvivalConstants.WaterPerBeaverDay;

    public static string Settlement(BridgeContext c) {
      try { return c.Get<SettlementReferenceService>().SettlementReference?.SettlementName ?? "unnamed"; } catch { return "unnamed"; }
    }

    public static object Time(BridgeContext c) {
      var g = c.Get<GameCycleService>(); var d = c.Get<IDayNightCycle>(); var w = c.TryGet<WorkingHoursManager>();
      return new { cycle = g.Cycle, cycleDay = g.CycleDay, dayNumber = d.DayNumber, dayProgress = Json.R(d.DayProgress), hoursToday = Json.R(d.HoursPassedToday, 2), isDaytime = d.IsDaytime,
        workingHoursEnd = w != null ? Json.R(w.EndHours, 2) : (float?)null, workedHours = w != null ? Json.R(w.WorkedPartOfDay * 24f, 2) : (float?)null, areWorkingHours = w?.AreWorkingHours };
    }

    public class WeatherInfo {
      public bool isHazardous; public string currentSeason, type, typeId, nextHazardType, upcomingType;
      public int temperateDays, hazardDays, hazardStartDay, cycleLength, cycleDay, upcomingDurationDays;
      public float daysToHazard, daysToHazardEnd, partialCycleDay, daysRemainingInHazard;
      public bool nextDayHazard;
      public object thisCycleHazard, nextCycle, history;
    }
    public static WeatherInfo Weather(BridgeContext c) => WeatherForecast(c);
    public static WeatherInfo WeatherForecast(BridgeContext c) {
      var w = c.Get<WeatherService>(); var h = c.Get<HazardousWeatherService>(); var g = c.Get<GameCycleService>();
      float partial = g.PartialCycleDay;
      var typeId = h.CurrentCycleHazardousWeather?.Id;
      var kind = Planning.HazardKind(typeId);
      string season = w.IsHazardousWeather ? (kind ?? "Hazard") : "Temperate";
      float untilStart = w.IsHazardousWeather ? 0 : Planning.DaysUntil(w.HazardousWeatherStartCycleDay, partial);
      float untilEnd = Planning.DaysUntil(w.CycleLengthInDays + 1, partial);
      object nextCycle = null;
      try {
        var bt = c.Get<BadtideWeather>();
        int next = g.Cycle + 1;
        nextCycle = new {
          cycle = next, hazardNotYetRolled = true,
          badtideCanOccur = bt.CanOccurAtCycle(next),
          chanceForBadtide = Json.R(bt.ChanceForBadtide, 3),
          note = "The next cycle's hazard type and length are rolled at the start of that cycle. Do not treat a missing next type as 'no badtide'."
        };
      } catch { }
      object history = null;
      try {
        var hist = c.Get<HazardousWeatherHistory>();
        hist.TryGetPreviousHazardousWeatherData(out var prev);
        history = new {
          streak = hist.CurrentStreak, streakType = Planning.HazardKind(hist.CurrentStreakId),
          droughtCount = hist.GetCyclesCount("DroughtWeather"), badtideCount = hist.GetCyclesCount("BadtideWeather"),
          previousType = prev != null ? Planning.HazardKind(prev.HazardousWeatherId) : null,
          previousDurationDays = prev?.Duration
        };
      } catch { }
      return new WeatherInfo {
        isHazardous = w.IsHazardousWeather,
        currentSeason = season,
        type = w.IsHazardousWeather ? kind : null,
        typeId = typeId,
        nextHazardType = kind,
        upcomingType = kind,
        temperateDays = w.TemperateWeatherDuration,
        hazardDays = w.HazardousWeatherDuration,
        upcomingDurationDays = w.HazardousWeatherDuration,
        hazardStartDay = w.HazardousWeatherStartCycleDay,
        cycleLength = w.CycleLengthInDays,
        cycleDay = g.CycleDay,
        partialCycleDay = Json.R(partial, 3),
        daysToHazard = untilStart,
        daysToHazardEnd = untilEnd,
        daysRemainingInHazard = w.IsHazardousWeather ? untilEnd : 0,
        nextDayHazard = w.NextDayIsHazardousWeather(),
        thisCycleHazard = new { type = kind, typeId, durationDays = w.HazardousWeatherDuration, startCycleDay = w.HazardousWeatherStartCycleDay },
        nextCycle = nextCycle, history = history
      };
    }
    public static object Speed(BridgeContext c) {
      var s = c.Get<SpeedManager>();
      int index = Planning.SpeedIndex(s.CurrentSpeed);
      float actual = s.CurrentSpeed;
      try { actual = UnityEngine.Time.timeScale; } catch { }
      return Planning.SpeedState(index, actual);
    }

    public static object Population(PopulationData p) => new {
      total = p.TotalPopulation, beavers = p.NumberOfBeavers, adults = p.NumberOfAdults, children = p.NumberOfChildren, bots = p.NumberOfBots,
      beds = new { occupied = p.BedData.OccupiedBeds, free = p.BedData.FreeBeds, homeless = p.BedData.Homeless },
      beaverJobs = new { occupied = p.BeaverWorkplaceData.OccupiedWorkslots, free = p.BeaverWorkplaceData.FreeWorkslots, unemployed = p.BeaverWorkplaceData.Unemployed },
      botJobs = new { occupied = p.BotWorkplaceData.OccupiedWorkslots, free = p.BotWorkplaceData.FreeWorkslots, unemployed = p.BotWorkplaceData.Unemployed },
      contaminated = new { adults = p.ContaminationData.ContaminatedAdults, children = p.ContaminationData.ContaminatedChildren, total = p.ContaminationData.ContaminatedTotal }
    };
    public static PopulationData GlobalPop(BridgeContext c) => c.Get<PopulationService>().GlobalPopulationData;

    public static IEnumerable<string> Goods(BridgeContext c) => c.Get<IGoodService>().Goods;
    public static GoodSpec Good(BridgeContext c, string id) {
      var gs = c.Get<IGoodService>(); var g = gs.GetGoodOrNull(id);
      if (g == null) throw new BridgeException(400, "bad_id", $"unknown good '{id}'", gs.Goods.ToArray());
      return g;
    }
    public static bool IsFood(BridgeContext c, string goodId) {
      try { var g = c.Get<IGoodService>().GetGood(goodId); foreach (var e in g.ConsumptionEffects) if (e.NeedId == "Hunger") return true; } catch { }
      return false;
    }
    public static bool IsWater(string goodId) => goodId == "Water";

    public static object Stock(ResourceCount r) => new { available = r.AvailableStock, all = r.AllStock, capacity = r.TotalCapacity, fillRate = Json.R(r.FillRate), underProcessing = r.StockUnderProcessing };

    public static Dictionary<string, object> Stocks(BridgeContext c, IEnumerable<string> goods, DistrictCenter dc) {
      var rc = c.Get<ResourceCountingService>(); var d = new Dictionary<string, object>();
      var counter = dc ? rc.GetDistrictResourceCounter(dc) : null;
      foreach (var g in goods) { var r = counter != null ? counter.GetResourceCount(g) : rc.GetGlobalResourceCount(g); d[g] = Stock(r); }
      return d;
    }

    public static DistrictCenter DistrictOrOnly(BridgeContext c, string id) {
      if (!string.IsNullOrEmpty(id)) return District(c, id);
      var all = Districts(c).ToList();
      if (all.Count == 1) return all[0];
      if (all.Count == 0) throw new BridgeException(404, "not_found", "no finished districts");
      throw new BridgeException(400, "missing_field", "district is required when there is more than one district", all.Select(d => new { id = BridgeContext.Id(d), name = d.DistrictName }).ToArray());
    }
    public static DistrictCenter District(BridgeContext c, string id) {
      if (string.IsNullOrEmpty(id)) return null;
      var e = c.Entity(id); var dc = e.GetComponent<DistrictCenter>();
      if (!dc) throw new BridgeException(409, "wrong_entity", $"{id} is not a district center");
      return dc;
    }
    public static IEnumerable<DistrictCenter> Districts(BridgeContext c) => c.Get<DistrictCenterRegistry>().FinishedDistrictCenters;

    public static string DistrictOf(BaseComponent b) {
      try { var db = b.GetComponent<DistrictBuilding>(); var d = db ? db.GetDistrictOrConstructionDistrict() : null; if (d) return BridgeContext.Id(d); } catch { }
      try { var ci = b.GetComponent<Citizen>(); if (ci && ci.AssignedDistrict) return BridgeContext.Id(ci.AssignedDistrict); } catch { }
      return null;
    }

    // ---------------- survival: stocks, pumps, crops, reservoirs, hazard outlook ----------------

    /// <summary>Beavers (adults + children) in a district, or globally. District counts are read from the district's population component by name; global is the fallback.</summary>
    public static int Beavers(BridgeContext c, DistrictCenter dc) {
      if (dc) {
        try {
          foreach (var comp in dc.AllComponents) {
            if (comp == null || comp.GetType().Name != "DistrictPopulation") continue;
            var n = SpecProbe.ReadNumber(comp, "NumberOfBeavers");
            if (n.HasValue) return (int)n.Value;
            var ad = SpecProbe.ReadNumber(comp, "NumberOfAdults"); var ch = SpecProbe.ReadNumber(comp, "NumberOfChildren");
            if (ad.HasValue) return (int)(ad.Value + (ch ?? 0));
          }
        } catch { }
      }
      var p = GlobalPop(c);
      return p.NumberOfAdults + p.NumberOfChildren;
    }

    public sealed class StockTotals { public float waterAvailable, waterAll, waterCapacity, foodAvailable, foodCapacity; public Dictionary<string, int> foods = new Dictionary<string, int>(); }
    public static StockTotals Totals(BridgeContext c, DistrictCenter dc) {
      var rc = c.Get<ResourceCountingService>(); var t = new StockTotals();
      ResourceCount Rc(string g) => dc ? rc.GetDistrictResourceCounter(dc).GetResourceCount(g) : rc.GetGlobalResourceCount(g);
      foreach (var g in Goods(c)) {
        if (!IsFood(c, g)) continue;
        var r = Rc(g); t.foodAvailable += r.AvailableStock; t.foodCapacity += r.TotalCapacity;
        if (r.AvailableStock > 0) t.foods[g] = r.AvailableStock;
      }
      try { var w = Rc("Water"); t.waterAvailable = w.AvailableStock; t.waterAll = w.AllStock; t.waterCapacity = w.TotalCapacity; } catch { }
      return t;
    }

    public sealed class PumpInfo { public string id, template; public int[] coords, intake; public bool underwater, paused, mover; public float depth, contamination; }
    /// <summary>Finished buildings with a water intake (water pumps) or a water mover (mechanical pumps).</summary>
    public static List<PumpInfo> Pumps(BridgeContext c, DistrictCenter dc) {
      var water = c.TryGet<IThreadSafeWaterMap>(); var list = new List<PumpInfo>(); string did = dc ? BridgeContext.Id(dc) : null;
      foreach (var e in c.Entities()) {
        var input = e.GetComponent<WaterInput>(); var mover = e.GetComponent<WaterMover>();
        if ((!input && !mover) || !Bld.Finished(e)) continue;
        if (did != null && DistrictOf(e) != did) continue;
        var pz = e.GetComponent<PausableBuilding>();
        var p = new PumpInfo { id = BridgeContext.Id(e), template = BridgeContext.TemplateName(e), coords = BridgeContext.Coords(e), paused = pz && pz.Paused, mover = mover != null && (bool)mover, underwater = true };
        if (input) {
          try {
            var tile = input.Coordinates; p.intake = new[] { tile.x, tile.y, tile.z };
            p.underwater = input.IsUnderwater;
            if (water != null) { p.depth = Json.R(water.WaterDepth(tile), 2); p.contamination = Json.R(water.ColumnContamination(tile), 2); }
          } catch { }
        }
        list.Add(p);
      }
      return list;
    }

    /// <summary>Crop types on the map and whether they die before a hazard of this length ends (dry soil in a drought, contaminated soil in a badtide).</summary>
    public static float CropRisk(BridgeContext c, float hazardDays, out List<object> breakdown) {
      breakdown = new List<object>();
      var counts = new Dictionary<string, int>(); int total = 0;
      foreach (var e in c.Entities()) {
        if (!e.GetComponent<Crop>()) continue;
        var name = BridgeContext.TemplateName(e) ?? "crop"; total++;
        counts[name] = counts.TryGetValue(name, out var n) ? n + 1 : 1;
      }
      float regrowth = 0f;
      foreach (var kv in counts.OrderByDescending(x => x.Value)) {
        var data = SurvivalConstants.Crop(kv.Key);
        bool atRisk = data != null && data[1] < hazardDays;
        if (atRisk && kv.Value >= Math.Max(1, total / 20)) regrowth = Math.Max(regrowth, data[0]);
        breakdown.Add(new { crop = kv.Key, count = kv.Value, growDays = data?[0], diesDryDays = data?[1], diesBeforeHazardEnds = data == null ? (bool?)null : atRisk });
      }
      return regrowth;
    }

    static double _resDay = -1; static object _resKey; static Reservoir.Estimate _resTotal; static List<object> _resList;
    /// <summary>Clean water around each pump intake (connected wet cells), counted once per water body. Cached for about 3 game hours.</summary>
    public static Reservoir.Estimate Reservoirs(BridgeContext c, List<PumpInfo> pumps, float evaporationDays, out List<object> perPump) {
      double day = DayFloat(c);
      var key = string.Join(",", pumps.Select(p => p.id)) + "|" + Math.Round(evaporationDays, 1);
      if (_resTotal != null && Equals(_resKey, key) && Math.Abs(day - _resDay) < 0.125) { perPump = _resList; return _resTotal; }
      var water = c.Get<IThreadSafeWaterMap>(); var terrain = c.Get<ITerrainService>(); var map = c.Get<MapSize>().TerrainSize;
      var claimed = new HashSet<long>(); var total = new Reservoir.Estimate(); perPump = new List<object>(); int budget = 16000;
      float[] Sample(int x, int y) {
        if (x < 0 || y < 0 || x >= map.x || y >= map.y) return null;
        WaterMap.Sample(water, terrain, x, y, out _, out var d, out var con, out _, out _, out _);
        return new[] { d, con };
      }
      foreach (var p in pumps) {
        if (p.intake == null || budget <= 0) continue;
        var e = Reservoir.Fill(new List<int[]> { new[] { p.intake[0], p.intake[1] } }, Sample, Math.Min(4096, budget), 40, evaporationDays, 0.25f, 0.05f, claimed);
        budget -= e.cells;
        total.cells += e.cells; total.goodsNow += e.goodsNow; total.goodsUsable += e.goodsUsable; total.contaminatedCells += e.contaminatedCells; total.truncated |= e.truncated;
        total.maxDepth = Math.Max(total.maxDepth, e.maxDepth);
        perPump.Add(new { pump = p.id, p.template, p.intake, cells = e.cells, goodsNow = e.goodsNow, goodsUsable = e.goodsUsable, meanDepth = e.meanDepth, sharedWithAnotherPump = e.shared, truncated = e.truncated, contaminatedCells = e.contaminatedCells });
      }
      total.goodsNow = Json.R(total.goodsNow, 1); total.goodsUsable = Json.R(total.goodsUsable, 1);
      _resDay = day; _resKey = key; _resTotal = total; _resList = perPump;
      return total;
    }

    public static double DayFloat(BridgeContext c) { try { var d = c.Get<IDayNightCycle>(); return d.DayNumber + d.DayProgress; } catch { return 0; } }

    static DifficultyPreset _gamePreset; static bool _probed;
    public static void ResetCaches() { _gamePreset = null; _probed = false; _resTotal = null; _resList = null; _resKey = null; _resDay = -1; }

    /// <summary>Hazard settings: config override → the running game's own settings (read by member name) → a guess from this cycle's temperate length.</summary>
    public static DifficultyPreset Preset(BridgeContext c, WeatherInfo w) {
      var forced = HazardModel.ByName(TimberMindConfig.Current.difficulty);
      if (forced != null) return forced.Clone("config");
      var inferred = HazardModel.InferFromTemperate(w?.temperateDays ?? 0);
      if (!_probed) {
        _probed = true;
        foreach (var root in new object[] { c.TryGet<HazardousWeatherService>(), c.TryGet<BadtideWeather>(), c.TryGet<WeatherService>() }) {
          if (root == null) continue;
          try { _gamePreset = SpecProbe.FindPreset(root, 3); } catch { }
          if (_gamePreset != null) break;
        }
      }
      if (_gamePreset == null) return inferred;
      var p = _gamePreset.Clone("game");
      if (p.TemperateMin <= 0) { p.TemperateMin = inferred.TemperateMin; p.TemperateMax = inferred.TemperateMax; }
      if (p.BadtideFirstCycle <= 0) p.BadtideFirstCycle = inferred.BadtideFirstCycle;
      foreach (var known in new[] { HazardModel.Easy, HazardModel.Normal, HazardModel.Hard })
        if (known.Drought.Min == p.Drought.Min && known.Drought.Max == p.Drought.Max && known.Badtide.Max == p.Badtide.Max) { p.Name = known.Name; break; }
      if (p.Name == "Game") p.Name = "Custom";
      return p;
    }

    public static HazardModel.Outlook Outlook(BridgeContext c, WeatherInfo w = null) {
      w = w ?? WeatherForecast(c);
      int cycle = 1; try { cycle = c.Get<GameCycleService>().Cycle; } catch { }
      bool? canNext = null; try { canNext = c.Get<BadtideWeather>().CanOccurAtCycle(cycle + 1); } catch { }
      return HazardModel.Project(Preset(c, w), cycle, w.hazardDays, canNext);
    }

    public sealed class ReadinessBundle {
      public ReadinessInput input; public ReadinessResult result; public HazardModel.Outlook outlook; public WeatherInfo weather;
      public StockTotals totals; public List<PumpInfo> pumps; public Reservoir.Estimate reservoir; public List<object> reservoirPerPump, crops;
    }

    /// <summary>Gather everything the pure Readiness.Evaluate needs. withReservoir=false skips the water-map flood fill.</summary>
    public static ReadinessBundle Assess(BridgeContext c, DistrictCenter dc, float margin, bool withReservoir = true) {
      var w = WeatherForecast(c); var outlook = Outlook(c, w);
      var totals = Totals(c, dc); var pumps = Pumps(c, dc);
      float hazardDays = w.isHazardous ? w.daysToHazardEnd : w.hazardDays;
      var crops = new List<object>(); float regrowth = 0f;
      try { regrowth = CropRisk(c, Math.Max(hazardDays, 0.5f), out crops); } catch { }
      Reservoir.Estimate res = null; List<object> perPump = null;
      if (withReservoir) { try { res = Reservoirs(c, pumps, Math.Max(1f, hazardDays), out perPump); } catch { } }
      var trends = Watchdog.Instance?.Trends;
      var input = new ReadinessInput {
        beavers = Beavers(c, dc), margin = margin,
        waterStock = totals.waterAvailable, waterCapacity = totals.waterCapacity, foodStock = totals.foodAvailable, foodCapacity = totals.foodCapacity,
        reservoirWater = res?.goodsUsable ?? 0f,
        waterNetPerDay = dc ? (float?)null : trends?.Net("water"), foodNetPerDay = dc ? (float?)null : trends?.Net("food"),
        isHazardous = w.isHazardous, hazardType = w.isHazardous ? w.type : w.upcomingType,
        daysToHazard = w.daysToHazard, hazardDays = hazardDays, worstCaseNextDays = outlook.worstCaseNextDays, regrowthDays = regrowth,
        pausedWorkingPumps = pumps.Count(p => p.paused && p.underwater && p.contamination < 0.05f),
        contaminatedPumps = pumps.Count(p => !p.mover && p.intake != null && p.contamination >= 0.05f && !p.paused),
      };
      try { var pop = GlobalPop(c); input.freeBeds = pop.BedData.FreeBeds; input.homeless = pop.BedData.Homeless; } catch { }
      // A fully-stocked tank reads AvailableStock < capacity while haulers reserve it; judge "full" on AllStock.
      var result = Readiness.Evaluate(input);
      result.tanksFull = totals.waterCapacity <= 0 || totals.waterAll >= totals.waterCapacity - 0.5f;
      if (result.tanksFull) result.alerts.RemoveAll(a => a.code == "tanksNotFull");
      foreach (var ck in result.checklist) if (ck.item == "tanksFull") { ck.ok = result.tanksFull; ck.detail = $"{totals.waterAll:0}/{totals.waterCapacity:0}"; }
      return new ReadinessBundle { input = input, result = result, outlook = outlook, weather = w, totals = totals, pumps = pumps, reservoir = res, reservoirPerPump = perPump, crops = crops };
    }

    /// <summary>Days-left forecast: need-based estimate, the measured trend, and the more pessimistic of the two.</summary>
    public static object Forecast(BridgeContext c, DistrictCenter dc, bool includeWeather = true) {
      var w = WeatherForecast(c);
      int beavers = Beavers(c, dc);
      var t = Totals(c, dc);
      float foodPerDay = beavers * FoodPerBeaverDay, waterPerDay = beavers * WaterPerBeaverDay;
      float foodDays = Readiness.DaysLeft(t.foodAvailable, foodPerDay), waterDays = Readiness.DaysLeft(t.waterAvailable, waterPerDay);
      var trends = dc ? null : Watchdog.Instance?.Trends;
      float? waterNet = trends?.Net("water"), foodNet = trends?.Net("food");
      float? waterTrendDays = waterNet.HasValue && waterNet < 0 ? Readiness.DaysLeft(t.waterAvailable, -waterNet.Value) : (float?)null;
      float? foodTrendDays = trends == null ? null : Trend.DaysLeftFromDrops(t.foodAvailable, trends.Keys("food:").Select(k => trends.Net(k)));
      float horizon = w.isHazardous ? w.daysToHazardEnd : w.daysToHazard + w.hazardDays;
      float needHazard = w.isHazardous ? w.daysToHazardEnd : w.hazardDays;
      float margin = TimberMindConfig.Current.reserveMargin;
      return new {
        beavers, bots = GlobalPop(c).NumberOfBots, weather = includeWeather ? w : null,
        food = new { stock = t.foodAvailable, capacity = t.foodCapacity, perDayEstimate = Json.R(foodPerDay, 1), daysLeft = Json.R(foodDays, 1), netPerDayMeasured = foodNet, trendDaysLeft = foodTrendDays,
          daysLeftPessimistic = Json.R(Trend.Pessimistic(foodDays, foodTrendDays), 1), coversHazard = foodDays >= needHazard, coversUntilHazardEnd = foodDays >= horizon, goods = t.foods },
        water = new { stock = t.waterAvailable, capacity = t.waterCapacity, perDayEstimate = Json.R(waterPerDay, 1), daysLeft = Json.R(waterDays, 1), netPerDayMeasured = waterNet, trendDaysLeft = waterTrendDays,
          daysLeftPessimistic = Json.R(Trend.Pessimistic(waterDays, waterTrendDays), 1), coversHazard = waterDays >= needHazard, coversUntilHazardEnd = waterDays >= horizon },
        targets = new {
          foodForHazard = (int)Math.Ceiling(foodPerDay * needHazard * margin), waterForHazard = (int)Math.Ceiling(waterPerDay * needHazard * margin),
          note = "Targets = consumption × this hazard's days × margin. For storage sizing use hazard.readiness, which plans for next cycle's worst case (hazard.outlook)."
        },
        method = $"estimate: beavers (adults + children) × ({FoodPerBeaverDay} food, {WaterPerBeaverDay} water)/day; measured: least-squares trend of global stocks over the last 2 game days (sampled by the watchdog); bots excluded."
      };
    }

    /// <summary>Full hazard readiness report (see Readiness.Evaluate for the rules).</summary>
    public static object ReadinessReport(BridgeContext c, DistrictCenter dc, float margin) {
      var b = Assess(c, dc, margin, true); var r = b.result; var i = b.input;
      return new {
        r.ready, growth = r.growth, margin = Json.R(Math.Max(1f, margin), 2), beavers = i.beavers, inWindow = r.inWindow, windowDays = SurvivalConstants.WarningWindowDays,
        hazard = new {
          current = b.weather.isHazardous, season = b.weather.currentSeason, type = i.hazardType,
          daysToHazard = Json.R(i.daysToHazard, 2), durationDays = b.weather.hazardDays, remainingOrUpcomingDays = Json.R(i.hazardDays, 2),
          nextCycleWorstCaseDays = b.outlook.worstCaseNextDays, fullLengthMaxDays = b.outlook.fullLengthMaxDays, difficulty = b.outlook.difficulty, difficultySource = b.outlook.source
        },
        water = new {
          stock = i.waterStock, all = b.totals.waterAll, capacity = i.waterCapacity, reservoirUsable = i.reservoirWater, have = r.waterHave, need = r.waterNeed, isShort = r.waterShort, daysLeft = r.waterDaysLeft,
          netPerDayMeasured = i.waterNetPerDay, atHazardStart = r.waterAtHazardStart, tanksFull = r.tanksFull, capacityNeed = r.tankCapacityNeed, capacityShort = r.tankCapacityShort
        },
        food = new {
          stock = i.foodStock, capacity = i.foodCapacity, need = r.foodNeed, isShort = r.foodShort, daysLeft = r.foodDaysLeft, regrowthDays = i.regrowthDays,
          netPerDayMeasured = i.foodNetPerDay, atHazardStart = r.foodAtHazardStart, capacityNeed = r.foodCapacityNeed, capacityShort = r.foodCapacityShort, crops = b.crops
        },
        pumps = b.pumps.Select(p => new { p.id, p.template, p.intake, p.underwater, p.depth, p.contamination, p.paused, p.mover }).ToList(),
        reservoir = b.reservoir == null ? null : new { b.reservoir.cells, b.reservoir.goodsNow, b.reservoir.goodsUsable, b.reservoir.maxDepth, b.reservoir.truncated, perPump = b.reservoirPerPump },
        checklist = r.checklist, alerts = r.alerts,
        note = $"Reserve need = beavers × ({WaterPerBeaverDay} water | {FoodPerBeaverDay} food) × (hazard days [+ crop regrowth for food]) × margin. Storage need uses next cycle's worst-case hazard (hazard.outlook), counting usable reservoir water near pumps (1 tile × 1 m ≈ 5 goods, minus evaporation and a 0.25 m pump floor). growth: grow | hold (no new housing) | freeze (no new housing, cut non-essential consumers)."
      };
    }

    /// <summary>Flat metrics for structured ledger expectations (see Expectations.KnownMetrics).</summary>
    public static Dictionary<string, float> Metrics(BridgeContext c, ReadinessBundle b = null) {
      var m = new Dictionary<string, float>();
      b = b ?? Assess(c, null, TimberMindConfig.Current.reserveMargin, false);
      var p = GlobalPop(c);
      m["water.daysLeft"] = b.result.waterDaysLeft; m["food.daysLeft"] = b.result.foodDaysLeft;
      m["water.stock"] = b.totals.waterAvailable; m["food.stock"] = b.totals.foodAvailable;
      m["water.capacity"] = b.totals.waterCapacity; m["food.capacity"] = b.totals.foodCapacity;
      m["beavers"] = p.NumberOfAdults + p.NumberOfChildren; m["adults"] = p.NumberOfAdults; m["children"] = p.NumberOfChildren; m["bots"] = p.NumberOfBots;
      m["homeless"] = p.BedData.Homeless; m["beds.free"] = p.BedData.FreeBeds; m["unemployed"] = p.BeaverWorkplaceData.Unemployed; m["contaminated"] = p.ContaminationData.ContaminatedTotal;
      try { m["wellbeing"] = Wellbeing(c, null); } catch { }
      try { m["science"] = c.Get<ScienceService>().SciencePoints; } catch { }
      m["readiness.alerts"] = b.result.alerts.Count(a => a.severity == "critical" || a.severity == "high");
      if (b.reservoir != null) m["reservoir.goods"] = b.reservoir.goodsUsable;
      try { var rc = c.Get<ResourceCountingService>(); foreach (var g in Goods(c)) m["stock." + g] = rc.GetGlobalResourceCount(g).AvailableStock; } catch { }
      return m;
    }


        public static object Science(BridgeContext c) => new { points = c.Get<ScienceService>().SciencePoints };
    public static object Faction(BridgeContext c) { var f = c.Get<FactionService>().Current; return new { id = f?.Id, name = f?.DisplayName?.Value }; }
    public static int Wellbeing(BridgeContext c, DistrictCenter dc) { var w = c.Get<WellbeingService>(); return dc ? w.GetAverageDistrictWellbeing(dc) : w.AverageGlobalWellbeing; }

    public static string CharType(BaseComponent b) => b.GetComponent<Bot>() ? "bot" : b.GetComponent<Child>() ? "child" : b.GetComponent<Beaver>() ? "beaver" : "character";
  }
}
