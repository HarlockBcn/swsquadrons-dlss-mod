using System.IO;
using System.Text.Json;

namespace SWSquadronsDLSS.Core;

/// <summary>The configurator's own preferences (%APPDATA%\SWSquadronsDLSS\config.json).</summary>
public sealed class AppConfig
{
   public string? GameFolder { get; set; }
   public bool CheckUpdatesOnStartup { get; set; } = true;
   public string? SkippedVersion { get; set; }

   private static string FilePath => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "SWSquadronsDLSS", "config.json");

   public static AppConfig Load()
   {
      try
      {
         if (File.Exists(FilePath))
            return JsonSerializer.Deserialize<AppConfig>(File.ReadAllText(FilePath)) ?? new AppConfig();
      }
      catch (Exception e) when (e is IOException or JsonException or UnauthorizedAccessException)
      {
      }
      return new AppConfig();
   }

   public void Save()
   {
      try
      {
         Directory.CreateDirectory(Path.GetDirectoryName(FilePath)!);
         File.WriteAllText(FilePath, JsonSerializer.Serialize(this, new JsonSerializerOptions { WriteIndented = true }));
      }
      catch (Exception e) when (e is IOException or UnauthorizedAccessException)
      {
      }
   }
}
