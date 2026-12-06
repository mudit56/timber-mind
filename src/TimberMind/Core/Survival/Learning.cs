using System;
using System.Collections.Generic;
using System.Linq;

namespace Mudit.TimberMind.Core {
  /// <summary>A machine-checkable prediction attached to a ledger decision: metric op value by game day.</summary>
  public sealed class Expectation {
    public string metric;
    public string op;      // >= > <= < ==
    public float value;
    /// <summary>Absolute game day number (game.time.dayNumber) by which it must hold. null: check at the next evaluation.</summary>
    public float? byDay;
    // filled by evaluation
    public string status;  // pending | met | missed | unknownMetric
    public float? observed;
  }

  public static class Expectations {
    public static readonly string[] Ops = { ">=", ">", "<=", "<", "==" };

    /// <summary>Metrics the mod can check automatically. Keep in sync with GameState.Metrics.</summary>
    public static readonly string[] KnownMetrics = {
      "water.daysLeft", "food.daysLeft", "water.stock", "food.stock", "water.capacity", "food.capacity",
      "beavers", "adults", "children", "bots", "homeless", "beds.free", "unemployed", "contaminated", "wellbeing", "science",
      "readiness.alerts", "reservoir.goods"
    };

    public static string Validate(Expectation e) {
      if (e == null) return "expectation is null";
      if (string.IsNullOrEmpty(e.metric)) return "metric is required";
      if (!KnownMetrics.Contains(e.metric) && !e.metric.StartsWith("stock.")) return $"unknown metric '{e.metric}'; use one of {string.Join(", ", KnownMetrics)} or stock.<Good>";
      if (!Ops.Contains(e.op)) return $"op must be one of {string.Join(" ", Ops)}";
      return null;
    }

    public static bool Holds(string op, float observed, float value) {
      switch (op) {
        case ">=": return observed >= value; case ">": return observed > value;
        case "<=": return observed <= value; case "<": return observed < value;
        case "==": return Math.Abs(observed - value) < 1e-3f;
        default: return false;
      }
    }

    /// <summary>
    /// Evaluate in place. An expectation is met as soon as it holds; it is missed once byDay has passed without holding.
    /// Returns the overall outcome when every expectation is decided (success, partial or failure), else null.
    /// </summary>
    public static string Evaluate(IList<Expectation> list, IDictionary<string, float> metrics, double dayNumber) {
      if (list == null || list.Count == 0) return null;
      foreach (var e in list) {
        if (e.status == "met" || e.status == "missed") continue;
        if (metrics == null || !metrics.TryGetValue(e.metric, out var v)) { e.status = "unknownMetric"; continue; }
        e.observed = (float)Math.Round(v, 2);
        if (Holds(e.op, v, e.value)) e.status = "met";
        else if (!e.byDay.HasValue || dayNumber >= e.byDay.Value) e.status = "missed";
        else e.status = "pending";
      }
      if (list.Any(e => e.status == "pending" || e.status == "unknownMetric")) return null;
      int met = list.Count(e => e.status == "met");
      return met == list.Count ? "success" : met == 0 ? "failure" : "partial";
    }

