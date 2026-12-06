using System;
using Bindito.Core;
using Mudit.TimberMind.Http;
using Timberborn.HttpApiSystem;
using Timberborn.ModManagerScene;
using Timberborn.SingletonSystem;
using UnityEngine;

namespace Mudit.TimberMind.Core {
  public class TimberMindStarter : IModStarter {
    public static string ModPath;
    public void StartMod(IModEnvironment env) {
      ModPath = env?.ModPath;
      Debug.Log($"[TimberMind] Timber Mind {typeof(TimberMindStarter).Assembly.GetName().Version.ToString(3)} loaded from {ModPath}");
    }
  }

  [Context("Game")]
  public class TimberMindConfigurator : Configurator {
    protected override void Configure() {
      Bind<MainThreadDispatcher>().AsSingleton();
      Bind<EventRecorder>().AsSingleton();
      Bind<Mudit.TimberMind.Capabilities.Watchdog>().AsSingleton();
      Bind<TimberMindEndpoint>().AsSingleton();
      MultiBind<IHttpApiEndpoint>().ToExisting<TimberMindEndpoint>();
      Bind<AutoStarter>().AsSingleton();
    }
  }

  /// <summary>Starts the vanilla HTTP API after load when config.autoStartHttpApi is true.</summary>
  public class AutoStarter : IPostLoadableSingleton {
    readonly HttpApi _api;
    public AutoStarter(HttpApi api) { _api = api; }
    public void PostLoad() {
      try {
        if (TimberMindConfig.Current.autoStartHttpApi && !_api.IsRunning) _api.Start();
        Debug.Log(_api.IsRunning ? $"[TimberMind] console: {_api.Url}bridge/ui  AI: {_api.Url}bridge/ai" : "[TimberMind] HTTP API not running: " + _api.ErrorMessage);
      } catch (Exception e) { Debug.LogWarning("[TimberMind] autostart failed: " + e.Message); }
    }
  }
}
