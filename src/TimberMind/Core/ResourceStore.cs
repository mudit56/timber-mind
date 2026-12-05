using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;

namespace Mudit.TimberMind.Core {
  /// <summary>Embedded markdown/html (skills, knowledge, UI). Logical names: TimberMind/{dir}/{file}.</summary>
  public static class ResourceStore {
    static readonly Assembly Asm = typeof(ResourceStore).Assembly;
    static readonly Dictionary<string, string> Map = Asm.GetManifestResourceNames().Where(n => n.StartsWith("TimberMind")).ToDictionary(n => n.Replace('\\', '/').Substring("TimberMind/".Length), n => n);
    static readonly Dictionary<string, string> Cache = new Dictionary<string, string>();
    public static string Text(string rel) {
      lock (Cache) {
        if (Cache.TryGetValue(rel, out var s)) return s;
        if (!Map.TryGetValue(rel, out var n)) return null;
        using (var st = Asm.GetManifestResourceStream(n)) using (var r = new StreamReader(st)) s = r.ReadToEnd();
        Cache[rel] = s; return s;
      }
    }
    public static string[] List(string dir) => Map.Keys.Where(k => k.StartsWith(dir + "/") && k.EndsWith(".md")).Select(k => k.Substring(dir.Length + 1, k.Length - dir.Length - 4)).OrderBy(x => x).ToArray();
    public static object Index(string dir) => List(dir).Select(n => {
      var t = Text($"{dir}/{n}.md") ?? ""; var first = t.Split('\n').FirstOrDefault(l => l.StartsWith("# "))?.Substring(2).Trim();
      var summary = t.Split('\n').FirstOrDefault(l => l.StartsWith("> "))?.Substring(2).Trim();
      return new { name = n, title = first, summary, url = $"/bridge/ai/{dir}/{n}", chars = t.Length };
    }).ToArray();
  }
}
