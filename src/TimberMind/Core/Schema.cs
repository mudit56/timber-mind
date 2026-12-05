using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Reflection;
using Newtonsoft.Json.Linq;

namespace Mudit.TimberMind.Core {
  /// <summary>JSON-Schema subset generated from input POCOs + a strict validator using the same rules.</summary>
  public static class Schema {
    static readonly Dictionary<Type, JObject> Cache = new Dictionary<Type, JObject>();
    public static readonly HashSet<string> ReservedQueryParams = new HashSet<string> { "dryRun", "fields", "token", "pretty" };

    public static IEnumerable<PropertyInfo> Props(Type t) =>
      t.GetProperties(BindingFlags.Public | BindingFlags.Instance).Where(p => p.CanWrite && p.GetIndexParameters().Length == 0);

    static string JsonName(PropertyInfo p) => p.Name.Length > 0 ? char.ToLowerInvariant(p.Name[0]) + p.Name.Substring(1) : p.Name;

    public static JObject For(Type t) {
      lock (Cache) {
        if (Cache.TryGetValue(t, out var s)) return s;
        s = Build(t, 0); Cache[t] = s; return s;
      }
    }

    static bool IsFree(Type t) => typeof(JToken).IsAssignableFrom(t) || t == typeof(object) || typeof(IDictionary).IsAssignableFrom(t);
    static Type ElementType(Type t) {
      if (t.IsArray) return t.GetElementType();
      if (t.IsGenericType && typeof(IEnumerable).IsAssignableFrom(t) && t != typeof(string)) return t.GetGenericArguments()[0];
      return null;
    }

    static JObject Build(Type t, int depth) {
      t = Nullable.GetUnderlyingType(t) ?? t;
      if (depth > 8) return new JObject();
      if (t == typeof(JArray)) return new JObject { ["type"] = "array", ["items"] = new JObject() };
      if (IsFree(t)) return new JObject { ["type"] = "object", ["additionalProperties"] = true };
      if (t == typeof(string)) return new JObject { ["type"] = "string" };
      if (t == typeof(bool)) return new JObject { ["type"] = "boolean" };
      if (t == typeof(int) || t == typeof(long) || t == typeof(short)) return new JObject { ["type"] = "integer" };
      if (t == typeof(float) || t == typeof(double) || t == typeof(decimal)) return new JObject { ["type"] = "number" };
      if (t.IsEnum) return new JObject { ["type"] = "string", ["enum"] = new JArray(Enum.GetNames(t)) };
      var el = ElementType(t);
      if (el != null) return new JObject { ["type"] = "array", ["items"] = Build(el, depth + 1) };
      var o = new JObject { ["type"] = "object", ["additionalProperties"] = false };
      var props = new JObject(); var req = new JArray();
      foreach (var p in Props(t)) {
        var ps = (JObject)Build(p.PropertyType, depth + 1).DeepClone();
        var doc = p.GetCustomAttribute<DocAttribute>(); if (doc != null) ps["description"] = doc.Text;
        var rng = p.GetCustomAttribute<BoundsAttribute>(); if (rng != null) {
          if (ps["type"]?.ToString() == "array") { ((JObject)ps["items"])["minimum"] = rng.Min; ((JObject)ps["items"])["maximum"] = rng.Max; }
          else { ps["minimum"] = rng.Min; ps["maximum"] = rng.Max; } }
        var one = p.GetCustomAttribute<OneOfAttribute>(); if (one != null) ps["enum"] = new JArray(one.Values);
        if (p.GetCustomAttribute<EntityIdAttribute>() != null) { if (ps["type"]?.ToString() == "array") ((JObject)ps["items"])["format"] = "entity-id"; else ps["format"] = "entity-id"; }
        props[JsonName(p)] = ps;
        if (p.GetCustomAttribute<ReqAttribute>() != null) req.Add(JsonName(p));
      }
      o["properties"] = props; if (req.Count > 0) o["required"] = req;
      return o;
    }

    public static JToken ExampleFor(JObject schema) {
      switch (schema["type"]?.ToString()) {
        case "object":
          if (schema["properties"] == null) return new JObject();
          var o = new JObject(); var req = new HashSet<string>((schema["required"] as JArray)?.Select(x => x.ToString()) ?? Enumerable.Empty<string>());
          foreach (var kv in (JObject)schema["properties"]) if (req.Contains(kv.Key)) o[kv.Key] = ExampleFor((JObject)kv.Value);
          return o;
        case "array": return new JArray(ExampleFor((JObject)schema["items"]));
        case "string": return schema["enum"] is JArray e && e.Count > 0 ? e[0] : (schema["format"]?.ToString() == "entity-id" ? "00000000-0000-0000-0000-000000000000" : "");
        case "integer": return schema["minimum"] != null ? (JToken)(long)(double)schema["minimum"] : 0;
        case "number": return schema["minimum"] != null ? (double)schema["minimum"] : 0.0;
        case "boolean": return false;
        default: return JValue.CreateNull();
      }
    }

