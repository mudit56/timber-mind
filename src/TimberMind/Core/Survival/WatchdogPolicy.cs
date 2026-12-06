using System;
using System.Collections.Generic;
using System.Linq;

namespace Mudit.TimberMind.Core {
  /// <summary>
  /// Decides when the mod should slow or pause the game on its own, because an AI polling at the 3x button (timescale 7)
  /// sees the colony only once or twice per game day. Debounced: a reason fires once, and re-arms only after it clears
  /// with hysteresis (Supply Alert style). It never speeds the game up.
  /// </summary>
  public sealed class WatchdogPolicy {
    public sealed class Settings {
      public bool enabled = true;
      /// <summary>Pause (index 0) on critical reasons; otherwise slow to slowIndex.</summary>
      public bool pauseOnCritical = true;
      public int slowIndex = 1;
      public float criticalDays = 2f;
      public float hazardLeadDays = 1f;
      public float rearmFactor = 1.15f;
    }

    public sealed class State {
      public float waterDaysLeft = 999f, foodDaysLeft = 999f;
      public bool isHazardous; public float daysToHazard = 999f; public string hazardType;
      public bool readinessReady = true;
      public int deathsSinceLast, newlyContaminated;
      public int speedIndex;
    }

    public sealed class Decision {
      public int? setSpeedIndex; public List<string> reasons = new List<string>(); public string severity;
      public bool Acts => setSpeedIndex.HasValue;
    }

    readonly HashSet<string> _fired = new HashSet<string>();
    bool _wasHazardous;
    public Settings Config { get; }
    public WatchdogPolicy(Settings s = null) { Config = s ?? new Settings(); }
    public IReadOnlyCollection<string> Active => _fired;

    bool Edge(string key, bool condition, bool clearCondition, List<string> reasons, string message) {
      if (condition) { if (_fired.Add(key)) { reasons.Add(message); return true; } return false; }
      if (clearCondition) _fired.Remove(key);
      return false;
    }

    public Decision Decide(State s) {
      var d = new Decision();
      if (!Config.enabled || s == null) return d;
      var crit = new List<string>(); var warn = new List<string>();
      float c = Config.criticalDays, re = c * Config.rearmFactor;
      Edge("waterCritical", s.waterDaysLeft < c, s.waterDaysLeft >= re, crit, $"water lasts {s.waterDaysLeft:0.#} days");
      Edge("foodCritical", s.foodDaysLeft < c, s.foodDaysLeft >= re, crit, $"food lasts {s.foodDaysLeft:0.#} days");
      Edge("death", s.deathsSinceLast > 0, s.deathsSinceLast == 0, crit, $"{s.deathsSinceLast} beaver(s) died");
      bool started = s.isHazardous && !_wasHazardous;
      _wasHazardous = s.isHazardous;
      Edge("hazardStartedUnready", started && !s.readinessReady, !s.isHazardous, crit, $"{s.hazardType ?? "hazard"} started and readiness checks fail");
      Edge("hazardSoonUnready", !s.isHazardous && s.daysToHazard <= Config.hazardLeadDays && !s.readinessReady, s.isHazardous || s.readinessReady, warn, $"{s.hazardType ?? "hazard"} in {s.daysToHazard:0.#} days and readiness checks fail");
      Edge("badtideSoon", !s.isHazardous && s.daysToHazard <= Config.hazardLeadDays && string.Equals(s.hazardType, "Badtide", StringComparison.OrdinalIgnoreCase), s.isHazardous, warn, $"badtide in {s.daysToHazard:0.#} days: close upstream gates and set pumps clean-only");
      Edge("contamination", s.newlyContaminated > 0, s.newlyContaminated == 0, warn, $"{s.newlyContaminated} beaver(s) newly contaminated");

      if (crit.Count > 0) {
        d.severity = "critical"; d.reasons.AddRange(crit); d.reasons.AddRange(warn);
        int target = Config.pauseOnCritical ? 0 : Config.slowIndex;
        if (s.speedIndex != target && (target == 0 || s.speedIndex > target)) d.setSpeedIndex = target;
      } else if (warn.Count > 0) {
        d.severity = "warning"; d.reasons.AddRange(warn);
        if (s.speedIndex > Config.slowIndex) d.setSpeedIndex = Config.slowIndex;
      }
      return d;
    }
  }
}
