using System;
using System.IO;
using Newtonsoft.Json;
using Timberborn.PlatformUtilities;
using UnityEngine;

namespace Mudit.TimberMind.Core {
  public class TimberMindConfig {
    public bool autoStartHttpApi = true;
    public bool allowDev = false;
    public string token = "";
    public int maxEntriesPerSettlement = 500;
    public int maxLessons = 200;
    public int mainThreadTimeoutMs = 10000;
    public int maxBatchItems = 50;
    /// <summary>Slow or pause the game by itself on emergencies (water/food under 2 days, a death, an unready hazard). Never speeds up.</summary>
    public bool watchdog = true;
    /// <summary>Pause on critical reasons; when false the watchdog only slows to watchdogSlowSpeed.</summary>
    public bool watchdogPauseOnCritical = true;
    /// <summary>UI speed index the watchdog slows to on warnings (1 = the 1x button).</summary>
    public int watchdogSlowSpeed = 1;
    /// <summary>Write a hazard after-action entry (and a lesson on a bad outcome) when each hazard ends.</summary>
    public bool hazardReviews = true;
    /// <summary>Close pending ledger decisions automatically when their structured expectations are met or missed.</summary>
    public bool autoEvaluateExpectations = true;
    /// <summary>"" = read from the game (falls back to a guess from the temperate length), or Easy | Normal | Hard to override.</summary>
    public string difficulty = "";
    /// <summary>Safety margin applied to hazard reserves.</summary>
    public float reserveMargin = 1.3f;

    public static string Dir => Path.Combine(UserDataFolder.Folder, "TimberMind");
    public static string FilePath => Path.Combine(Dir, "config.json");
    static TimberMindConfig _current;
    public static TimberMindConfig Current { get => _current ?? (_current = Load()); set => _current = value; }

    public static TimberMindConfig Load() {
      try {
        Directory.CreateDirectory(Dir);
        if (!File.Exists(FilePath)) { var c = new TimberMindConfig(); File.WriteAllText(FilePath, JsonConvert.SerializeObject(c, Formatting.Indented)); return c; }
        var cfg = JsonConvert.DeserializeObject<TimberMindConfig>(File.ReadAllText(FilePath)) ?? new TimberMindConfig();
        cfg.maxEntriesPerSettlement = Math.Max(50, cfg.maxEntriesPerSettlement); cfg.maxLessons = Math.Max(20, cfg.maxLessons);
        cfg.watchdogSlowSpeed = Math.Max(1, Math.Min(3, cfg.watchdogSlowSpeed)); cfg.reserveMargin = Math.Max(1f, Math.Min(3f, cfg.reserveMargin));
        return cfg;
      } catch (Exception e) { Debug.LogWarning("[TimberMind] config load failed: " + e.Message); return new TimberMindConfig(); }
    }
    public static void Reload() { _current = Load(); }
  }
}
