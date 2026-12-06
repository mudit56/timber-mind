using System;
using System.Collections.Generic;

namespace Mudit.TimberMind.Core {
  /// <summary>Duration settings for one hazard type, as the game's difficulty presets define them.</summary>
  public sealed class HazardDurationSettings {
    public int Min, Max;
    /// <summary>Fraction of the full length used in cycle 1 (the "handicap" multiplier).</summary>
    public float StartMultiplier = 1f;
    /// <summary>Cycles over which the length ramps from StartMultiplier up to full length.</summary>
    public int RampCycles = 1;
    public HazardDurationSettings() { }
    public HazardDurationSettings(int min, int max, float startMultiplier, int rampCycles) { Min = min; Max = max; StartMultiplier = startMultiplier; RampCycles = rampCycles; }
    public bool IsValid => Min > 0 && Max >= Min && StartMultiplier > 0f && StartMultiplier <= 1.0001f && RampCycles >= 1;
  }

  public sealed class DifficultyPreset {
    public string Name;
    public int TemperateMin, TemperateMax;
    public HazardDurationSettings Drought, Badtide;
    public int BadtideFirstCycle;
    public float BadtideChance;
    /// <summary>Where these numbers came from: "game" (read from the running game), "config", "inferred" or "preset".</summary>
    public string Source = "preset";
    public DifficultyPreset Clone(string source) => new DifficultyPreset {
      Name = Name, TemperateMin = TemperateMin, TemperateMax = TemperateMax, BadtideFirstCycle = BadtideFirstCycle, BadtideChance = BadtideChance, Source = source,
      Drought = new HazardDurationSettings(Drought.Min, Drought.Max, Drought.StartMultiplier, Drought.RampCycles),
      Badtide = new HazardDurationSettings(Badtide.Min, Badtide.Max, Badtide.StartMultiplier, Badtide.RampCycles)
    };
  }

  /// <summary>Worst-case hazard projection. Pure; unit-tested off-game.</summary>
  public static class HazardModel {
    // Game 1.0/1.1 new-game presets (NewGameModes data). Ranges match timberborn.wiki.gg's difficulty table.
    public static readonly DifficultyPreset Easy = new DifficultyPreset {
      Name = "Easy", TemperateMin = 16, TemperateMax = 19, BadtideFirstCycle = 6, BadtideChance = 0.4f,
      Drought = new HazardDurationSettings(2, 4, 0.25f, 9), Badtide = new HazardDurationSettings(1, 3, 0.3f, 7) };
    public static readonly DifficultyPreset Normal = new DifficultyPreset {
      Name = "Normal", TemperateMin = 13, TemperateMax = 17, BadtideFirstCycle = 5, BadtideChance = 0.4f,
      Drought = new HazardDurationSettings(5, 9, 0.38f, 6), Badtide = new HazardDurationSettings(4, 8, 0.15f, 6) };
    public static readonly DifficultyPreset Hard = new DifficultyPreset {
      Name = "Hard", TemperateMin = 5, TemperateMax = 8, BadtideFirstCycle = 4, BadtideChance = 0.4f,
      Drought = new HazardDurationSettings(15, 30, 0.2f, 13), Badtide = new HazardDurationSettings(15, 30, 0.4f, 10) };

    public static DifficultyPreset ByName(string name) {
      switch ((name ?? "").Trim().ToLowerInvariant()) {
        case "easy": return Easy; case "normal": return Normal; case "hard": return Hard; default: return null;
      }
    }

    /// <summary>Guess the preset from this cycle's temperate length. Ambiguous Easy/Normal lengths (16–17) resolve to Normal, whose hazards are longer.</summary>
    public static DifficultyPreset InferFromTemperate(int temperateDays) {
      if (temperateDays <= 0) return Normal.Clone("inferred-default");
      if (temperateDays <= 10) return Hard.Clone("inferred");
      if (temperateDays <= 17) return Normal.Clone("inferred");
      return Easy.Clone("inferred");
    }

