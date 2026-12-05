using System;
using System.Collections.Generic;
using System.Linq;
using Mudit.TimberMind.Core;
using Timberborn.DistributionSystem;
using Timberborn.Forestry;
using Timberborn.Planting;
using Timberborn.TemplateSystem;
using Timberborn.TimeSystem;
using Timberborn.WorkSystem;
using Timberborn.ScienceSystem;
using UnityEngine;

namespace Mudit.TimberMind.Capabilities {
  public class SpeedA : GameAction<SpeedA.In> {
    public class In {
      [Bounds(0, 3), Doc("UI speed index: 0 pause, 1 = 1x, 2 = 2x, 3 = 3x. The 3x button runs at timescale 7. Provide speed, button, or timescale.")] public int? Speed { get; set; }
      [Doc("UI button label: pause, 1x, 2x or 3x. '7x' is accepted as an alias for the 3x button.")] public string Button { get; set; }
      [Doc("SpeedManager timescale: 0, 1, 3 or 7 (not the button label). 7 is the 3x button; 3 is the 2x button.")] public int? Timescale { get; set; }
    }
    public override string Name => "speed.set"; public override bool SupportsDryRun => true;
    public override string Description => "Set the game's UI speed. The on-screen buttons are labeled 1x/2x/3x but run at timescale 1/3/7. Accepts {speed:3} (index), {button:'3x'} or {timescale:7}. Returns index, uiLabel and timescale. Default when not placing or handling an emergency is the fastest button (index 3, UI '3x', timescale 7). Mapping: 0 pause/0, 1 1x/1, 2 2x/3, 3 3x/7.";
    public override string[] Tags => new[] { "core" };
    public override object Example => new { button = "3x" };
    protected override object Run(In a, BridgeContext c, bool dry) {
      if (!Planning.TryResolveSpeed(a.Speed, a.Button, a.Timescale, out var index, out var err))
        throw new BridgeException(400, a.Speed == null && string.IsNullOrEmpty(a.Button) && a.Timescale == null ? "missing_field" : "bad_enum", err);
      var s = c.Get<SpeedManager>();
      var before = GameState.Speed(c);
      var timescale = Planning.TimescaleForIndex(index);
      if (!dry) s.ChangeSpeed(timescale);
      // ChangeSpeed is applied on the game's next late-update tick, so CurrentSpeed still holds the old value here. Compute `after` from the request.
      var after = Planning.SpeedState(index);
      return Ok.Of(dry, new { before, after }, "speed");
    }
  }
  public class WorkingHoursA : GameAction<WorkingHoursA.In> {
    public class In { [Req, Bounds(1, 24), Doc("hours worked per day (game default 16)")] public int Hours { get; set; } }
    public override string Name => "workingHours.set"; public override bool SupportsDryRun => true;
    public override string Description => "Working hours per day. More hours = more output but less rest/wellbeing.";
    public override string[] Tags => new[] { "population" };
    protected override object Run(In a, BridgeContext c, bool dry) {
      var w = c.Get<WorkingHoursManager>(); var before = w.WorkedPartOfDay * 24f;
      if (!dry) w.WorkedPartOfDay = a.Hours / 24f;
      return Ok.Of(dry, new { before = Json.R(before, 1), after = a.Hours }, "workingHours");
    }
  }
  public class DistributionGoodA : GameAction<DistributionGoodA.In> {
    public class In { [Req, EntityId] public string District { get; set; } [Req] public string Good { get; set; } public ImportOption? ImportOption { get; set; } [Bounds(0, 1)] public float? ExportThreshold { get; set; } }
    public override string Name => "distribution.setGood"; public override bool SupportsDryRun => true;
    public override string Description => "Per-district per-good import option (Disabled|Auto|Forced) and export threshold (0..1 fill).";
    public override string[] Tags => new[] { "districts", "economy" };
    protected override object Run(In a, BridgeContext c, bool dry) {
      GameState.Good(c, a.Good);
      var s = GameState.District(c, a.District).GetComponent<DistrictDistributionSetting>() ?? throw new BridgeException(409, "wrong_entity", "no distribution settings");
      var g = s.GetGoodDistributionSetting(a.Good) ?? throw new BridgeException(400, "bad_id", $"good {a.Good} not distributable");
      var before = new { importOption = g.ImportOption.ToString(), exportThreshold = g.ExportThreshold };
      if (!dry) { if (a.ImportOption.HasValue) g.SetImportOption(a.ImportOption.Value); if (a.ExportThreshold.HasValue) g.SetExportThreshold(a.ExportThreshold.Value); }
      return Ok.Of(dry, new { before }, a.Good);
    }
  }
  public class DistributionDistrictA : GameAction<DistributionDistrictA.In> {
    public class In { [Req, EntityId] public string District { get; set; } public ImportOption? ImportOption { get; set; } [Bounds(0, 100)] public int? ExportThreshold { get; set; } public bool? Reset { get; set; } }
    public override string Name => "distribution.setDistrict"; public override bool SupportsDryRun => true;
    public override string Description => "Set import option / export threshold for all goods of a district, or reset to defaults.";
    public override string[] Tags => new[] { "districts" };
    protected override object Run(In a, BridgeContext c, bool dry) {
      var s = GameState.District(c, a.District).GetComponent<DistrictDistributionSetting>() ?? throw new BridgeException(409, "wrong_entity", "no distribution settings");
      if (!dry) { if (a.Reset == true) s.ResetToDefault(); if (a.ImportOption.HasValue) s.SetDistrictImportOption(a.ImportOption.Value); if (a.ExportThreshold.HasValue) s.SetDistrictExportThreshold(a.ExportThreshold.Value); }
      return Ok.Of(dry, null, a.District);
    }
  }
  public class DefaultWorkerTypeA : GameAction<DefaultWorkerTypeA.In> {
    public class In { [Req, EntityId] public string District { get; set; } [Req, OneOf("Beaver", "Bot")] public string WorkerType { get; set; } }
    public override string Name => "district.setDefaultWorkerType"; public override bool SupportsDryRun => true;
    public override string Description => "Default worker type for new workplaces in a district.";
    public override string[] Tags => new[] { "districts" };
    protected override object Run(In a, BridgeContext c, bool dry) {
      var d = GameState.District(c, a.District).GetComponent<DistrictDefaultWorkerType>() ?? throw new BridgeException(409, "wrong_entity", "no default worker type");
      var before = d.WorkerType; if (!dry) d.SetWorkerType(a.WorkerType); return Ok.Of(dry, new { before }, a.District);
    }
  }
  public class UnlockWorkerTypeA : GameAction<UnlockWorkerTypeA.In> {
    public class In { [Req] public string Template { get; set; } [Req, OneOf("Beaver", "Bot")] public string WorkerType { get; set; } }
    public override string Name => "unlock.workerType"; public override bool SupportsDryRun => true;
    public override string Description => "Spend science to allow a worker type (usually Bot) in a workplace template.";
    public override string[] Tags => new[] { "science" };
    protected override object Run(In a, BridgeContext c, bool dry) {
      var u = c.Get<WorkplaceUnlockingService>(); var ut = new UnlockableWorkerType(a.Template, a.WorkerType);
      if (u.Unlocked(ut)) return new { already = true };
      if (!u.Unlockable(ut)) throw new BridgeException(409, "not_enough_science", $"need {u.GetUnlockCost(ut)} science");
      if (!dry) u.Unlock(ut); return Ok.Of(dry, new { cost = u.GetUnlockCost(ut) }, a.Template);
    }
  }

