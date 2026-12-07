using System.IO;
using System.Text;

namespace SWSquadronsDLSS.Core;

/// <summary>
/// Minimal line-preserving INI editor for ReShade.ini: only the keys that are set change, every other line (comments,
/// other sections, ordering) is kept as is.
/// </summary>
public sealed class IniFile
{
   private readonly List<string> _lines;
   public string Path { get; }

   private IniFile(string path, List<string> lines)
   {
      Path = path;
      _lines = lines;
   }

   public static IniFile Load(string path)
   {
      var lines = File.Exists(path) ? File.ReadAllLines(path, Encoding.UTF8).ToList() : new List<string>();
      return new IniFile(path, lines);
   }

   public void Save()
   {
      Directory.CreateDirectory(System.IO.Path.GetDirectoryName(Path)!);
      // ReShade writes UTF-8 without BOM
      File.WriteAllLines(Path, _lines, new UTF8Encoding(false));
   }

   private static bool IsSection(string line, out string name)
   {
      var t = line.Trim();
      if (t.StartsWith('[') && t.EndsWith(']'))
      {
         name = t[1..^1].Trim();
         return true;
      }
      name = string.Empty;
      return false;
   }

   private (int sectionStart, int sectionEnd) FindSection(string section)
   {
      for (int i = 0; i < _lines.Count; i++)
      {
         if (IsSection(_lines[i], out var name) && string.Equals(name, section, StringComparison.OrdinalIgnoreCase))
         {
            int end = i + 1;
            while (end < _lines.Count && !IsSection(_lines[end], out _))
               end++;
            return (i, end);
         }
      }
      return (-1, -1);
   }

   public string? Get(string section, string key)
   {
      var (start, end) = FindSection(section);
      if (start < 0)
         return null;
      for (int i = start + 1; i < end; i++)
      {
         var line = _lines[i];
         int eq = line.IndexOf('=');
         if (eq <= 0)
            continue;
         if (string.Equals(line[..eq].Trim(), key, StringComparison.OrdinalIgnoreCase))
            return line[(eq + 1)..].Trim();
      }
      return null;
   }

   public void Set(string section, string key, string value)
   {
      var (start, end) = FindSection(section);
      if (start < 0)
      {
         if (_lines.Count > 0 && _lines[^1].Trim().Length > 0)
            _lines.Add(string.Empty);
         _lines.Add($"[{section}]");
         _lines.Add($"{key}={value}");
         return;
      }
      for (int i = start + 1; i < end; i++)
      {
         var line = _lines[i];
         int eq = line.IndexOf('=');
         if (eq > 0 && string.Equals(line[..eq].Trim(), key, StringComparison.OrdinalIgnoreCase))
         {
            _lines[i] = $"{key}={value}";
            return;
         }
      }
      // Insert after the section's last non-empty line
      int insert = end;
      while (insert > start + 1 && _lines[insert - 1].Trim().Length == 0)
         insert--;
      _lines.Insert(insert, $"{key}={value}");
   }
}