    /// <summary>lerp(start, 1, clamp01((n-1)/ramp)): the game's ramp from the starting multiplier to full length.</summary>
    public static float RampMultiplier(HazardDurationSettings s, int n) {
      if (s == null) return 1f;
      int ramp = Math.Max(1, s.RampCycles);
      float t = Math.Max(0f, Math.Min(1f, (n - 1) / (float)ramp));
      return s.StartMultiplier + (1f - s.StartMultiplier) * t;
    }

    /// <summary>Unity's Mathf.RoundToInt rounds half to even.</summary>
    static int Round(float v) => (int)Math.Round(v, MidpointRounding.ToEven);

    /// <summary>Possible length range of a hazard when its ramp counter is n (cycle number: conservative upper bound).</summary>
    public static int[] Range(HazardDurationSettings s, int n) {
      float m = RampMultiplier(s, n);
      return new[] { Math.Max(1, Round(s.Min * m)), Math.Max(1, Round(s.Max * m)) };
    }

    /// <summary>First cycle at which the hazard can reach its full length.</summary>
    public static int FullLengthCycle(HazardDurationSettings s) => Math.Max(1, s.RampCycles) + 1;

    public sealed class Outlook {
      public string difficulty, source;
      public int cycle, nextCycle;
      public int[] nextDroughtDays, nextBadtideDays;
      public bool badtidePossibleNextCycle;
      public int worstCaseNextDays;
      public int fullLengthMaxDays;
      public int cyclesUntilFullLength;
      /// <summary>Days to plan reserves and storage for: max of the known current hazard and next cycle's worst case.</summary>
      public int planningDays;
      public int temperateMin, temperateMax;
      public List<int[]> rampTable;
      public string note;
    }

    /// <summary>Project the next hazards. currentHazardDays is the length already rolled for this cycle (0 if unknown).</summary>
    public static Outlook Project(DifficultyPreset p, int cycle, int currentHazardDays, bool? badtideCanOccurNext = null, int tableCycles = 6) {
      if (p == null) p = Normal;
      int next = Math.Max(1, cycle + 1);
      var d = Range(p.Drought, next); var b = Range(p.Badtide, next);
      bool btPossible = badtideCanOccurNext ?? next >= p.BadtideFirstCycle;
      int worst = Math.Max(d[1], btPossible ? b[1] : 0);
      int fullMax = Math.Max(p.Drought.Max, p.Badtide.Max);
      int fullCycle = Math.Max(FullLengthCycle(p.Drought), btPossible ? FullLengthCycle(p.Badtide) : 0);
      var table = new List<int[]>();
      for (int i = 0; i < Math.Max(0, tableCycles); i++) {
        int cy = next + i; var dd = Range(p.Drought, cy); var bb = Range(p.Badtide, cy);
        table.Add(new[] { cy, dd[0], dd[1], cy >= p.BadtideFirstCycle ? bb[0] : 0, cy >= p.BadtideFirstCycle ? bb[1] : 0 });
      }
      return new Outlook {
        difficulty = p.Name, source = p.Source, cycle = cycle, nextCycle = next,
        nextDroughtDays = d, nextBadtideDays = btPossible ? b : new[] { 0, 0 }, badtidePossibleNextCycle = btPossible,
        worstCaseNextDays = worst, fullLengthMaxDays = fullMax, cyclesUntilFullLength = Math.Max(0, fullCycle - next),
        planningDays = Math.Max(Math.Max(0, currentHazardDays), worst),
        temperateMin = p.TemperateMin, temperateMax = p.TemperateMax, rampTable = table,
        note = "Upper bounds count the ramp by cycle number (conservative). rampTable rows: [cycle, droughtMin, droughtMax, badtideMin, badtideMax]. Hazards keep growing until fullLengthMaxDays; size tanks and reservoirs ahead of the ramp."
      };
    }
  }
}
