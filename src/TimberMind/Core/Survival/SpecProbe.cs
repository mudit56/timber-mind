using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;

namespace Mudit.TimberMind.Core {
  /// <summary>
  /// Reads numbers out of game objects by member name, without compile-time references to internal game types.
  /// Used to find the hazard duration settings and the district population. Every miss returns null.
  /// </summary>
  public static class SpecProbe {
    const BindingFlags All = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance;

    public static string Norm(string name) {
      if (name == null) return "";
      var sb = new System.Text.StringBuilder(name.Length);
      foreach (var ch in name) if (char.IsLetterOrDigit(ch)) sb.Append(char.ToLowerInvariant(ch));
      var s = sb.ToString();
      // "<Name>k__BackingField" normalizes to "namekbackingfield"
      if (s.EndsWith("kbackingfield")) s = s.Substring(0, s.Length - "kbackingfield".Length);
      return s;
    }

    static IEnumerable<KeyValuePair<string, Func<object>>> Members(object o) {
      var t = o.GetType();
      foreach (var f in t.GetFields(All)) { var ff = f; yield return new KeyValuePair<string, Func<object>>(Norm(ff.Name), () => ff.GetValue(o)); }
      foreach (var p in t.GetProperties(All)) {
        if (p.GetIndexParameters().Length > 0 || !p.CanRead) continue;
        var pp = p; yield return new KeyValuePair<string, Func<object>>(Norm(pp.Name), () => pp.GetValue(o));
      }
    }

    static bool IsNumber(object v) => v is int || v is float || v is double || v is long || v is short;
    static float? Num(object v) { if (v == null || !IsNumber(v)) return null; try { return Convert.ToSingle(v); } catch { return null; } }

    /// <summary>Read a numeric member by any of the given (normalized) names.</summary>
    public static float? ReadNumber(object o, params string[] names) {
      if (o == null) return null;
      var want = new HashSet<string>(); foreach (var n in names) want.Add(Norm(n));
      foreach (var m in Members(o)) {
        if (!want.Contains(m.Key)) continue;
        object v; try { v = m.Value(); } catch { continue; }
        var f = Num(v); if (f.HasValue) return f;
      }
      return null;
    }

    /// <summary>Read a Min/Max pair (MinMaxSpec, Vector2Int-like x/y, or MinX/MaxX) from an object.</summary>
    public static int[] ReadMinMax(object o) {
      if (o == null) return null;
      var min = ReadNumber(o, "Min", "Minimum", "x"); var max = ReadNumber(o, "Max", "Maximum", "y");
      if (min.HasValue && max.HasValue) return new[] { (int)Math.Round(min.Value), (int)Math.Round(max.Value) };
      return null;
    }

    /// <summary>
    /// Breadth-first walk of an object graph (depth-limited, cycle-safe) that calls visit(path, name, value) for every member.
    /// traverse decides which values to descend into (default: types whose namespace starts with "Timberborn" or "Mudit").
    /// </summary>
    public static void Walk(object root, int maxDepth, Action<string, object, object> visit, Func<object, bool> traverse = null) {
      if (root == null) return;
      traverse = traverse ?? DefaultTraverse;
      var seen = new HashSet<object>(ReferenceComparer.Instance);
      var q = new Queue<(object o, int d)>();
      q.Enqueue((root, 0)); seen.Add(root);
      int budget = 5000;
      while (q.Count > 0 && budget-- > 0) {
        var (o, d) = q.Dequeue();
        foreach (var m in Members(o)) {
          object v; try { v = m.Value(); } catch { continue; }
          try { visit(m.Key, o, v); } catch { }
          if (v == null || d + 1 > maxDepth || v is string || IsNumber(v) || v is bool || v is IEnumerable) continue;
          var vt = v.GetType();
          if (vt.IsPrimitive || vt.IsEnum) continue;
          if (!traverse(v)) continue;
          if (!vt.IsValueType && !seen.Add(v)) continue;
          q.Enqueue((v, d + 1));
        }
      }
    }

    public static bool DefaultTraverse(object v) {
      var ns = v.GetType().Namespace ?? "";
      return ns.StartsWith("Timberborn") || ns.StartsWith("Mudit");
    }

    /// <summary>
    /// Find duration settings for a hazard kind ("Drought" or "Badtide") in a game object graph. Looks for members named like
    /// {kind}Duration (Min/Max), {kind}DurationHandicapMultiplier and {kind}DurationHandicapCycles. Returns null if incomplete.
    /// </summary>
    public static HazardDurationSettings FindHazardSettings(object root, string kind, int maxDepth = 3, Func<object, bool> traverse = null) {
      var k = Norm(kind);
      int[] range = null; float? mult = null; float? cycles = null;
      Walk(root, maxDepth, (name, owner, value) => {
        if (!name.Contains(k)) return;
        if (name.EndsWith("handicapmultiplier") || name.EndsWith("startmultiplier")) { var f = Num(value); if (f.HasValue && mult == null) mult = f; return; }
        if (name.EndsWith("handicapcycles") || name.EndsWith("rampcycles")) { var f = Num(value); if (f.HasValue && cycles == null) cycles = f; return; }
        if (name.EndsWith("duration") && range == null && value != null && !IsNumber(value)) range = ReadMinMax(value);
      }, traverse);
      if (range == null) return null;
      var s = new HazardDurationSettings(range[0], range[1], mult ?? 1f, (int)Math.Round(cycles ?? 1f));
      return s.IsValid ? s : null;
    }

    /// <summary>Find a whole preset (both hazards). Temperate range and badtide first cycle are read when present.</summary>
    public static DifficultyPreset FindPreset(object root, int maxDepth = 3, Func<object, bool> traverse = null) {
      var d = FindHazardSettings(root, "Drought", maxDepth, traverse);
      var b = FindHazardSettings(root, "Badtide", maxDepth, traverse);
      if (d == null || b == null) return null;
      int[] temperate = null; float? firstBadtide = null, chance = null;
      Walk(root, maxDepth, (name, owner, value) => {
        if (temperate == null && name.Contains("temperate") && name.EndsWith("duration") && value != null && !IsNumber(value)) temperate = ReadMinMax(value);
        if (firstBadtide == null && name.Contains("cyclesbeforerandomizingbadtide")) firstBadtide = Num(value);
        if (chance == null && name.Contains("chanceforbadtide")) chance = Num(value);
      }, traverse);
      return new DifficultyPreset {
        Name = "Game", Source = "game", Drought = d, Badtide = b,
        TemperateMin = temperate?[0] ?? 0, TemperateMax = temperate?[1] ?? 0,
        BadtideFirstCycle = firstBadtide.HasValue ? (int)Math.Round(firstBadtide.Value) + 1 : 0,
        BadtideChance = chance ?? 0f
      };
    }

    sealed class ReferenceComparer : IEqualityComparer<object> {
      public static readonly ReferenceComparer Instance = new ReferenceComparer();
      public new bool Equals(object a, object b) => ReferenceEquals(a, b);
      public int GetHashCode(object o) => System.Runtime.CompilerServices.RuntimeHelpers.GetHashCode(o);
    }
  }
}
