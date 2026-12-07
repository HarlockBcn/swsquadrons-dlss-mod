using System.IO;
using System.Text.Json;

namespace SWSquadronsDLSS.Core;

/// <summary>
/// Installs the files of the "ModFiles" folder (next to the configurator) into the game folder. Every file that would be
/// overwritten is backed up first; a manifest in the game folder records what was installed so that uninstalling removes
/// exactly those files and restores the backups.
/// </summary>
public sealed class Installer
{
   public const string ManifestName = "SWSquadronsDLSS.manifest.json";
   public const string BackupFolderName = "SWSquadronsDLSS_Backup";
   public const string AddonFileName = "Luma-Star Wars Squadrons.addon";

   private sealed class Manifest
   {
      public string Version { get; set; } = "";
      public DateTime InstalledUtc { get; set; }
      public List<string> Files { get; set; } = new();        // relative paths installed by the mod
      public List<string> BackedUpFiles { get; set; } = new(); // relative paths that existed before (copied to the backup folder)
   }

   public string ModFilesFolder { get; }
   public string GameFolder { get; }

   public Installer(string modFilesFolder, string gameFolder)
   {
      ModFilesFolder = modFilesFolder;
      GameFolder = gameFolder;
   }

   public static string DefaultModFilesFolder => Path.Combine(AppContext.BaseDirectory, "ModFiles");

   private string ManifestPath => Path.Combine(GameFolder, ManifestName);
   private string BackupFolder => Path.Combine(GameFolder, BackupFolderName);

   public bool HasModFiles => Directory.Exists(ModFilesFolder) && Directory.EnumerateFiles(ModFilesFolder, "*", SearchOption.AllDirectories).Any();

   public bool IsInstalled => File.Exists(ManifestPath) || File.Exists(Path.Combine(GameFolder, AddonFileName));

   public string? InstalledVersion
   {
      get
      {
         try
         {
            return File.Exists(ManifestPath) ? JsonSerializer.Deserialize<Manifest>(File.ReadAllText(ManifestPath))?.Version : null;
         }
         catch (JsonException)
         {
            return null;
         }
      }
   }

   private Manifest? LoadManifest()
   {
      try
      {
         return File.Exists(ManifestPath) ? JsonSerializer.Deserialize<Manifest>(File.ReadAllText(ManifestPath)) : null;
      }
      catch (JsonException)
      {
         return null;
      }
   }

   private static void EnsureGameClosed()
   {
      if (GameLocator.IsGameRunning())
         throw new InvalidOperationException("STAR WARS: Squadrons is running. Close the game first.");
   }

   /// <summary>Installs (or updates) the mod. Returns the number of files copied.</summary>
   public int Install(string version)
   {
      EnsureGameClosed();
      if (!HasModFiles)
         throw new InvalidOperationException($"The mod files were not found in \"{ModFilesFolder}\".");

      var manifest = LoadManifest() ?? new Manifest();
      var sources = Directory.EnumerateFiles(ModFilesFolder, "*", SearchOption.AllDirectories).ToList();
      int copied = 0;
      foreach (var source in sources)
      {
         var relative = Path.GetRelativePath(ModFilesFolder, source);
         var target = Path.Combine(GameFolder, relative);
         // Back up a pre-existing file the first time only (an update must not back up our own previous version)
         if (File.Exists(target) && !manifest.Files.Contains(relative, StringComparer.OrdinalIgnoreCase) && !manifest.BackedUpFiles.Contains(relative, StringComparer.OrdinalIgnoreCase))
         {
            var backup = Path.Combine(BackupFolder, relative);
            Directory.CreateDirectory(Path.GetDirectoryName(backup)!);
            File.Copy(target, backup, true);
            manifest.BackedUpFiles.Add(relative);
         }
         Directory.CreateDirectory(Path.GetDirectoryName(target)!);
         File.Copy(source, target, true);
         if (!manifest.Files.Contains(relative, StringComparer.OrdinalIgnoreCase))
            manifest.Files.Add(relative);
         copied++;
      }
      manifest.Version = version;
      manifest.InstalledUtc = DateTime.UtcNow;
      File.WriteAllText(ManifestPath, JsonSerializer.Serialize(manifest, new JsonSerializerOptions { WriteIndented = true }));
      return copied;
   }

   /// <summary>Removes the mod's files and restores the backed up originals. ReShade.ini and the game profile are kept.</summary>
   public int Uninstall()
   {
      EnsureGameClosed();
      var manifest = LoadManifest();
      var files = manifest?.Files ?? new List<string> { AddonFileName };
      int removed = 0;
      foreach (var relative in files)
      {
         var target = Path.Combine(GameFolder, relative);
         if (File.Exists(target))
         {
            File.Delete(target);
            removed++;
         }
      }
      foreach (var relative in manifest?.BackedUpFiles ?? new List<string>())
      {
         var backup = Path.Combine(BackupFolder, relative);
         if (File.Exists(backup))
         {
            var target = Path.Combine(GameFolder, relative);
            Directory.CreateDirectory(Path.GetDirectoryName(target)!);
            File.Copy(backup, target, true);
         }
      }
      // Empty folders the mod created (e.g. Luma\Star Wars Squadrons)
      foreach (var dir in files.Select(f => Path.GetDirectoryName(Path.Combine(GameFolder, f))).Where(d => d != null).Distinct().OrderByDescending(d => d!.Length))
      {
         var current = dir!;
         while (current.Length > GameFolder.Length && Directory.Exists(current) && !Directory.EnumerateFileSystemEntries(current).Any())
         {
            Directory.Delete(current);
            current = Path.GetDirectoryName(current)!;
         }
      }
      if (Directory.Exists(BackupFolder))
         Directory.Delete(BackupFolder, true);
      if (File.Exists(ManifestPath))
         File.Delete(ManifestPath);
      return removed;
   }
}
