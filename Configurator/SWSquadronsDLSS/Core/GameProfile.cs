using System.Globalization;
using System.IO;
using System.Text;

namespace SWSquadronsDLSS.Core;

/// <summary>
/// The game's settings profile (Documents\STAR WARS Squadrons\settings\ProfileOptions_profile): "Key Value" lines, ANSI encoded.
/// Edited byte-preserving through Latin-1 (every byte maps to one char and back), so accented device names survive.
/// Only edit it while the game is closed: the game rewrites it on exit.
/// </summary>
public sealed class GameProfile
{
   private static readonly Encoding Latin1 = Encoding.Latin1;
   private readonly List<string> _lines;
   private readonly string _newline;
   public string Path { get; }

   public static string DefaultPath => System.IO.Path.Combine(
      Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), "STAR WARS Squadrons", "settings", "ProfileOptions_profile");

   private GameProfile(string path, List<string> lines, string newline)
   {
      Path = path;
      _lines = lines;
      _newline = newline;
   }

   public static GameProfile? TryLoad(string? path = null)
   {
      path ??= DefaultPath;
      if (!File.Exists(path))
         return null;
      var text = Latin1.GetString(File.ReadAllBytes(path));
      var newline = text.Contains("\r\n") ? "\r\n" : "\n";
      var lines = text.Split(newline).ToList();
      return new GameProfile(path, lines, newline);
   }

   public string? Get(string key)
   {
      foreach (var line in _lines)
      {
         if (line.StartsWith(key + " ", StringComparison.Ordinal))
            return line[(key.Length + 1)..];
      }
      return null;
   }

   public float? GetFloat(string key) =>
      float.TryParse(Get(key), NumberStyles.Float, CultureInfo.InvariantCulture, out var v) ? v : null;

   public void Set(string key, string value)
   {
      for (int i = 0; i < _lines.Count; i++)
      {
         if (_lines[i].StartsWith(key + " ", StringComparison.Ordinal))
         {
            _lines[i] = $"{key} {value}";
            return;
         }
      }
      // Keep the trailing empty element (final newline) last
      int insert = (_lines.Count > 0 && _lines[^1].Length == 0) ? _lines.Count - 1 : _lines.Count;
      _lines.Insert(insert, $"{key} {value}");
   }

   public bool Has(string key) => Get(key) != null;

   public void SetFloat(string key, float value) => Set(key, value.ToString("0.000000", CultureInfo.InvariantCulture));

   /// <summary>Writes the profile, keeping a one-time backup of the original next to it.</summary>
   public void Save()
   {
      var backup = Path + ".swsdlss.bak";
      if (!File.Exists(backup))
         File.Copy(Path, backup);
      File.WriteAllBytes(Path, Latin1.GetBytes(string.Join(_newline, _lines)));
   }
}
