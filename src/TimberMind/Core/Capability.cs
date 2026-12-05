using System;
using System.Collections.Generic;
using Newtonsoft.Json.Linq;

namespace Mudit.TimberMind.Core {
  public enum CapabilityKind { Query, Action }

  [AttributeUsage(AttributeTargets.Property)] public sealed class ReqAttribute : Attribute { }
  [AttributeUsage(AttributeTargets.Property)] public sealed class DocAttribute : Attribute { public string Text; public DocAttribute(string t) { Text = t; } }
  [AttributeUsage(AttributeTargets.Property)] public sealed class BoundsAttribute : Attribute {
    public double Min, Max; public BoundsAttribute(double min, double max) { Min = min; Max = max; } }
  [AttributeUsage(AttributeTargets.Property)] public sealed class OneOfAttribute : Attribute {
    public string[] Values; public OneOfAttribute(params string[] v) { Values = v; } }
  [AttributeUsage(AttributeTargets.Property)] public sealed class EntityIdAttribute : Attribute { }
  /// <summary>Marks a capability class excluded from auto-registration.</summary>
  [AttributeUsage(AttributeTargets.Class)] public sealed class HiddenCapabilityAttribute : Attribute { }

  public sealed class NoInput { }

  public class BridgeException : Exception {
    public int Status; public string Code; public object Details;
    public BridgeException(int status, string code, string message, object details = null) : base(message) { Status = status; Code = code; Details = details; }
  }

  public interface ICapability {
    string Name { get; }
    CapabilityKind Kind { get; }
    string Description { get; }
    string[] Tags { get; }
    string Cost { get; }
    bool SupportsDryRun { get; }
    bool MainThread { get; }
    bool Implemented { get; }
    bool Dev { get; }
    Type InputType { get; }
    object Example { get; }
    object OutputShape { get; }
    object Execute(JObject input, BridgeContext ctx, bool dryRun);
  }

  /// <summary>Base class: TIn is a POCO input; Run returns any serializable object.</summary>
  public abstract class Capability<TIn> : ICapability where TIn : class, new() {
    public abstract string Name { get; }
    public abstract CapabilityKind Kind { get; }
    public abstract string Description { get; }
    public virtual string[] Tags => Array.Empty<string>();
    public virtual string Cost => "cheap";
    public virtual bool SupportsDryRun => false;
    public virtual bool MainThread => true;
    public virtual bool Implemented => true;
    public virtual bool Dev => false;
    public Type InputType => typeof(TIn);
    public virtual object Example => null;
    public virtual object OutputShape => null;
    public object Execute(JObject input, BridgeContext ctx, bool dryRun) {
      var obj = input == null ? new TIn() : input.ToObject<TIn>(Json.Serializer);
      return Run(obj, ctx, dryRun);
    }
    protected abstract object Run(TIn input, BridgeContext ctx, bool dryRun);
  }

  public abstract class Query<TIn> : Capability<TIn> where TIn : class, new() {
    public override CapabilityKind Kind => CapabilityKind.Query;
    protected override object Run(TIn input, BridgeContext ctx, bool dryRun) => Get(input, ctx);
    protected abstract object Get(TIn input, BridgeContext ctx);
  }

  public abstract class GameAction<TIn> : Capability<TIn> where TIn : class, new() {
    public override CapabilityKind Kind => CapabilityKind.Action;
  }

  /// <summary>Placeholder for registry entries specified in capabilities.md but not implemented yet.</summary>
  public sealed class StubCapability : ICapability {
    public StubCapability(string name, CapabilityKind kind, string description, params string[] tags) { Name = name; Kind = kind; Description = description; Tags = tags; }
    public string Name { get; }
    public CapabilityKind Kind { get; }
    public string Description { get; }
    public string[] Tags { get; }
    public string Cost => "n/a";
    public bool SupportsDryRun => false;
    public bool MainThread => false;
    public bool Implemented => false;
    public bool Dev => false;
    public Type InputType => typeof(JObject);
    public object Example => null;
    public object OutputShape => null;
    public object Execute(JObject input, BridgeContext ctx, bool dryRun) => throw new BridgeException(501, "not_implemented", $"'{Name}' is specified but not implemented yet. Use entity.invoke or entity.components as a fallback.");
  }

  public sealed class Ok {
    public bool ok = true; public bool dryRun; public List<string> changed = new List<string>(); public object result;
    public static Ok Of(bool dryRun, object result = null, params string[] changed) { var o = new Ok { dryRun = dryRun, result = result }; o.changed.AddRange(changed); return o; }
  }
}
