using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Reflection;
using Mudit.TimberMind.Core;
using Newtonsoft.Json.Linq;
using UnityEngine;

namespace Mudit.TimberMind.Capabilities {
  /// <summary>Generic reflection reader: every public property of every component (primitives, enums, vectors, strings; small collections summarized).</summary>
  public class EntityComponentsQ : Query<EntityComponentsQ.In> {
    public class In { [Req, EntityId] public string Id { get; set; } [Doc("component type names to include; omit for all")] public List<string> Components { get; set; } }
    public override string Name => "entity.components"; public override string Cost => "heavy";
    public override string Description => "Reflection dump of an entity's components and their readable public properties. Fallback for anything not covered by curated queries.";
    public override string[] Tags => new[] { "generic" };
    static readonly string[] Skip = { "GameObject", "Transform", "AllComponents", "Name" };
    protected override object Get(In a, BridgeContext c) {
      var e = c.Entity(a.Id); var r = new Dictionary<string, object>();
      foreach (var comp in e.AllComponents) {
        var t = comp.GetType(); if (a.Components != null && !a.Components.Contains(t.Name)) continue;
        if (!(t.Namespace ?? "").StartsWith("Timberborn")) continue;
        var props = new Dictionary<string, object>();
        foreach (var p in t.GetProperties(BindingFlags.Public | BindingFlags.Instance)) {
          if (p.GetIndexParameters().Length > 0 || Skip.Contains(p.Name) || !p.CanRead) continue;
          try { var v = Simple(p.GetValue(comp), 0); if (v != null) props[p.Name] = v; } catch { }
        }
        r[r.ContainsKey(t.Name) ? t.Name + "#" + r.Count : t.Name] = props;
      }
      return r;
    }
    public static object Simple(object v, int depth) {
      if (v == null) return null;
      switch (v) {
        case string s: return s; case bool b: return b; case Enum en: return en.ToString();
        case int _: case long _: case short _: case byte _: return v;
        case float f: return float.IsNaN(f) || float.IsInfinity(f) ? (object)f.ToString(CultureInfo.InvariantCulture) : Json.R(f);
        case double d: return Math.Round(d, 4);
        case Vector3Int vi: return new[] { vi.x, vi.y, vi.z }; case Vector2Int v2: return new[] { v2.x, v2.y };
        case Vector3 v3: return new[] { Json.R(v3.x), Json.R(v3.y), Json.R(v3.z) }; case Vector2 v2f: return new[] { Json.R(v2f.x), Json.R(v2f.y) };
        case Guid g: return g.ToString();
        case Timberborn.BaseComponentSystem.BaseComponent bc: return depth > 0 ? null : BridgeContext.Ref(bc);
        case UnityEngine.Object _: return null;
      }
      var t = v.GetType();
      if (v is IEnumerable en2 && depth < 1) { var l = new List<object>(); foreach (var x in en2) { if (l.Count >= 20) { l.Add("…"); break; } var s = Simple(x, depth + 1); if (s != null) l.Add(s); } return l; }
      if (depth < 1 && (t.Namespace ?? "").StartsWith("Timberborn") && (t.IsValueType || t.Name.EndsWith("Spec") || t.Name.EndsWith("Data") || t.Name.EndsWith("Amount"))) {
        var o = new Dictionary<string, object>();
        foreach (var p in t.GetProperties(BindingFlags.Public | BindingFlags.Instance).Take(15)) { if (p.GetIndexParameters().Length > 0) continue; try { var s = Simple(p.GetValue(v), depth + 1); if (s != null) o[p.Name] = s; } catch { } }
        return o;
      }
      return depth == 0 ? v.ToString() : null;
    }
  }

  /// <summary>DEV fallback (allowDev): call any public method on a Timberborn component with simple args. Covers UI actions without a curated capability.</summary>
  public class EntityInvokeA : GameAction<EntityInvokeA.In> {
    public class In { [Req, EntityId] public string Id { get; set; } [Req] public string Component { get; set; } [Req] public string Method { get; set; } [Doc("positional args: string/number/bool/enum name")] public JArray Args { get; set; } }
    public override string Name => "entity.invoke"; public override bool Dev => true; public override bool SupportsDryRun => true; public override string Cost => "medium";
    public override string Description => "DEV/fallback: invoke a public method on a component (e.g. Floodgate.ToggleSynchronization [true]). Requires allowDev=true in config.json.";
    public override string[] Tags => new[] { "generic", "dev" };
    protected override object Run(In a, BridgeContext c, bool dry) {
      var e = c.Entity(a.Id); var comp = e.AllComponents.FirstOrDefault(x => x.GetType().Name == a.Component) ?? throw new BridgeException(409, "wrong_entity", $"no component {a.Component}", e.AllComponents.Select(x => x.GetType().Name).Distinct().ToArray());
      if (!(comp.GetType().Namespace ?? "").StartsWith("Timberborn")) throw new BridgeException(403, "forbidden", "only Timberborn components");
      var args = a.Args ?? new JArray();
      var m = comp.GetType().GetMethods(BindingFlags.Public | BindingFlags.Instance).FirstOrDefault(x => x.Name == a.Method && x.GetParameters().Length == args.Count && x.GetParameters().All(p => p.ParameterType.IsPrimitive || p.ParameterType.IsEnum || p.ParameterType == typeof(string)))
        ?? throw new BridgeException(400, "bad_id", $"no public method {a.Method}({args.Count} simple args) on {a.Component}", comp.GetType().GetMethods(BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly).Where(x => !x.IsSpecialName).Select(x => x.Name + "(" + string.Join(",", x.GetParameters().Select(p => p.ParameterType.Name)) + ")").Distinct().ToArray());
      var ps = m.GetParameters(); var vals = new object[ps.Length];
      for (int i = 0; i < ps.Length; i++) {
        try { vals[i] = ps[i].ParameterType.IsEnum ? Enum.Parse(ps[i].ParameterType, args[i].ToString()) : args[i].ToObject(ps[i].ParameterType); }
        catch { throw new BridgeException(400, "type_mismatch", $"arg {i} must be {ps[i].ParameterType.Name}"); }
      }
      if (dry) return new { validated = true, method = m.ToString() };
      var r = m.Invoke(comp, vals);
      return new { ok = true, method = m.ToString(), result = EntityComponentsQ.Simple(r, 0) };
    }
  }
}
