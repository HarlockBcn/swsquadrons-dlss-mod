using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Reflection;
using System.Security.Cryptography;
using System.Text.Json;

namespace SWSquadronsDLSS.Core;

public sealed record ReleaseInfo(Version Version, string Tag, string Notes, string ZipUrl, string? Sha256Url, string ZipName);

/// <summary>
/// Checks GitHub Releases for a newer version and installs it: the release zip (configurator + ModFiles) is downloaded,
/// verified against its .sha256, extracted over the app folder (the running exe is renamed to .old first), and the app is
/// restarted. No token and no user data is sent.
/// </summary>
public static class Updater
{
   public const string Owner = "HarlockBcn";
   public const string Repository = "swsquadrons-dlss-mod";
   public static string ApiUrl => $"https://api.github.com/repos/{Owner}/{Repository}/releases/latest";
   public static string ReleasesPage => $"https://github.com/{Owner}/{Repository}/releases";

   private static readonly HttpClient Http = CreateClient();

   private static HttpClient CreateClient()
   {
      var client = new HttpClient { Timeout = TimeSpan.FromSeconds(30) };
      // GitHub requires a User-Agent: a generic product name, nothing about the user
      client.DefaultRequestHeaders.UserAgent.Add(new ProductInfoHeaderValue("SWSquadronsDLSS", CurrentVersion.ToString(3)));
      client.DefaultRequestHeaders.Accept.Add(new MediaTypeWithQualityHeaderValue("application/vnd.github+json"));
      return client;
   }

   public static Version CurrentVersion
   {
      get
      {
         var info = Assembly.GetExecutingAssembly().GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion;
         return ParseVersion(info) ?? new Version(0, 0, 0);
      }
   }

   /// <summary>"v1.2.3", "1.2.3-test" -> 1.2.3 (pre-release suffixes are ignored for the comparison).</summary>
   public static Version? ParseVersion(string? text)
   {
      if (string.IsNullOrWhiteSpace(text))
         return null;
      var core = text.Trim().TrimStart('v', 'V');
      int cut = core.IndexOfAny(new[] { '-', '+' });
      if (cut >= 0)
         core = core[..cut];
      return Version.TryParse(core, out var v) ? new Version(v.Major, v.Minor, Math.Max(v.Build, 0)) : null;
   }

   /// <summary>The latest release if it is newer than this app, otherwise null.</summary>
   public static async Task<ReleaseInfo?> CheckAsync(CancellationToken cancellation = default)
   {
      using var response = await Http.GetAsync(ApiUrl, cancellation);
      if (response.StatusCode == System.Net.HttpStatusCode.NotFound)
         return null; // no release published yet
      response.EnsureSuccessStatusCode();
      using var doc = JsonDocument.Parse(await response.Content.ReadAsStringAsync(cancellation));
      return ParseRelease(doc.RootElement, CurrentVersion);
   }

   /// <summary>Parses a GitHub "release" JSON object; null if it isn't newer than <paramref name="current"/> or has no zip.</summary>
   public static ReleaseInfo? ParseRelease(JsonElement root, Version current)
   {
      var tag = root.GetProperty("tag_name").GetString() ?? "";
      var version = ParseVersion(tag);
      if (version == null || version <= current)
         return null;
      string? zipUrl = null, zipName = null, shaUrl = null;
      foreach (var asset in root.GetProperty("assets").EnumerateArray())
      {
         var name = asset.GetProperty("name").GetString() ?? "";
         var url = asset.GetProperty("browser_download_url").GetString() ?? "";
         if (name.EndsWith(".zip", StringComparison.OrdinalIgnoreCase) && name.StartsWith("StarWarsSquadronsDLSSMod", StringComparison.OrdinalIgnoreCase))
         {
            zipUrl = url;
            zipName = name;
         }
      }
      if (zipUrl == null || zipName == null)
         return null;
      foreach (var asset in root.GetProperty("assets").EnumerateArray())
      {
         if (string.Equals(asset.GetProperty("name").GetString(), zipName + ".sha256", StringComparison.OrdinalIgnoreCase))
            shaUrl = asset.GetProperty("browser_download_url").GetString();
      }
      var notes = root.TryGetProperty("body", out var body) ? body.GetString() ?? "" : "";
      return new ReleaseInfo(version, tag, notes, zipUrl, shaUrl, zipName);
   }

