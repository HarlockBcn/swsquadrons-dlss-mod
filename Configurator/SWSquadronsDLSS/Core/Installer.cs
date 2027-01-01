using System.IO;
using System.Security.Cryptography;
using System.Text.Json;

namespace SWSquadronsDLSS.Core;

/// <summary>
/// Installs the files of the "ModFiles" folder (next to the configurator) into the game folder. Every file that would be
/// overwritten is backed up first, and a manifest in the game folder records what was installed. Uninstalling also removes
/// what the mod generated while running, and never leaves an injected DLL behind: Easy Anti-Cheat objects to them.
/// </summary>
public sealed class Installer
{
   public const string ManifestName = "SWSquadronsDLSS.manifest.json";
   public const string BackupFolderName = "SWSquadronsDLSS_Backup";
   public const string AddonFileName = "Luma-Star Wars Squadrons.addon";

   private const string ReShadeDll = "dxgi.dll";
   private const string DlssDll = "nvngx_dlss.dll";
   /// <summary>DLLs the game doesn't ship: none may stay next to the exe after uninstalling, whoever put it there.</summary>
   private static readonly string[] InjectedDlls = { ReShadeDll, DlssDll };
   /// <summary>Folders that only the mod creates, removed whole (the add-on also writes compiled shaders into "Luma").</summary>
   private static readonly string[] ModFolders = { "Luma", "SWSquadronsDLSS_Effects" };
   private static readonly string[] LogPatterns = { "ReShade.log*", "SWS_FrameLog*.txt", "SWS_VRDiag*.txt" };
   /// <summary>Suffix, in the backup folder, of the user's own DLLs that uninstalling doesn't put back.</summary>
   private const string SetAsideSuffix = ".original";

   /// <summary>What uninstalling will do (paths relative to the game folder).</summary>
   public sealed class UninstallPlan
   {
      public List<string> Files { get; } = new();        // deleted
      public List<string> Folders { get; } = new();      // deleted whole
      public List<string> Restore { get; } = new();      // put back from the backup folder
      public List<string> SetAside { get; } = new();     // DLLs in the game that aren't the mod's: moved to the backup folder
      public List<string> KeepBackup { get; } = new();   // same, already in the backup folder: kept there
   }

   public sealed record UninstallResult(int Removed, IReadOnlyList<string> SetAside);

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

   /// <summary>Files of the mod without an install, e.g. left by the uninstaller of v0.2.1 and older.</summary>
   public bool HasLeftovers => !IsInstalled && (File.Exists(Path.Combine(GameFolder, DlssDll)) || ModFolders.Any(f => Directory.Exists(Path.Combine(GameFolder, f))));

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

   private static bool SameContent(string a, string b)
   {
      if (!File.Exists(a) || !File.Exists(b) || new FileInfo(a).Length != new FileInfo(b).Length)
         return false;
      using var streamA = File.OpenRead(a);
      using var streamB = File.OpenRead(b);
      return SHA256.HashData(streamA).AsSpan().SequenceEqual(SHA256.HashData(streamB));
   }

   private static bool IsInModFolder(string relative) =>
      ModFolders.Any(f => relative.StartsWith(f + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase));

   private static bool IsInjectedDll(string relative) => InjectedDlls.Contains(relative, StringComparer.OrdinalIgnoreCase);

   private string InGame(string relative) => Path.Combine(GameFolder, relative);