    /// <summary>Validates token against schema; returns list of {code,path,message}.</summary>
    public static List<JObject> Validate(JToken tok, JObject schema, string path = "$") {
      var errs = new List<JObject>(); V(tok, schema, path, errs); return errs;
    }

    static void Err(List<JObject> e, string code, string path, string msg, JToken extra = null) {
      if (e.Count >= 25) return;
      var o = new JObject { ["code"] = code, ["path"] = path, ["message"] = msg }; if (extra != null) o["allowed"] = extra; e.Add(o);
    }

    static void V(JToken tok, JObject s, string path, List<JObject> e) {
      if (tok == null || tok.Type == JTokenType.Null) return; // optional nulls allowed; required handled by parent
      var type = s["type"]?.ToString();
      switch (type) {
        case "object":
          if (tok.Type != JTokenType.Object) { Err(e, "type_mismatch", path, $"expected object, got {tok.Type}"); return; }
          var obj = (JObject)tok;
          if (s["properties"] is JObject props) {
            bool addl = s["additionalProperties"]?.Type == JTokenType.Boolean && (bool)s["additionalProperties"];
            foreach (var kv in obj) {
              if (props[kv.Key] is JObject ps) V(kv.Value, ps, path + "." + kv.Key, e);
              else if (!addl) Err(e, "unknown_field", path + "." + kv.Key, $"unknown field '{kv.Key}'", new JArray(props.Properties().Select(p => p.Name)));
            }
            if (s["required"] is JArray req) foreach (var r in req) {
              var k = r.ToString(); if (obj[k] == null || obj[k].Type == JTokenType.Null) Err(e, "missing_field", path + "." + k, $"required field '{k}' is missing"); }
          }
          return;
        case "array":
          if (tok.Type != JTokenType.Array) { Err(e, "type_mismatch", path, $"expected array, got {tok.Type}"); return; }
          int i = 0; foreach (var it in (JArray)tok) V(it, (JObject)s["items"], $"{path}[{i++}]", e);
          return;
        case "string":
          if (tok.Type != JTokenType.String) { Err(e, "type_mismatch", path, $"expected string, got {tok.Type}"); return; }
          if (s["enum"] is JArray en && !en.Any(x => x.ToString() == tok.ToString())) Err(e, "bad_enum", path, $"'{tok}' is not allowed", en);
          if (s["format"]?.ToString() == "entity-id" && !Guid.TryParse(tok.ToString(), out _)) Err(e, "bad_id", path, $"'{tok}' is not a valid entity id (GUID)");
          return;
        case "integer":
          if (tok.Type != JTokenType.Integer) { Err(e, "type_mismatch", path, $"expected integer, got {tok.Type}"); return; }
          Range(tok, s, path, e); return;
        case "number":
          if (tok.Type != JTokenType.Integer && tok.Type != JTokenType.Float) { Err(e, "type_mismatch", path, $"expected number, got {tok.Type}"); return; }
          var d = (double)tok; if (double.IsNaN(d) || double.IsInfinity(d)) { Err(e, "type_mismatch", path, "number must be finite"); return; }
          Range(tok, s, path, e); return;
        case "boolean":
          if (tok.Type != JTokenType.Boolean) Err(e, "type_mismatch", path, $"expected boolean, got {tok.Type}");
          return;
      }
    }
    static void Range(JToken tok, JObject s, string path, List<JObject> e) {
      var d = (double)tok;
      if (s["minimum"] != null && d < (double)s["minimum"]) Err(e, "out_of_range", path, $"{d} < minimum {s["minimum"]}");
      if (s["maximum"] != null && d > (double)s["maximum"]) Err(e, "out_of_range", path, $"{d} > maximum {s["maximum"]}");
    }

    /// <summary>Coerce query-string params into a JObject using the schema's property types.</summary>
    public static JObject FromQuery(IDictionary<string, string> q, JObject schema) {
      var o = new JObject(); var props = schema["properties"] as JObject;
      foreach (var kv in q) {
        if (ReservedQueryParams.Contains(kv.Key)) continue;
        var ps = props?[kv.Key] as JObject;
        if (ps == null) { o[kv.Key] = kv.Value; continue; } // validator will flag unknown_field
        o[kv.Key] = Coerce(kv.Value, ps);
      }
      return o;
    }
    static JToken Coerce(string v, JObject ps) {
      switch (ps["type"]?.ToString()) {
        case "integer": return long.TryParse(v, NumberStyles.Integer, CultureInfo.InvariantCulture, out var l) ? (JToken)l : v;
        case "number": return double.TryParse(v, NumberStyles.Float, CultureInfo.InvariantCulture, out var d) ? (JToken)d : v;
        case "boolean": return v == "true" || v == "1" ? true : v == "false" || v == "0" ? (JToken)false : v;
        case "array": return new JArray(v.Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries).Select(x => Coerce(x.Trim(), (JObject)ps["items"])));
        case "object": try { return JToken.Parse(v); } catch { return v; }
        default: return v;
      }
    }
  }
}
