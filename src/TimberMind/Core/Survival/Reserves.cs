using System;
using System.Collections.Generic;
using System.Linq;

namespace Mudit.TimberMind.Core {
  /// <summary>Survival constants (timberborn.wiki.gg; game data for 1.1). Easy difficulty multiplies consumption by about 0.4.</summary>
  public static class SurvivalConstants {
    /// <summary>Thirst falls 0.7/day and one water restores 0.33.</summary>
    public const float WaterPerBeaverDay = 2.12f;
    /// <summary>Hunger falls 0.8/day and one food restores 0.3.</summary>
    public const float FoodPerBeaverDay = 2.67f;
    public const float DaysToDieOfThirst = 5.7f, DaysToDieOfHunger = 5f;
    /// <summary>One tile of map water 1 m deep holds about 5 water goods.</summary>
    public const float GoodsPerTileMeter = 5f;
    /// <summary>Evaporation per day from a water column (0.0001 per second of game time).</summary>
    public const float EvaporationPerDay = 0.046f;
    public const float DefaultMargin = 1.3f;
    /// <summary>Alerts escalate this many days before a hazard (the Weather Station can signal 3 days early).</summary>
    public const float WarningWindowDays = 3f;

    /// <summary>Crop growth days and how long they survive on dry soil (game data, 1.1).</summary>
    public static readonly Dictionary<string, float[]> Crops = new Dictionary<string, float[]>(StringComparer.OrdinalIgnoreCase) {
      // name: { growDays, diesDryDays }
      ["Carrot"] = new[] { 4f, 2f }, ["Potato"] = new[] { 6f, 1f }, ["Wheat"] = new[] { 10f, 0.5f }, ["Sunflower"] = new[] { 5f, 3.5f },
      ["Cattail"] = new[] { 8f, 1f }, ["Spadderdock"] = new[] { 12f, 0.3f },
      ["Kohlrabi"] = new[] { 3f, 2f }, ["Corn"] = new[] { 10f, 2f }, ["Cassava"] = new[] { 5f, 3f }, ["Soybean"] = new[] { 8f, 0.25f },
      ["Eggplant"] = new[] { 12f, 1f }, ["Canola"] = new[] { 9f, 0.5f },
      ["BlueberryBush"] = new[] { 12f, 9f },
    };

    /// <summary>Look up a crop by template or good name (e.g. "Carrot", "CarrotCrop", "Carrot.Folktails").</summary>
    public static float[] Crop(string name) {
      if (string.IsNullOrEmpty(name)) return null;
      foreach (var kv in Crops) if (name.IndexOf(kv.Key, StringComparison.OrdinalIgnoreCase) >= 0) return kv.Value;
      return null;
    }
  }

  public sealed class ReadinessInput {
    public int beavers;
    public float margin = SurvivalConstants.DefaultMargin;
    public float waterStock, waterCapacity;
    public float foodStock, foodCapacity;
    /// <summary>Clean reservoir water near pumps, in goods, usable through the hazard (after evaporation). 0 if unknown.</summary>
    public float reservoirWater;
    /// <summary>Measured net daily change (production − consumption) from stock trends. null if not enough samples.</summary>
    public float? waterNetPerDay, foodNetPerDay;
    public bool isHazardous;
    public string hazardType; // Drought | Badtide (current or upcoming this cycle)
    public float daysToHazard;
    /// <summary>Remaining days if a hazard is underway, else the rolled length of the upcoming hazard.</summary>
    public float hazardDays;
    /// <summary>Worst-case length of next cycle's hazard (HazardModel).</summary>
    public int worstCaseNextDays;
    /// <summary>Days until crops can be harvested again if the fields dry out (0 if fields stay wet).</summary>
    public float regrowthDays;
    public int pausedWorkingPumps;
    public int contaminatedPumps;
    public int freeBeds, homeless;
    public float waterPerBeaverDay = SurvivalConstants.WaterPerBeaverDay, foodPerBeaverDay = SurvivalConstants.FoodPerBeaverDay;
  }

  public sealed class ReadinessAlert {
    public string code, severity, message;
    public ReadinessAlert(string code, string severity, string message) { this.code = code; this.severity = severity; this.message = message; }
  }

  public sealed class ReadinessCheck {
    public string item; public bool ok; public string detail;
    public ReadinessCheck(string item, bool ok, string detail) { this.item = item; this.ok = ok; this.detail = detail; }
  }

