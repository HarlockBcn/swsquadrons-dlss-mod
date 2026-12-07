using System.Diagnostics;
using System.IO;
using Microsoft.Win32;

namespace SWSquadronsDLSS.Core;

public static class SystemInfo
{
   /// <summary>Display adapter names from the device class registry (no WMI dependency).</summary>
   public static IReadOnlyList<string> GetGpus()
   {
      var gpus = new List<string>();
      using var cls = Registry.LocalMachine.OpenSubKey(@"SYSTEM\CurrentControlSet\Control\Class\{4d36e968-e325-11ce-bfc1-08002be10318}");
      if (cls == null)
         return gpus;
      foreach (var name in cls.GetSubKeyNames().Where(n => n.Length == 4 && n.All(char.IsDigit)))
      {
         try
         {
            using var adapter = cls.OpenSubKey(name);
            if (adapter?.GetValue("DriverDesc") is string desc && !gpus.Contains(desc))
               gpus.Add(desc);
         }
         catch (System.Security.SecurityException)
         {
            // Some subkeys are protected
         }
      }
      return gpus;
   }

   /// <summary>DLSS needs an NVIDIA RTX GPU (20 series or newer).</summary>
   public static string? GetRtxGpu() =>
      GetGpus().FirstOrDefault(g => g.Contains("NVIDIA", StringComparison.OrdinalIgnoreCase) && g.Contains("RTX", StringComparison.OrdinalIgnoreCase));

   public static string? GetFileVersion(string path)
   {
      if (!File.Exists(path))
         return null;
      var info = FileVersionInfo.GetVersionInfo(path);
      return $"{info.FileMajorPart}.{info.FileMinorPart}.{info.FileBuildPart}.{info.FilePrivatePart}";
   }
}
