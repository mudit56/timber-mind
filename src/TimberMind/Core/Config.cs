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
        return cfg;
      } catch (Exception e) { Debug.LogWarning("[TimberMind] config load failed: " + e.Message); return new TimberMindConfig(); }
    }
    public static void Reload() { _current = Load(); }
  }
}