    public static string Describe(IEnumerable<Expectation> list) =>
      string.Join("; ", list.Select(e => $"{e.metric} {e.op} {e.value} → {(e.observed.HasValue ? e.observed.Value.ToString("0.##") : "?")} ({e.status})"));
  }

  /// <summary>Prediction calibration: how often the AI's expectations came true, per tag.</summary>
  public static class Calibration {
    public sealed class Row { public string tag; public int success, partial, failure, unknown, pending; public float hitRate; }
    public static List<Row> ByTag(IEnumerable<(IEnumerable<string> tags, string outcome)> entries) {
      var d = new Dictionary<string, Row>();
      foreach (var (tags, outcome) in entries) {
        var ts = (tags ?? Enumerable.Empty<string>()).DefaultIfEmpty("untagged");
        foreach (var t in ts) {
          if (!d.TryGetValue(t, out var r)) d[t] = r = new Row { tag = t };
          switch (outcome) { case "success": r.success++; break; case "partial": r.partial++; break; case "failure": r.failure++; break; case "pending": r.pending++; break; default: r.unknown++; break; }
        }
      }
      foreach (var r in d.Values) { int n = r.success + r.partial + r.failure; r.hitRate = n == 0 ? 0f : (float)Math.Round((r.success + 0.5f * r.partial) / n, 2); }
      return d.Values.OrderBy(r => r.hitRate).ThenByDescending(r => r.failure).ToList();
    }
  }

  /// <summary>Which cross-game lessons apply to this game. A lesson with no scope applies everywhere.</summary>
  public static class LessonFilter {
    /// <summary>Normalized title for de-duplication: lower case, letters and digits only, single spaces.</summary>
    public static string NormalizeTitle(string t) {
      if (string.IsNullOrWhiteSpace(t)) return "";
      var sb = new System.Text.StringBuilder(); bool space = false;
      foreach (var ch in t.Trim().ToLowerInvariant()) {
        if (char.IsLetterOrDigit(ch)) { sb.Append(ch); space = false; }
        else if (!space && sb.Length > 0) { sb.Append(' '); space = true; }
      }
      return sb.ToString().TrimEnd();
    }

    static bool Match(string scope, string current) => string.IsNullOrEmpty(scope) || string.IsNullOrEmpty(current) || string.Equals(scope, current, StringComparison.OrdinalIgnoreCase);

    public static bool Applies(string faction, string difficulty, string map, string curFaction, string curDifficulty, string curMap) =>
      Match(faction, curFaction) && Match(difficulty, curDifficulty) && Match(map, curMap);

    /// <summary>Lessons that match the current context get +5 per matching scope field, so specific lessons sort above generic ones of equal importance.</summary>
    public static int Specificity(string faction, string difficulty, string map, string curFaction, string curDifficulty, string curMap) {
      int s = 0;
      if (!string.IsNullOrEmpty(faction) && Match(faction, curFaction)) s += 5;
      if (!string.IsNullOrEmpty(difficulty) && Match(difficulty, curDifficulty)) s += 5;
      if (!string.IsNullOrEmpty(map) && Match(map, curMap)) s += 5;
      return s;
    }
  }

  /// <summary>Tracks one hazard while it runs and writes an after-action summary when it ends. Pure.</summary>
  public sealed class HazardReview {
    public string type; public int cycle; public double startDay; public int plannedDays;
    public int startBeavers, minBeavers, maxContaminated;
    public float startWater, startFood, minWaterDays = 999f, minFoodDays = 999f, startReservoir;
    public int deaths;
    public bool active;

    public void Start(string type, int cycle, double day, int plannedDays, int beavers, float water, float food, float reservoir) {
      this.type = type; this.cycle = cycle; startDay = day; this.plannedDays = plannedDays; startBeavers = minBeavers = beavers;
      startWater = water; startFood = food; startReservoir = reservoir; minWaterDays = minFoodDays = 999f; maxContaminated = 0; deaths = 0; active = true;
    }

    public void Observe(int beavers, float waterDays, float foodDays, int contaminated, int deathsSinceLast) {
      if (!active) return;
      minBeavers = Math.Min(minBeavers, beavers);
      minWaterDays = Math.Min(minWaterDays, waterDays); minFoodDays = Math.Min(minFoodDays, foodDays);
      maxContaminated = Math.Max(maxContaminated, contaminated);
      deaths += Math.Max(0, deathsSinceLast);
    }

    public sealed class Summary { public string title, outcome, observed, lesson, lacking; public List<string> tags; }

    public Summary End(double day, int beavers, float water, float food) {
      active = false;
      float actual = (float)Math.Round(day - startDay, 1);
      bool nearMiss = minWaterDays < 1f || minFoodDays < 1f;
      string outcome = deaths > 0 ? "failure" : nearMiss ? "partial" : "success";
      var s = new Summary {
        title = $"{type} review: cycle {cycle}, {actual} days",
        outcome = outcome,
        tags = new List<string> { "hazard-review", (type ?? "hazard").ToLowerInvariant() },
        observed = $"planned {plannedDays} d, lasted {actual} d; beavers {startBeavers}→{beavers} (min {minBeavers}, deaths {deaths}); water {startWater:0}→{water:0} (min {minWaterDays:0.#} days left); food {startFood:0}→{food:0} (min {minFoodDays:0.#} days left); max contaminated {maxContaminated}; reservoir at start {startReservoir:0}"
      };
      if (outcome != "success") {
        var lacking = minWaterDays <= minFoodDays ? "water" : "food";
        s.lacking = lacking;
        s.lesson = $"{type} in cycle {cycle} ({actual} d) nearly emptied {lacking} (min {Math.Min(minWaterDays, minFoodDays):0.#} days left{(deaths > 0 ? $", {deaths} deaths" : "")}). Next time hold {lacking} for at least {Math.Ceiling(actual * 1.5 + 2)} days before a hazard of this length.";
      }
      return s;
    }
  }
}
