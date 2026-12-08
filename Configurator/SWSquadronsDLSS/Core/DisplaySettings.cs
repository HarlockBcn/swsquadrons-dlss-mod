using System.Globalization;
using System.IO;

namespace SWSquadronsDLSS.Core;

public enum WindowMode
{
   Fullscreen,  // GstRender.FullscreenEnabled 1, FullscreenMode 0 (exclusive: switches the monitor to the chosen mode)
   Borderless,  // GstRender.FullscreenEnabled 0, FullscreenMode 2 (window covering the monitor at its desktop resolution)
   KeepGame,    // any other combination the game wrote (e.g. a window): left untouched
}

/// <summary>
/// The game's display settings (monitor, window mode, fullscreen resolution and refresh rate), stored in the game profile
/// and repeated in BootOptions, next to it. The fullscreen mode must exist on the chosen monitor: an exclusive fullscreen
/// mode the monitor doesn't have (e.g. one taken from another monitor) keeps the game from starting.
/// </summary>
public sealed class DisplaySettings
{
   public const string KeyScreen = "GstRender.FullscreenScreen";
   public const string KeyFullscreenEnabled = "GstRender.FullscreenEnabled";
   public const string KeyFullscreenMode = "GstRender.FullscreenMode";
   public const string KeyWidth = "GstRender.ResolutionWidth";
   public const string KeyHeight = "GstRender.ResolutionHeight";
   public const string KeyRefreshRate = "GstRender.FullscreenRefreshRate";

   public static string BootOptionsPath => Path.Combine(Path.GetDirectoryName(GameProfile.DefaultPath)!, "BootOptions");

   public int Screen { get; set; }
   public WindowMode Mode { get; set; } = WindowMode.Borderless;
   public int Width { get; set; }
   public int Height { get; set; }
   public double RefreshRate { get; set; }

   private static int Int(GameProfile p, string key, int fallback) =>
      int.TryParse(p.Get(key), NumberStyles.Integer, CultureInfo.InvariantCulture, out var v) ? v : fallback;

   public static DisplaySettings Load(GameProfile profile)
   {
      int enabled = Int(profile, KeyFullscreenEnabled, 0), mode = Int(profile, KeyFullscreenMode, 2);
      return new DisplaySettings
      {
         Screen = Int(profile, KeyScreen, 0),
         Mode = enabled == 1 && mode == 0 ? WindowMode.Fullscreen : enabled == 0 && mode == 2 ? WindowMode.Borderless : WindowMode.KeepGame,
         Width = Int(profile, KeyWidth, 0),
         Height = Int(profile, KeyHeight, 0),
         RefreshRate = profile.GetFloat(KeyRefreshRate) ?? 0,
      };
   }

   /// <summary>The resolution the game shows on the monitor: the fullscreen mode, otherwise the monitor's desktop size.</summary>
   public (int Width, int Height) OutputSize(DisplayMonitor? monitor) =>
      Mode == WindowMode.Fullscreen || monitor == null ? (Width, Height) : (monitor.DesktopWidth, monitor.DesktopHeight);

   /// <summary>Whether the saved fullscreen mode exists on the saved monitor (only matters in fullscreen).</summary>
   public bool IsValidOn(IReadOnlyList<DisplayMonitor> monitors) =>
      Mode != WindowMode.Fullscreen || (Screen >= 0 && Screen < monitors.Count && monitors[Screen].Find(Width, Height, RefreshRate) != null);

   /// <summary>
   /// Writes the monitor, the window mode and the resolution to the profile and to BootOptions (only the keys BootOptions
   /// already has). Borderless writes the monitor's desktop mode as the resolution, so that switching to fullscreen in the
   /// game starts from a mode the monitor has.
   /// </summary>
   public void Apply(GameProfile profile, DisplayMonitor monitor, DisplayMode mode)
   {
      var values = new List<(string Key, string Value)> { (KeyScreen, monitor.Index.ToString(CultureInfo.InvariantCulture)) };
      if (Mode != WindowMode.KeepGame)
      {
         values.Add((KeyFullscreenEnabled, Mode == WindowMode.Fullscreen ? "1" : "0"));
         values.Add((KeyFullscreenMode, Mode == WindowMode.Fullscreen ? "0" : "2"));
      }
      values.Add((KeyWidth, mode.Width.ToString(CultureInfo.InvariantCulture)));
      values.Add((KeyHeight, mode.Height.ToString(CultureInfo.InvariantCulture)));
      values.Add((KeyRefreshRate, mode.ProfileRefreshRate));

      foreach (var (key, value) in values)
         profile.Set(key, value);
      profile.Save();

      if (GameProfile.TryLoad(BootOptionsPath) is { } boot)
      {
         foreach (var (key, value) in values.Where(v => boot.Has(v.Key)))
            boot.Set(key, value);
         boot.Save();
      }
      Screen = monitor.Index;
      Width = mode.Width;
      Height = mode.Height;
      RefreshRate = mode.RefreshRate;
   }
}