   /// <summary>Lists what <see cref="Uninstall"/> will do, without changing anything.</summary>
   public UninstallPlan PlanUninstall()
   {
      var plan = new UninstallPlan();
      var installed = LoadManifest()?.Files ?? new List<string>();

      // Installed files. Without a manifest (manual copies, older uninstallers) a DLL is the mod's if it's the one it ships
      plan.Files.AddRange(installed.Append(AddonFileName).Distinct(StringComparer.OrdinalIgnoreCase)
         .Where(f => !IsInModFolder(f) && File.Exists(InGame(f))));
      foreach (var dll in InjectedDlls.Where(d => File.Exists(InGame(d)) && !plan.Files.Contains(d, StringComparer.OrdinalIgnoreCase)))
         (SameContent(InGame(dll), Path.Combine(ModFilesFolder, dll)) ? plan.Files : plan.SetAside).Add(dll);
      plan.Folders.AddRange(ModFolders.Where(f => Directory.Exists(InGame(f))));

      // Backups. Installing over a copy of the mod that had no manifest backed up the mod's own files: those aren't originals
      if (Directory.Exists(BackupFolder))
      {
         foreach (var backup in Directory.EnumerateFiles(BackupFolder, "*", SearchOption.AllDirectories))
         {
            var relative = Path.GetRelativePath(BackupFolder, backup);
            if (IsSetAsideName(relative) || IsInModFolder(relative) || relative.Equals(AddonFileName, StringComparison.OrdinalIgnoreCase))
               continue;
            if (!IsInjectedDll(relative))
               plan.Restore.Add(relative);
            else if (!SameContent(backup, InGame(relative)) && !SameContent(backup, Path.Combine(ModFilesFolder, relative)))
               plan.KeepBackup.Add(relative);
         }
      }

      foreach (var pattern in LogPatterns)
         plan.Files.AddRange(Directory.EnumerateFiles(GameFolder, pattern).Select(f => Path.GetFileName(f)));

      // ReShade's configuration came with the mod, unless the user already had ReShade
      bool ownReShade = Directory.Exists(InGame("reshade-shaders")) ||
         plan.SetAside.Concat(plan.KeepBackup).Contains(ReShadeDll, StringComparer.OrdinalIgnoreCase);
      if (!ownReShade)
      {
         plan.Files.AddRange(new[] { "ReShade.ini", "ReShadeVR.ini" }.Where(f => File.Exists(InGame(f))));
         // ReShade creates an empty preset; one with content was made by the user
         var preset = new FileInfo(InGame("ReShadePreset.ini"));
         if (preset.Exists && preset.Length == 0)
            plan.Files.Add(preset.Name);
      }
      return plan;
   }

   private static bool IsSetAsideName(string relative) =>
      InjectedDlls.Any(d => relative.StartsWith(d + SetAsideSuffix, StringComparison.OrdinalIgnoreCase));

   /// <summary>Moves a DLL to the backup folder under a name that nothing loads. Returns its path relative to the game folder.</summary>
   private string SetAside(string source, string dll)
   {
      Directory.CreateDirectory(BackupFolder);
      var name = dll + SetAsideSuffix;
      for (int i = 2; File.Exists(Path.Combine(BackupFolder, name)); i++)
         name = $"{dll}{SetAsideSuffix}{i}";
      File.Move(source, Path.Combine(BackupFolder, name));
      return Path.Combine(BackupFolderName, name);
   }

   /// <summary>
   /// Removes everything the mod added to the game folder and restores the backed up originals, except injected DLLs (e.g. a
   /// ReShade of the user's): those stay in the backup folder. The game profile is not touched.
   /// </summary>
   public UninstallResult Uninstall()
   {
      EnsureGameClosed();
      var plan = PlanUninstall();
      var installed = LoadManifest()?.Files ?? new List<string>();
      var setAside = new List<string>();
      int removed = 0;

      // If something fails the manifest is still there, so uninstalling can be repeated
      foreach (var relative in plan.Files)
      {
         File.Delete(InGame(relative));
         removed++;
      }
      foreach (var dll in plan.SetAside)
         setAside.Add(SetAside(InGame(dll), dll));
      foreach (var folder in plan.Folders)
      {
         removed += Directory.EnumerateFiles(InGame(folder), "*", SearchOption.AllDirectories).Count();
         Directory.Delete(InGame(folder), true);
      }
      // Empty folders left by other installed files
      foreach (var dir in installed.Select(f => Path.GetDirectoryName(InGame(f))!).Distinct().OrderByDescending(d => d.Length))
      {
         var current = dir;
         while (current.Length > GameFolder.Length && Directory.Exists(current) && !Directory.EnumerateFileSystemEntries(current).Any())
         {
            Directory.Delete(current);
            current = Path.GetDirectoryName(current)!;
         }
      }
      foreach (var relative in plan.Restore)
      {
         Directory.CreateDirectory(Path.GetDirectoryName(InGame(relative))!);
         File.Copy(Path.Combine(BackupFolder, relative), InGame(relative), true);
      }
      foreach (var dll in plan.KeepBackup)
         setAside.Add(SetAside(Path.Combine(BackupFolder, dll), dll));
      // Only the DLLs set aside (now or by an earlier uninstall) stay in the backup folder
      if (Directory.Exists(BackupFolder))
      {
         foreach (var file in Directory.GetFiles(BackupFolder).Where(f => !IsSetAsideName(Path.GetFileName(f))))
            File.Delete(file);
         foreach (var dir in Directory.GetDirectories(BackupFolder))
            Directory.Delete(dir, true);
         if (!Directory.EnumerateFileSystemEntries(BackupFolder).Any())
            Directory.Delete(BackupFolder);
      }
      File.Delete(ManifestPath);
      return new UninstallResult(removed, setAside);
   }
}