   public static string ComputeSha256(string path)
   {
      using var stream = File.OpenRead(path);
      return Convert.ToHexString(SHA256.HashData(stream)).ToLowerInvariant();
   }

   /// <summary>"&lt;hash&gt;  file.zip" or just "&lt;hash&gt;".</summary>
   public static string? ParseSha256File(string content)
   {
      var token = content.Trim().Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries).FirstOrDefault();
      return token != null && token.Length == 64 && token.All(Uri.IsHexDigit) ? token.ToLowerInvariant() : null;
   }

   /// <summary>Downloads and verifies the release zip. Returns the local zip path.</summary>
   public static async Task<string> DownloadAsync(ReleaseInfo release, IProgress<double>? progress, CancellationToken cancellation = default)
   {
      if (release.Sha256Url == null)
         throw new InvalidOperationException("The release has no .sha256 checksum: refusing to install it.");
      var folder = Path.Combine(Path.GetTempPath(), "SWSquadronsDLSS_Update");
      Directory.CreateDirectory(folder);
      var zipPath = Path.Combine(folder, release.ZipName);

      using (var response = await Http.GetAsync(release.ZipUrl, HttpCompletionOption.ResponseHeadersRead, cancellation))
      {
         response.EnsureSuccessStatusCode();
         var total = response.Content.Headers.ContentLength ?? -1;
         await using var input = await response.Content.ReadAsStreamAsync(cancellation);
         await using var output = File.Create(zipPath);
         var buffer = new byte[81920];
         long read = 0;
         int n;
         while ((n = await input.ReadAsync(buffer, cancellation)) > 0)
         {
            await output.WriteAsync(buffer.AsMemory(0, n), cancellation);
            read += n;
            if (total > 0)
               progress?.Report((double)read / total);
         }
      }

      var expected = ParseSha256File(await Http.GetStringAsync(release.Sha256Url, cancellation));
      var actual = ComputeSha256(zipPath);
      if (expected == null || !string.Equals(expected, actual, StringComparison.OrdinalIgnoreCase))
      {
         File.Delete(zipPath);
         throw new InvalidOperationException("The downloaded file doesn't match its checksum: the update was cancelled.");
      }
      return zipPath;
   }

   /// <summary>
   /// Extracts the verified zip over the app folder. The running exe is renamed to "*.old" (deleted at the next start) so
   /// it can be replaced. Returns the path of the new exe.
   /// </summary>
   public static string ApplyUpdate(string zipPath)
   {
      var appFolder = AppContext.BaseDirectory;
      var exePath = Environment.ProcessPath ?? Path.Combine(appFolder, "SWSquadronsDLSS.exe");
      var oldExe = exePath + ".old";
      if (File.Exists(oldExe))
         File.Delete(oldExe);

      using var archive = ZipFile.OpenRead(zipPath);
      // The zip may contain a top folder: strip it when every entry shares it
      var names = archive.Entries.Where(e => !string.IsNullOrEmpty(e.Name)).Select(e => e.FullName).ToList();
      var first = names.FirstOrDefault()?.Split('/')[0];
      bool commonRoot = first != null && names.All(n => n.StartsWith(first + "/", StringComparison.Ordinal));
      bool renamed = false;
      foreach (var entry in archive.Entries)
      {
         if (string.IsNullOrEmpty(entry.Name))
            continue;
         var relative = commonRoot ? entry.FullName[(first!.Length + 1)..] : entry.FullName;
         var target = Path.GetFullPath(Path.Combine(appFolder, relative));
         if (!target.StartsWith(Path.GetFullPath(appFolder), StringComparison.OrdinalIgnoreCase))
            continue; // no path traversal
         if (string.Equals(target, exePath, StringComparison.OrdinalIgnoreCase) && !renamed)
         {
            File.Move(exePath, oldExe);
            renamed = true;
         }
         Directory.CreateDirectory(Path.GetDirectoryName(target)!);
         entry.ExtractToFile(target, true);
      }
      return exePath;
   }

   public static void CleanupOldExe()
   {
      try
      {
         var exe = Environment.ProcessPath;
         if (exe != null && File.Exists(exe + ".old"))
            File.Delete(exe + ".old");
      }
      catch (Exception e) when (e is IOException or UnauthorizedAccessException)
      {
      }
   }

   public static void Restart(string exePath, string? arguments = null)
   {
      Process.Start(new ProcessStartInfo(exePath) { UseShellExecute = true, Arguments = arguments ?? "" });
   }
}