  public sealed class ReadinessResult {
    public bool ready, inWindow;
    public float waterPerDay, foodPerDay;
    public float waterNeed, foodNeed, waterHave, foodHave;
    public float waterDaysLeft, foodDaysLeft;
    public float waterAtHazardStart, foodAtHazardStart;
    public float tankCapacityNeed, foodCapacityNeed;
    public bool waterShort, foodShort, tanksFull, tankCapacityShort, foodCapacityShort;
    public string growth; // grow | hold | freeze
    public List<ReadinessAlert> alerts = new List<ReadinessAlert>();
    public List<ReadinessCheck> checklist = new List<ReadinessCheck>();
  }

  /// <summary>Hazard readiness math. Pure; unit-tested off-game.</summary>
  public static class Readiness {
    public static float DaysLeft(float stock, float perDay) => perDay > 0 ? stock / perDay : 999f;

    /// <summary>Food days needed: hazard days plus regrowth when fields dry out (drought) or are contaminated (badtide).</summary>
    public static float FoodDays(float hazardDays, float regrowthDays) => Math.Max(0f, hazardDays) + Math.Max(0f, regrowthDays);

    /// <summary>Project a stock forward. Positive net is capped by capacity; consumption alone if there is no trend yet.</summary>
    public static float Project(float stock, float? netPerDay, float days, float capacity) {
      if (!netPerDay.HasValue || days <= 0) return stock;
      var v = stock + netPerDay.Value * days;
      if (capacity > 0) v = Math.Min(capacity, v);
      return Math.Max(0f, v);
    }

