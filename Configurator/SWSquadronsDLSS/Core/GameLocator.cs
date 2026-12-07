using System.Diagnostics;
using System.IO;
using Microsoft.Win32;

namespace SWSquadronsDLSS.Core;

public static class GameLocator
{
   public const string GameExe = "starwarssquadrons.exe";
   public const string LauncherExe = "starwarssquadrons_launcher.exe";

   public static bool IsGameFolder(string? folder) =>
      !string.IsNullOrWhiteSpace(folder) && File.Exists(Path.Combine(folder, GameExe));

   /// <summary>EA app / Origin registry entries, then common install folders.</summary>
   public static string? Find()
   {
      string[] registryKeys =
      {
         @"SOFTWARE\WOW6432Node\EA Games\STAR WARS Squadrons",
         @"SOFTWARE\EA Games\STAR WARS Squadrons",
         @"SOFTWARE\WOW6432Node\Electronic Arts\STAR WARS Squadrons",
      };
      foreach (var keyPath in registryKeys)
      {
         using var key = Registry.LocalMachine.OpenSubKey(keyPath);
         foreach (var valueName in new[] { "Install Dir", "InstallDir", "InstallLocation" })
         {
            if (key?.GetValue(valueName) is string dir && IsGameFolder(dir))
               return Path.GetFullPath(dir);
         }
      }
      // Uninstall entries by display name
      foreach (var root in new[] { @"SOFTWARE\WOW6432Node\Microsoft\Windows\CurrentVersion\Uninstall", @"SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall" })
      {
         using var uninstall = Registry.LocalMachine.OpenSubKey(root);
         if (uninstall == null)
            continue;
         foreach (var name in uninstall.GetSubKeyNames())
         {
            using var entry = uninstall.OpenSubKey(name);
            if (entry?.GetValue("DisplayName") is string display && display.Contains("Squadrons", StringComparison.OrdinalIgnoreCase) &&
                entry.GetValue("InstallLocation") is string location && IsGameFolder(location))
               return Path.GetFullPath(location);
         }
      }
      foreach (var drive in DriveInfo.GetDrives().Where(d => d.DriveType == DriveType.Fixed && d.IsReady))
      {
         foreach (var relative in new[] { @"EA Games\STAR WARS Squadrons", @"Program Files\EA Games\STAR WARS Squadrons", @"Program Files (x86)\Origin Games\STAR WARS Squadrons",
                     @"Program Files\Electronic Arts\STAR WARS Squadrons", @"SteamLibrary\steamapps\common\STAR WARS Squadrons", @"Program Files (x86)\Steam\steamapps\common\STAR WARS Squadrons" })
         {
            var candidate = Path.Combine(drive.RootDirectory.FullName, relative);
            if (IsGameFolder(candidate))
               return candidate;
         }
      }
      return null;
   }

   public static bool IsGameRunning() =>
      Process.GetProcessesByName("starwarssquadrons").Length > 0 || Process.GetProcessesByName("starwarssquadrons_launcher").Length > 0;

   /// <summary>
   /// Easy Anti-Cheat blocks the injected mod. EAC is considered off when its launcher was replaced by the game executable
   /// (the usual offline setup) or its DLL is renamed.
   /// </summary>
   public static bool IsEacActive(string folder)
   {
      var eacDll = Path.Combine(folder, "EasyAntiCheat", "EasyAntiCheat_x64.dll");
      var launcher = new FileInfo(Path.Combine(folder, LauncherExe));
      var game = new FileInfo(Path.Combine(folder, GameExe));
      bool launcherIsGame = launcher.Exists && game.Exists && launcher.Length == game.Length;
      return File.Exists(eacDll) && !launcherIsGame;
   }

   public static string LaunchTarget(string folder)
   {
      var launcher = Path.Combine(folder, LauncherExe);
      return File.Exists(launcher) ? launcher : Path.Combine(folder, GameExe);
   }
}
