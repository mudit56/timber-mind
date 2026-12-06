// Minimal stand-ins for the few game/Unity symbols that the ledger, config and JSON helpers touch,
// so those mod files compile and run here without Timberborn's DLLs. Test-only; never shipped.
namespace Timberborn.PlatformUtilities {
  public static class UserDataFolder { public static string Folder = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "tm-puretests-userdata"); }
}
namespace UnityEngine {
  public static class Debug {
    public static void Log(object m) { }
    public static void LogWarning(object m) { }
    public static void LogException(System.Exception e) { }
  }
  public struct Vector3Int { public int x, y, z; public Vector3Int(int x, int y, int z) { this.x = x; this.y = y; this.z = z; } }
  public struct Vector2Int { public int x, y; public Vector2Int(int x, int y) { this.x = x; this.y = y; } }
  public struct Vector3 { public float x, y, z; public Vector3(float x, float y, float z) { this.x = x; this.y = y; this.z = z; } }
  public struct Vector2 { public float x, y; public Vector2(float x, float y) { this.x = x; this.y = y; } }
}
namespace Mudit.TimberMind.Core {
  /// <summary>Stand-in: the real BridgeContext resolves game services.</summary>
  public class BridgeContext { }
}