  public class AreaIn {
    [Doc("explicit cells [[x,y,z],...]")] public List<int[]> Coords { get; set; }
    [Doc("[x0,y0,x1,y1] rectangle at level z")] public int[] Bbox { get; set; }
    [Doc("level for bbox (terrain surface z the cells sit on)")] public int? Z { get; set; }
    public List<Vector3Int> Cells() {
      var l = new List<Vector3Int>();
      if (Coords != null) foreach (var c in Coords) { if (c.Length != 3) throw new BridgeException(400, "type_mismatch", "each coord must be [x,y,z]"); l.Add(new Vector3Int(c[0], c[1], c[2])); }
      if (Bbox != null) {
        if (Bbox.Length != 4 || Z == null) throw new BridgeException(400, "missing_field", "bbox needs [x0,y0,x1,y1] and z");
        for (int x = Math.Min(Bbox[0], Bbox[2]); x <= Math.Max(Bbox[0], Bbox[2]); x++) for (int y = Math.Min(Bbox[1], Bbox[3]); y <= Math.Max(Bbox[1], Bbox[3]); y++) l.Add(new Vector3Int(x, y, Z.Value));
      }
      if (l.Count == 0) throw new BridgeException(400, "missing_field", "give coords or bbox+z");
      if (l.Count > 10000) throw new BridgeException(400, "out_of_range", "max 10000 cells");
      return l;
    }
  }
  public class TreeCuttingA : GameAction<TreeCuttingA.In> {
    public class In : AreaIn { [Req, Doc("true = mark for cutting, false = unmark")] public bool Mark { get; set; } }
    public override string Name => "treeCutting.mark"; public override bool SupportsDryRun => true;
    public override string Description => "Mark/unmark cells as tree-cutting area (lumberjacks only cut inside).";
    public override string[] Tags => new[] { "nature", "core" };
    protected override object Run(In a, BridgeContext c, bool dry) {
      var cells = a.Cells(); var t = c.Get<TreeCuttingArea>();
      if (!dry) { if (a.Mark) t.AddCoordinates(cells); else t.RemoveCoordinates(cells); }
      return Ok.Of(dry, new { cells = cells.Count, withTrees = cells.Count(t.HasYielder) }, "treeCuttingArea");
    }
  }
  public class PlantingA : GameAction<PlantingA.In> {
    public class In : AreaIn { [Doc("plantable template (e.g. Carrot, Birch, Pine); omit with mark=false to clear")] public string Plantable { get; set; } [Req] public bool Mark { get; set; } }
    public override string Name => "planting.mark"; public override bool SupportsDryRun => true;
    public override string Description => "Mark cells for planting a crop/tree (farmers/foresters plant there) or clear marks. Invalid cells are skipped exactly like the planting tool.";
    public override string[] Tags => new[] { "nature", "food", "core" };
    protected override object Run(In a, BridgeContext c, bool dry) {
      var cells = a.Cells(); var ps = c.Get<PlantingService>();
      if (!a.Mark) { var had = cells.Where(ps.IsResourceAt).ToList(); if (!dry) foreach (var x in had) ps.UnsetPlantingCoordinates(x); return Ok.Of(dry, new { unmarked = had.Count }, "planting"); }
      if (string.IsNullOrEmpty(a.Plantable)) throw new BridgeException(400, "missing_field", "plantable required when mark=true");
      var all = c.Get<TemplateService>().GetAll<PlantableSpec>().Select(p => p.TemplateName).ToList();
      if (!all.Contains(a.Plantable)) throw new BridgeException(400, "bad_enum", $"unknown plantable '{a.Plantable}'", all);
      var v = c.Get<PlantingAreaValidator>(); var ok = cells.Where(x => v.CanPlant(x, a.Plantable)).ToList();
      if (!dry) foreach (var x in ok) ps.SetPlantingCoordinates(x, a.Plantable);
      return Ok.Of(dry, new { requested = cells.Count, marked = ok.Count, skipped = cells.Count - ok.Count }, "planting");
    }
  }
  public class PlantablesQ : Query<NoInput> {
    public override string Name => "specs.plantables"; public override string Description => "Plantable crops/trees with resource group and plant time.";
    public override string[] Tags => new[] { "specs", "nature" };
    protected override object Get(NoInput a, BridgeContext c) => c.Get<TemplateService>().GetAll<PlantableSpec>().Select(p => new { plantable = p.TemplateName, group = p.ResourceGroup, plantHours = p.PlantTimeInHours }).ToList();
  }
}
