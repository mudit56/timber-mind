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
using Timberborn.Beavers;
using Timberborn.Bots;
using UnityEngine;

namespace Mudit.TimberMind.Capabilities {
  /// <summary>Shared readers. All return plain data (never live game objects) so JSON serialization off-thread is safe.</summary>
  public static class GameState {
    public const float FoodPerBeaverDay = 2.67f, WaterPerBeaverDay = 2.13f;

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
      return new { index, timescale = Json.R(s.CurrentSpeed, 2), timeScale = Json.R(actual, 2), label = Planning.SpeedLabel(index), paused = s.CurrentSpeed <= 0 };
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

    /// <summary>Days-left forecast using goods balance where available, need-based estimate otherwise.</summary>
    public static object Forecast(BridgeContext c, DistrictCenter dc) {
      var w = Weather(c);
      var gp = GlobalPop(c);
      int beavers = gp.NumberOfBeavers; // need-based estimate uses global count when no district
      var rc = c.Get<ResourceCountingService>();
      var goods = Goods(c).ToList();
      int foodStock = 0; var foodGoods = new List<object>();
      foreach (var g in goods) {
        if (!IsFood(c, g)) continue;
        var r = dc ? rc.GetDistrictResourceCounter(dc).GetResourceCount(g) : rc.GetGlobalResourceCount(g);
        if (r.AvailableStock > 0) foodGoods.Add(new { good = g, available = r.AvailableStock });
        foodStock += r.AvailableStock;
      }
      int water = 0; try { var r = dc ? rc.GetDistrictResourceCounter(dc).GetResourceCount("Water") : rc.GetGlobalResourceCount("Water"); water = r.AvailableStock; } catch { }
      float foodPerDay = beavers * FoodPerBeaverDay, waterPerDay = beavers * WaterPerBeaverDay;
      float foodDays = foodPerDay > 0 ? foodStock / foodPerDay : 999, waterDays = waterPerDay > 0 ? water / waterPerDay : 999;
      float horizon = w.isHazardous ? w.daysToHazardEnd : w.daysToHazard + w.hazardDays;
      float needHazard = w.isHazardous ? w.daysToHazardEnd : w.hazardDays;
      return new {
        beavers, bots = gp.NumberOfBots, weather = w,
        food = new { stock = foodStock, perDayEstimate = Json.R(foodPerDay, 1), daysLeft = Json.R(foodDays, 1), coversHazard = foodDays >= needHazard, coversUntilHazardEnd = foodDays >= horizon, goods = foodGoods },
        water = new { stock = water, perDayEstimate = Json.R(waterPerDay, 1), daysLeft = Json.R(waterDays, 1), coversHazard = waterDays >= needHazard, coversUntilHazardEnd = waterDays >= horizon },
        targets = new {
          foodForHazard = (int)Math.Ceiling(foodPerDay * needHazard * 1.3f), waterForHazard = (int)Math.Ceiling(waterPerDay * needHazard * 1.3f),
          note = "Targets = estimated consumption × remaining/coming hazard days × 1.3 safety. Hazards get longer every cycle: plan for +1–2 days next time."
        },
        method = "estimate: beavers × (2.67 food, 2.13 water)/day (wiki need decay); bots excluded."
      };
    }

    public static object Science(BridgeContext c) => new { points = c.Get<ScienceService>().SciencePoints };
    public static object Faction(BridgeContext c) { var f = c.Get<FactionService>().Current; return new { id = f?.Id, name = f?.DisplayName?.Value }; }
    public static int Wellbeing(BridgeContext c, DistrictCenter dc) { var w = c.Get<WellbeingService>(); return dc ? w.GetAverageDistrictWellbeing(dc) : w.AverageGlobalWellbeing; }

    public static string CharType(BaseComponent b) => b.GetComponent<Bot>() ? "bot" : b.GetComponent<Child>() ? "child" : b.GetComponent<Beaver>() ? "beaver" : "character";
  }
}