    public static ReadinessResult Evaluate(ReadinessInput i) {
      var r = new ReadinessResult();
      float margin = Math.Max(1f, i.margin);
      int beavers = Math.Max(0, i.beavers);
      r.waterPerDay = beavers * i.waterPerBeaverDay;
      r.foodPerDay = beavers * i.foodPerBeaverDay;
      float hazardDays = Math.Max(i.isHazardous ? 0f : 1f, i.hazardDays);
      float foodDays = FoodDays(hazardDays, i.regrowthDays);

      r.waterNeed = (float)Math.Ceiling(r.waterPerDay * hazardDays * margin);
      r.foodNeed = (float)Math.Ceiling(r.foodPerDay * foodDays * margin);
      r.waterHave = i.waterStock + Math.Max(0f, i.reservoirWater);
      r.foodHave = i.foodStock;
      r.waterDaysLeft = (float)Math.Round(DaysLeft(r.waterHave, r.waterPerDay), 1);
      r.foodDaysLeft = (float)Math.Round(DaysLeft(r.foodHave, r.foodPerDay), 1);

      // Where will we be when the hazard starts, at the measured trend?
      float lead = i.isHazardous ? 0f : Math.Max(0f, i.daysToHazard);
      r.waterAtHazardStart = (float)Math.Round(Project(i.waterStock, i.waterNetPerDay, lead, i.waterCapacity) + Math.Max(0f, i.reservoirWater), 1);
      r.foodAtHazardStart = (float)Math.Round(Project(i.foodStock, i.foodNetPerDay, lead, i.foodCapacity), 1);

      r.waterShort = r.waterHave < r.waterNeed;
      r.foodShort = r.foodHave < r.foodNeed;
      r.tanksFull = i.waterCapacity <= 0 || i.waterStock >= i.waterCapacity - 0.5f;

      int planDays = Math.Max((int)Math.Ceiling(hazardDays), i.worstCaseNextDays);
      r.tankCapacityNeed = (float)Math.Ceiling(r.waterPerDay * planDays * margin);
      r.foodCapacityNeed = (float)Math.Ceiling(r.foodPerDay * FoodDays(planDays, i.regrowthDays) * margin);
      // Reservoir water counts toward storage capacity too: it is how big colonies survive long droughts.
      r.tankCapacityShort = i.waterCapacity + Math.Max(0f, i.reservoirWater) < r.tankCapacityNeed;
      r.foodCapacityShort = i.foodCapacity < r.foodCapacityNeed;

      r.inWindow = i.isHazardous || i.daysToHazard <= SurvivalConstants.WarningWindowDays;
      bool badtide = string.Equals(i.hazardType, "Badtide", StringComparison.OrdinalIgnoreCase);

      // Emergencies first (any time).
      if (r.waterDaysLeft < 2f && beavers > 0) r.alerts.Add(new ReadinessAlert("waterEmergency", "critical", $"Water lasts {r.waterDaysLeft} days. Beavers die of thirst about {SurvivalConstants.DaysToDieOfThirst} days after running out."));
      if (r.foodDaysLeft < 2f && beavers > 0) r.alerts.Add(new ReadinessAlert("foodEmergency", "critical", $"Food lasts {r.foodDaysLeft} days. Beavers starve about {SurvivalConstants.DaysToDieOfHunger} days after running out."));

      if (r.inWindow) {
        if (r.waterShort) r.alerts.Add(new ReadinessAlert("waterReserveShort", "high", $"Water {r.waterHave:0} < need {r.waterNeed:0} (beavers × {i.waterPerBeaverDay} × {hazardDays:0.#} days × {margin})."));
        if (r.foodShort) r.alerts.Add(new ReadinessAlert("foodReserveShort", "high", $"Food {r.foodHave:0} < need {r.foodNeed:0} (beavers × {i.foodPerBeaverDay} × ({hazardDays:0.#} hazard + {i.regrowthDays:0.#} regrowth) days × {margin})."));
        if (!i.isHazardous && !r.tanksFull && i.waterCapacity > 0) r.alerts.Add(new ReadinessAlert("tanksNotFull", "medium", "Water tanks are not full. Fill every tank before the hazard; do not pause working pumps."));
        if (i.pausedWorkingPumps > 0) r.alerts.Add(new ReadinessAlert("pausedWorkingPump", "high", $"{i.pausedWorkingPumps} pump(s) with water at the intake are paused within {SurvivalConstants.WarningWindowDays} days of a hazard."));
      } else {
        // Early warning: at the measured trend, will we reach the target by the time the hazard starts?
        if (i.waterNetPerDay.HasValue && r.waterAtHazardStart < r.waterNeed)
          r.alerts.Add(new ReadinessAlert("waterTrendShort", "medium", $"At the current trend ({i.waterNetPerDay.Value:+0.#;-0.#}/day) water will be {r.waterAtHazardStart:0} when the hazard starts in {i.daysToHazard:0.#} days; need {r.waterNeed:0}. Add pumps or workers now."));
        if (i.foodNetPerDay.HasValue && r.foodAtHazardStart < r.foodNeed)
          r.alerts.Add(new ReadinessAlert("foodTrendShort", "medium", $"At the current trend ({i.foodNetPerDay.Value:+0.#;-0.#}/day) food will be {r.foodAtHazardStart:0} when the hazard starts in {i.daysToHazard:0.#} days; need {r.foodNeed:0}. Plant or staff more food now."));
      }
      if (badtide && i.contaminatedPumps > 0) r.alerts.Add(new ReadinessAlert("pumpsOnBadwater", r.inWindow ? "high" : "medium", $"{i.contaminatedPumps} pump intake(s) sit in contaminated water. Pump output falls with contamination; close the upstream gate or move the intake."));
      if (r.tankCapacityShort) r.alerts.Add(new ReadinessAlert("tankCapacityShort", "medium", $"Tank capacity {i.waterCapacity:0} + reservoir {i.reservoirWater:0} < {r.tankCapacityNeed:0} needed for a {planDays}-day hazard (next cycle's worst case). Build tanks or a deeper reservoir before the ramp catches you."));
      if (r.foodCapacityShort) r.alerts.Add(new ReadinessAlert("foodCapacityShort", "medium", $"Food storage {i.foodCapacity:0} < {r.foodCapacityNeed:0} needed for a {planDays}-day hazard plus regrowth. Build warehouses."));

      r.checklist.Add(new ReadinessCheck("waterReserve", !r.waterShort, $"{r.waterHave:0}/{r.waterNeed:0}"));
      r.checklist.Add(new ReadinessCheck("foodReserve", !r.foodShort, $"{r.foodHave:0}/{r.foodNeed:0}"));
      r.checklist.Add(new ReadinessCheck("tanksFull", r.tanksFull, $"{i.waterStock:0}/{i.waterCapacity:0}"));
      r.checklist.Add(new ReadinessCheck("storageForNextCycle", !r.tankCapacityShort && !r.foodCapacityShort, $"water {i.waterCapacity + i.reservoirWater:0}/{r.tankCapacityNeed:0}, food {i.foodCapacity:0}/{r.foodCapacityNeed:0} for {planDays} days"));
      r.checklist.Add(new ReadinessCheck("noPausedWorkingPumps", i.pausedWorkingPumps == 0, i.pausedWorkingPumps.ToString()));
      if (badtide) r.checklist.Add(new ReadinessCheck("pumpsOnCleanWater", i.contaminatedPumps == 0, i.contaminatedPumps.ToString()));

      // Growth control: free beds drive births (Folktails lodges, Iron Teeth pods).
      bool critical = r.alerts.Any(a => a.severity == "critical");
      bool shortNow = r.waterShort || r.foodShort;
      r.growth = critical || (r.inWindow && shortNow) ? "freeze" : (shortNow || r.tankCapacityShort || r.foodCapacityShort) ? "hold" : "grow";
      r.ready = !r.alerts.Any(a => a.severity == "critical" || a.severity == "high");
      return r;
    }
  }
}
