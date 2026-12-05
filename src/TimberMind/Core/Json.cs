using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using Newtonsoft.Json;
using Newtonsoft.Json.Converters;
using Newtonsoft.Json.Linq;
using UnityEngine;

namespace Mudit.TimberMind.Core {
  public static class Json {
    public static readonly JsonSerializerSettings Settings = new JsonSerializerSettings {
      NullValueHandling = NullValueHandling.Include,
      ReferenceLoopHandling = ReferenceLoopHandling.Ignore,
      MissingMemberHandling = MissingMemberHandling.Ignore,
      Converters = new List<JsonConverter> { new StringEnumConverter(), new Vector3IntConverter(), new Vector3Converter(), new Vector2Converter(), new Vector2IntConverter() },
      MaxDepth = 64,
      FloatFormatHandling = FloatFormatHandling.Symbol,
    };
    public static readonly JsonSerializer Serializer = JsonSerializer.Create(Settings);
    public static string Ser(object o, bool indent = false) => JsonConvert.SerializeObject(o, indent ? Formatting.Indented : Formatting.None, Settings);
    public static float R(float f, int digits = 3) => (float)Math.Round(f, digits);
  }

  class Vector3IntConverter : JsonConverter<Vector3Int> {
    public override void WriteJson(JsonWriter w, Vector3Int v, JsonSerializer s) { w.WriteStartArray(); w.WriteValue(v.x); w.WriteValue(v.y); w.WriteValue(v.z); w.WriteEndArray(); }
    public override Vector3Int ReadJson(JsonReader r, Type t, Vector3Int e, bool h, JsonSerializer s) { var a = JArray.Load(r); return new Vector3Int((int)a[0], (int)a[1], (int)a[2]); }
  }
  class Vector2IntConverter : JsonConverter<Vector2Int> {
    public override void WriteJson(JsonWriter w, Vector2Int v, JsonSerializer s) { w.WriteStartArray(); w.WriteValue(v.x); w.WriteValue(v.y); w.WriteEndArray(); }
    public override Vector2Int ReadJson(JsonReader r, Type t, Vector2Int e, bool h, JsonSerializer s) { var a = JArray.Load(r); return new Vector2Int((int)a[0], (int)a[1]); }
  }
  class Vector3Converter : JsonConverter<Vector3> {
    public override void WriteJson(JsonWriter w, Vector3 v, JsonSerializer s) { w.WriteStartArray(); w.WriteValue(Json.R(v.x)); w.WriteValue(Json.R(v.y)); w.WriteValue(Json.R(v.z)); w.WriteEndArray(); }
    public override Vector3 ReadJson(JsonReader r, Type t, Vector3 e, bool h, JsonSerializer s) { var a = JArray.Load(r); return new Vector3((float)a[0], (float)a[1], (float)a[2]); }
  }
  class Vector2Converter : JsonConverter<Vector2> {
    public override void WriteJson(JsonWriter w, Vector2 v, JsonSerializer s) { w.WriteStartArray(); w.WriteValue(Json.R(v.x)); w.WriteValue(Json.R(v.y)); w.WriteEndArray(); }
    public override Vector2 ReadJson(JsonReader r, Type t, Vector2 e, bool h, JsonSerializer s) { var a = JArray.Load(r); return new Vector2((float)a[0], (float)a[1]); }
  }
}
