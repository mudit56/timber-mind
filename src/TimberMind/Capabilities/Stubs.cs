using Mudit.TimberMind.Core;

namespace Mudit.TimberMind.Capabilities { }

namespace Mudit.TimberMind.Core {
  /// <summary>Specified in docs/capabilities (registry spec) but not implemented yet: listed with implemented:false, return 501.</summary>
  public static class Stubs {
    static StubCapability Q(string n, string d, params string[] t) => new StubCapability(n, CapabilityKind.Query, d, t);
    static StubCapability A(string n, string d, params string[] t) => new StubCapability(n, CapabilityKind.Action, d, t);
    public static readonly StubCapability[] All = {
      Q("specs.needs", "Need specs (hunger, thirst, sleep, ...)", "specs"),
      Q("district.goodHistory", "Stock history samples for a good", "economy"),
      Q("district.migration", "Migration rules per district", "districts"),
      Q("district.populationBalance", "Births/deaths/bots per district", "districts"),
      Q("character.get", "One beaver/bot in detail (needs, age, activity)", "population"),
      Q("entity.at", "Entities at a map cell", "map"),
      Q("consumers", "Good-consuming buildings (attractions, fuel users)", "buildings"),
      Q("notifications", "In-game notification log", "alerts"),
      Q("wonders", "Wonders and activation state", "buildings"),
      Q("map.region", "Terrain/water/contamination/moisture grid for a rectangle", "map", "water"),
      Q("water.sources", "Water and badwater sources with strength", "water"),
      Q("water.gauges", "Stream gauges and water sensors", "water"),
      Q("water.flow", "Water flow per column", "water"),
      Q("nature.list", "Trees, bushes, crops with growth/dying state", "nature"),
      Q("planting.areas", "Marked planting cells and cutting area", "nature"),
      Q("connectivity", "Road reachability between buildings", "buildings"),
      Q("automation.list", "Levers, sensors, logic gates", "automation"),
      Q("ziplines", "Zipline towers and connections", "buildings"),
      Q("placement.suggest", "Ranked valid placements in an area", "build"),
      A("placeLine", "Place along a line like drag tools", "build"),
      A("placeRect", "Place a rectangle like drag tools", "build"),
      A("recoveredGoods.delete", "Delete a recovered goods stack", "build"),
      A("building.copySettings", "Copy settings from one building to others", "buildings"),
      A("migration.setRule", "District migration minimum/allow flags", "districts"),
      A("migration.move", "Move population between districts", "districts"),
      A("throttlingValve.set", "Throttling valve outflow limit / reaction speed", "water"),
      A("automation.connect", "Wire an automatable input to a transmitter", "automation"),
      A("automation.reset", "Reset an automation partition", "automation"),
      A("sensor.configure", "Configure sensors / logic (modes, thresholds)", "automation"),
      A("streamGauge.reset", "Reset stream gauge highest level", "water"),
      A("httpAdapter.configure", "HTTP adapter webhook config", "automation"),
      A("generator.set", "Adjustable generator strength / flip rotation", "power"),
      A("planting.prioritize", "Farm/forester preferred plantable", "nature"),
      A("gathering.prioritize", "Gatherer preferred resource", "nature"),
      A("wonder.activate", "Activate a wonder", "buildings"),
      A("dynamite.trigger", "Detonate dynamite", "build"),
      A("zipline.connect", "Connect zipline towers", "build"),
      A("zipline.disconnect", "Disconnect zipline towers", "build"),
      A("cosmetic.set", "Lights, decals, fireworks, speakers", "cosmetic"),
      A("game.save", "Save the game", "core"),
    };
  }
}
