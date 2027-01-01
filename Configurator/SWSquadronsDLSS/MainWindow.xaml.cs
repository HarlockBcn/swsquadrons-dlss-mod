using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;
using System.Windows.Threading;
using Microsoft.Win32;
using SWSquadronsDLSS.Core;

namespace SWSquadronsDLSS;

public partial class MainWindow : Window
{
   public const string ReinstallArgument = "--reinstall";
   private const string ReShadeIniName = "ReShade.ini";

   private readonly AppConfig _config = AppConfig.Load();
   private ModSettings _settings = new();
   private List<DisplayMonitor> _monitors = new();
   private DisplaySettings? _display;
   private ReleaseInfo? _release;
   private bool _loading;
   private bool _busy;
   private readonly DispatcherTimer _gameWatch = new() { Interval = TimeSpan.FromSeconds(2) };

   private static readonly (string Name, string Hint)[] Modes =
   {
      ("DLAA — 100% render scale", "Native resolution with DLSS anti-aliasing: the best image quality."),
      ("Quality — 66.7%", "Renders at 2/3 of the resolution: a large performance gain with little quality loss."),
      ("Balanced — 58%", "A balance between image quality and performance."),
      ("Performance — 50%", "Renders at half the resolution per axis. Recommended for 4K."),
      ("Ultra Performance — 33%", "Renders at 1/3 of the resolution per axis. For 8K or very weak GPUs."),
      ("Custom", "Choose the DLSS render scale yourself (33–100% of the DLSS output)."),
      ("Off — game's own TAA", "DLSS is disabled here: the game uses its own anti-aliasing."),
   };

   public MainWindow()
   {
      InitializeComponent();
      foreach (var mode in Modes)
         ModeCombo.Items.Add(mode.Name);
      // VR: the same modes as flat screen
      foreach (var mode in Modes)
         VrModeCombo.Items.Add(mode.Name);
      foreach (var preset in ModSettings.Presets)
         PresetCombo.Items.Add(preset.Name);
      _gameWatch.Tick += (_, _) => UpdateGameRunning();
   }

   private string Version => Updater.CurrentVersion.ToString(3);
   private string GameFolder => GameFolderBox.Text.Trim();
   private bool HasGame => GameLocator.IsGameFolder(GameFolder);
   private string ReShadeIniPath => System.IO.Path.Combine(GameFolder, ReShadeIniName);
   private Installer CreateInstaller() => new(Installer.DefaultModFilesFolder, GameFolder);

   // ------------------------------------------------------------------ startup

   private async void Window_Loaded(object sender, RoutedEventArgs e)
   {
      LoadBanner();
      DrawStars();
      StarField.SizeChanged += (_, _) => DrawStars();
      HeaderSubtitle.Text = BannerImage.Visibility == Visibility.Visible
         ? $"DLSS MOD  ·  Created by Harlock  ·  v{Version}"
         : $"Created by Harlock  ·  v{Version}";
      CurrentVersionText.Text = $"Installed configurator: v{Version}";
      AboutVersion.Text = $"Version {Version}  ·  Created by Harlock";
      CheckOnStartupCheck.IsChecked = _config.CheckUpdatesOnStartup;

      var folder = GameLocator.IsGameFolder(_config.GameFolder) ? _config.GameFolder : GameLocator.Find();
      SetGameFolder(folder ?? "", save: folder != null && folder != _config.GameFolder);
      _gameWatch.Start();

      if (Environment.GetCommandLineArgs().Contains(ReinstallArgument, StringComparer.OrdinalIgnoreCase))
         ReinstallAfterUpdate();

      if (_config.CheckUpdatesOnStartup)
         await CheckForUpdatesAsync(silent: true);
   }

   private void LoadBanner()
   {
      try
      {
         var image = new BitmapImage(new Uri("pack://application:,,,/Assets/banner.png", UriKind.Absolute));
         BannerImage.Source = TrimWhiteMargins(image);
         BannerImage.Visibility = Visibility.Visible;
         // The banner (white background, like the header) is shown whole and centred; it carries the game logo,
         // so there is no sky, scrim or text title, only a subtitle line under it
         BannerImage.Stretch = Stretch.Uniform;
         BannerImage.Margin = new Thickness(0, 8, 0, 26);
         Header.Height = 118;
         HeaderSky.Visibility = HeaderScrim.Visibility = HeaderTitle.Visibility = Visibility.Collapsed;
         HeaderText.Margin = new Thickness(0, 0, 0, 4);
         HeaderText.HorizontalAlignment = HorizontalAlignment.Center;
         HeaderSubtitle.FontSize = 13;
         HeaderSubtitle.FontWeight = FontWeights.SemiBold;
         HeaderSubtitle.Foreground = (Brush)FindResource("Accent");
      }
      catch (IOException)
      {
         // No banner embedded: the drawn placeholder stays
      }
   }

   /// <summary>Crops the white/transparent border around the banner's artwork so it can be shown at a small height.</summary>
   private static BitmapSource TrimWhiteMargins(BitmapSource source)
   {
      var bgra = new FormatConvertedBitmap(source, PixelFormats.Bgra32, null, 0);
      int w = bgra.PixelWidth, h = bgra.PixelHeight, stride = w * 4;
      var pixels = new byte[stride * h];
      bgra.CopyPixels(pixels, stride, 0);
      int minX = w, minY = h, maxX = -1, maxY = -1;
      for (int y = 0; y < h; y++)
      {
         for (int x = 0; x < w; x++)
         {
            int i = y * stride + x * 4;
            bool content = pixels[i + 3] > 16 && (pixels[i] < 235 || pixels[i + 1] < 235 || pixels[i + 2] < 235);
            if (!content)
               continue;
            minX = Math.Min(minX, x); maxX = Math.Max(maxX, x);
            minY = Math.Min(minY, y); maxY = Math.Max(maxY, y);
         }
      }
      if (maxX < 0)
         return source;
      int pad = Math.Max(2, (maxY - minY) / 20);
      minX = Math.Max(0, minX - pad); minY = Math.Max(0, minY - pad);
      maxX = Math.Min(w - 1, maxX + pad); maxY = Math.Min(h - 1, maxY + pad);
      var cropped = new CroppedBitmap(bgra, new Int32Rect(minX, minY, maxX - minX + 1, maxY - minY + 1));
      cropped.Freeze();
      return cropped;
   }

   private void DrawStars()
   {
      StarField.Children.Clear();
      if (BannerImage.Visibility == Visibility.Visible || StarField.ActualWidth <= 0)
         return;
      var random = new Random(1977);
      for (int i = 0; i < 160; i++)
      {
         double size = random.NextDouble() < 0.9 ? 1.0 + random.NextDouble() : 2.0 + random.NextDouble();
         var star = new Ellipse
         {
            Width = size,
            Height = size,
            Fill = new SolidColorBrush(Color.FromArgb((byte)random.Next(90, 255), 220, 235, 255)),
         };
         Canvas.SetLeft(star, random.NextDouble() * StarField.ActualWidth);
         Canvas.SetTop(star, random.NextDouble() * StarField.ActualHeight);
         StarField.Children.Add(star);
      }
   }

   private void SetStatus(string text) => StatusBar.Text = text;

   private static void ShowError(string message) => MessageBox.Show(message, "Star Wars Squadrons DLSS Mod", MessageBoxButton.OK, MessageBoxImage.Warning);

   // ------------------------------------------------------------------ game folder & status

   private void SetGameFolder(string folder, bool save)
   {
      GameFolderBox.Text = folder;
      if (save && GameLocator.IsGameFolder(folder))
      {
         _config.GameFolder = folder;
         _config.Save();
      }
      RefreshStatus();
      LoadSettings();
   }

   private void Detect_Click(object sender, RoutedEventArgs e)
   {
      var folder = GameLocator.Find();
      if (folder == null)
      {
         ShowError("The game was not found automatically. Use Browse… to select the folder that contains starwarssquadrons.exe.");
         return;
      }
      SetGameFolder(folder, save: true);
   }

   private void Browse_Click(object sender, RoutedEventArgs e)
   {
      var dialog = new OpenFolderDialog { Title = "Select the STAR WARS Squadrons folder (with starwarssquadrons.exe)" };
      if (HasGame)
         dialog.InitialDirectory = GameFolder;
      if (dialog.ShowDialog(this) == true)
      {
         if (!GameLocator.IsGameFolder(dialog.FolderName))
         {
            ShowError("starwarssquadrons.exe was not found in that folder.");
            return;
         }
         SetGameFolder(dialog.FolderName, save: true);
      }
   }

   private void GameFolderBox_LostFocus(object sender, RoutedEventArgs e)
   {
      if (GameFolder != (_config.GameFolder ?? ""))
         SetGameFolder(GameFolder, save: true);
   }

   private void Refresh_Click(object sender, RoutedEventArgs e) => RefreshStatus();

   private static void SetLine(TextBlock block, string text, string brush)
   {
      block.Text = text;
      block.Foreground = (Brush)Application.Current.FindResource(brush);
   }

   private void RefreshStatus()
   {
      bool hasGame = HasGame;
      GameFolderHint.Text = hasGame ? "Game found." : string.IsNullOrEmpty(GameFolder)
         ? "The game was not found. Use Detect or Browse… to select the folder that contains starwarssquadrons.exe."
         : "starwarssquadrons.exe is not in this folder.";
      GameFolderHint.Foreground = (Brush)FindResource(hasGame ? "Good" : "Warn");

      var installer = CreateInstaller();
      if (!hasGame)
         SetLine(StatusMod, "—", "Muted");
      else if (installer.IsInstalled)
      {
         var installed = installer.InstalledVersion;
         bool outdated = installed != null && Updater.ParseVersion(installed) is { } v && v < Updater.CurrentVersion;
         // "Update / Repair" installs the mod files shipped next to this exe (the release zip's ModFiles folder)
         string action = installer.HasModFiles ? "press Update / Repair" : "the ModFiles folder isn't next to the configurator (extract the whole release zip)";
         SetLine(StatusMod, installed == null ? "Installed" : outdated ? $"Installed v{installed} — v{Version} available, {action}" : $"Installed v{installed}",
            outdated ? "Warn" : "Good");
      }
      else if (installer.HasLeftovers)
         SetLine(StatusMod, "Not installed, but files of an earlier install are still in the game folder — press Uninstall to remove them", "Warn");
      else
         SetLine(StatusMod, installer.HasModFiles ? "Not installed" : "Not installed — the ModFiles folder isn't next to the configurator (extract the whole release zip)", "Warn");

      var dlss = hasGame ? SystemInfo.GetFileVersion(System.IO.Path.Combine(GameFolder, "nvngx_dlss.dll")) : null;
      SetLine(StatusDlss, dlss != null ? $"nvngx_dlss.dll {dlss}" : "Not installed", dlss != null ? "Good" : "Muted");

      var rtx = SystemInfo.GetRtxGpu();
      SetLine(StatusGpu, rtx ?? $"No NVIDIA RTX GPU found ({string.Join(", ", SystemInfo.GetGpus())}): DLSS needs an RTX 20 series or newer.",
         rtx != null ? "Good" : "Bad");

      if (hasGame)
      {
         bool eac = GameLocator.IsEacActive(GameFolder);
         SetLine(StatusEac, eac ? "Active — the mod won't work, and using it with Easy Anti-Cheat enabled risks an online ban" : "Disabled", eac ? "Bad" : "Good");
      }
      else
         SetLine(StatusEac, "—", "Muted");

      var profile = GameProfile.TryLoad();
      if (profile == null)
         SetLine(StatusRenderer, "Game settings not found (start the game once)", "Warn");
      else
      {
         bool dx12 = profile.Get(ModSettings.ProfileDx12) == "1";
         bool dynamic = profile.Get(ModSettings.ProfileDynamicResolution) == "1";
         var scale = profile.GetFloat(ModSettings.ProfileResolutionScale) ?? 1f;
         var vrScale = profile.GetFloat(ModSettings.ProfileResolutionScaleVR) ?? 1f;
         var text = $"{(dx12 ? "DirectX 12" : "DirectX 11")}, resolution scale {scale * 100:0}% (VR {vrScale * 100:0}%){(dynamic ? ", dynamic resolution ON" : "")}";
         if (dx12 || dynamic)
            text += " — saving the settings fixes this";
         SetLine(StatusRenderer, text, dx12 || dynamic ? "Warn" : "Good");
      }

      UpdateGameRunning();
   }

   private void UpdateGameRunning()
   {
      bool running = GameLocator.IsGameRunning();
      SetLine(StatusRunning, running ? "Running — close it to install, uninstall or change the quality mode" : "Not running", running ? "Warn" : "Muted");
      var installer = CreateInstaller();
      bool hasGame = HasGame;
      bool installed = hasGame && installer.IsInstalled;
      InstallButton.IsEnabled = !_busy && hasGame && !running && installer.HasModFiles;
      InstallButton.Content = installed ? "Update / Repair" : "Install";
      UninstallButton.IsEnabled = !_busy && !running && (installed || (hasGame && installer.HasLeftovers));
      LaunchButton.IsEnabled = !_busy && hasGame && !running;
      SaveButton.IsEnabled = !_busy && hasGame;
   }

   // ------------------------------------------------------------------ install

   /// <summary>
   /// With Easy Anti-Cheat enabled the mod can't work, and modified files in the game with EAC running may get the account
   /// banned: the user has to confirm explicitly (default answer: No).
   /// </summary>
   private bool ConfirmEacRisk(string action)
   {
      if (!HasGame || !GameLocator.IsEacActive(GameFolder))
         return true;
      return MessageBox.Show(
         "Easy Anti-Cheat is enabled for this game.\n\n" +
         "The mod can't work with it, and using modified game files while Easy Anti-Cheat is running may get your EA account banned from online play.\n\n" +
         "The mod is meant for single player with Easy Anti-Cheat disabled. Never use it online.\n\n" +
         $"{action} anyway?",
         "Easy Anti-Cheat is enabled", MessageBoxButton.YesNo, MessageBoxImage.Warning, MessageBoxResult.No) == MessageBoxResult.Yes;
   }

   private void Install_Click(object sender, RoutedEventArgs e)
   {
      if (!ConfirmEacRisk("Install the mod"))
         return;
      try
      {
         int copied = CreateInstaller().Install(Version);
         // A fresh install also writes the settings (ReShade.ini keys + the game profile values the mod needs)
         SaveSettings(showMessage: false);
         SetStatus($"Installed v{Version} ({copied} files).");
         MessageBox.Show($"The mod was installed ({copied} files).\n\nStart the game and press Home to open the mod panel.", "Installed",
            MessageBoxButton.OK, MessageBoxImage.Information);
      }
      catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidOperationException)
      {
         ShowError($"Install failed: {ex.Message}");
      }
      RefreshStatus();
   }

   private void Uninstall_Click(object sender, RoutedEventArgs e)
   {
      try
      {
         var installer = CreateInstaller();
         var plan = installer.PlanUninstall();
         var text = "Remove the mod from the game folder?\n\nThese will be deleted:\n" +
            string.Join("\n", plan.Files.Concat(plan.Folders.Select(f => f + "\\ (folder)")).Select(f => "  • " + f));
         if (plan.SetAside.Count + plan.KeepBackup.Count > 0)
            text += $"\n\nNot from this mod, moved out of the game's way to {Installer.BackupFolderName}:\n" +
               string.Join("\n", plan.SetAside.Concat(plan.KeepBackup).Distinct().Select(f => "  • " + f));
         text += "\n\nThe game's video settings are kept.";
         if (MessageBox.Show(text, "Uninstall", MessageBoxButton.YesNo, MessageBoxImage.Question) != MessageBoxResult.Yes)
            return;

         var result = installer.Uninstall();
         SetStatus($"Uninstalled ({result.Removed} files removed).");
         text = "The mod was uninstalled: none of its DLLs, add-ons or shaders are left in the game folder.\n\n" +
            "The game's Resolution Scale is unchanged: set it back to 100% in the game's video options if you lowered it.\n\n" +
            "If you disabled Easy Anti-Cheat yourself, undo that (or repair the game in the EA app / Steam) before playing online.";
         if (result.SetAside.Count > 0)
            text += "\n\nKept, in case you need them (anti-cheat may object to them if you put them back):\n" + string.Join("\n", result.SetAside.Select(f => "  • " + f));
         MessageBox.Show(text, "Uninstalled", MessageBoxButton.OK, MessageBoxImage.Information);
      }
      catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidOperationException)
      {
         ShowError($"Uninstall failed: {ex.Message}");
      }
      RefreshStatus();
   }

   private void Launch_Click(object sender, RoutedEventArgs e)
   {
      // Only when the mod is in the game folder: launching the vanilla game with EAC is fine
      if (CreateInstaller().IsInstalled && !ConfirmEacRisk("Launch the game with the mod"))
         return;
      try
      {
         var target = GameLocator.LaunchTarget(GameFolder);
         Process.Start(new ProcessStartInfo(target) { WorkingDirectory = GameFolder, UseShellExecute = true });
         SetStatus("Game launched.");
      }
      catch (Exception ex) when (ex is System.ComponentModel.Win32Exception or IOException)
      {
         ShowError($"The game could not be started: {ex.Message}");
      }
   }

   /// <summary>After a self-update the new configurator copies its new mod files into the game.</summary>
   private void ReinstallAfterUpdate()
   {
      var installer = CreateInstaller();
      if (!HasGame || !installer.IsInstalled)
         return;
      try
      {
         installer.Install(Version);
         SetStatus($"Updated to v{Version}: the mod files in the game were updated too.");
      }
      catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidOperationException)
      {
         ShowError($"The configurator was updated to v{Version}, but the mod files in the game could not be updated: {ex.Message}\n\nPress \"Update / Repair\" once the game is closed.");
      }
      RefreshStatus();
   }

   // ------------------------------------------------------------------ settings

   private void LoadSettings()
   {
      _settings = HasGame ? ModSettings.Load(IniFile.Load(ReShadeIniPath)) : new ModSettings();
      LoadDisplay();
      ShowSettings();
   }

   // ------------------------------------------------------------------ display

   private DisplayMonitor? SelectedMonitor => MonitorCombo.SelectedIndex >= 0 && MonitorCombo.SelectedIndex < _monitors.Count ? _monitors[MonitorCombo.SelectedIndex] : null;

   private WindowMode SelectedWindowMode => WindowModeCombo.SelectedIndex switch
   {
      0 => WindowMode.Fullscreen,
      1 => WindowMode.Borderless,
      _ => WindowMode.KeepGame,
   };

   /// <summary>The mode written to the profile: the chosen fullscreen mode, otherwise the monitor's desktop mode.</summary>
   private DisplayMode? SelectedDisplayMode
   {
      get
      {
         var monitor = SelectedMonitor;
         if (monitor == null)
            return null;
         if (SelectedWindowMode == WindowMode.Fullscreen)
            return FullscreenModeCombo.SelectedIndex >= 0 && FullscreenModeCombo.SelectedIndex < monitor.Modes.Count ? monitor.Modes[FullscreenModeCombo.SelectedIndex] : null;
         return monitor.DesktopMode ?? monitor.Modes.FirstOrDefault();
      }
   }

   /// <summary>Reads the monitors and the game's display settings (profile) into the Display card.</summary>
   private void LoadDisplay()
   {
      _monitors = DisplayInfo.GetMonitors();
      var profile = GameProfile.TryLoad();
      _display = profile != null ? DisplaySettings.Load(profile) : null;

      _loading = true;
      MonitorCombo.Items.Clear();
      foreach (var m in _monitors)
         MonitorCombo.Items.Add(m.ToString());
      WindowModeCombo.Items.Clear();
      WindowModeCombo.Items.Add("Fullscreen");
      WindowModeCombo.Items.Add("Borderless window");
      if (_display?.Mode == WindowMode.KeepGame)
         WindowModeCombo.Items.Add("Keep the game's setting (window)");

      bool usable = _display != null && _monitors.Count > 0;
      MonitorCombo.IsEnabled = WindowModeCombo.IsEnabled = FullscreenModeCombo.IsEnabled = usable;
      // The monitor choice only matters with more than one
      MonitorLabel.Visibility = MonitorCombo.Visibility = _monitors.Count > 1 ? Visibility.Visible : Visibility.Collapsed;
      DisplayWarning.Visibility = Visibility.Collapsed;
      if (!usable)
      {
         FullscreenModeCombo.Items.Clear();
         _loading = false;
         DisplayHint.Text = _monitors.Count == 0 ? "The monitors could not be read." : "The game's settings file was not found: start the game once and close it.";
         return;
      }

      var d = _display!;
      int screen = d.Screen >= 0 && d.Screen < _monitors.Count ? d.Screen : Math.Max(0, _monitors.FindIndex(m => m.Primary));
      MonitorCombo.SelectedIndex = screen;
      WindowModeCombo.SelectedIndex = (int)d.Mode;
      FillFullscreenModes(_monitors[screen], d.Width, d.Height, d.RefreshRate);
      _loading = false;

      if (!d.IsValidOn(_monitors))
      {
         string where = d.Screen >= 0 && d.Screen < _monitors.Count ? $"monitor {d.Screen + 1} ({_monitors[d.Screen].Name})" : $"monitor {d.Screen + 1}, which isn't connected";
         DisplayWarning.Text = $"The game is set to fullscreen at {d.Width}×{d.Height} @ {Math.Round(d.RefreshRate)} Hz on {where}, a mode that monitor doesn't have: the game may not start. Save to apply the mode selected here.";
         DisplayWarning.Visibility = Visibility.Visible;
      }
      UpdateDisplayLabels();
   }

   /// <summary>Lists the monitor's fullscreen modes, selecting the given one if it exists, otherwise the desktop mode.</summary>
   private void FillFullscreenModes(DisplayMonitor monitor, int width, int height, double refresh)
   {
      FullscreenModeCombo.Items.Clear();
      foreach (var mode in monitor.Modes)
         FullscreenModeCombo.Items.Add(mode.ToString());
      var selected = monitor.Find(width, height, refresh)
         ?? monitor.Modes.Where(m => m.Width == width && m.Height == height).OrderByDescending(m => m.RefreshRate).FirstOrDefault()
         ?? monitor.DesktopMode;
      FullscreenModeCombo.SelectedIndex = selected != null ? monitor.Modes.ToList().IndexOf(selected) : (monitor.Modes.Count > 0 ? 0 : -1);
   }

   private void Monitor_Changed(object sender, RoutedEventArgs e)
   {
      if (_loading || SelectedMonitor is not { } monitor)
         return;
      // Keep the chosen resolution and refresh rate if the new monitor has them
      var previous = FullscreenModeCombo.SelectedItem as string;
      var current = _monitors.SelectMany(m => m.Modes).FirstOrDefault(m => m.ToString() == previous);
      _loading = true;
      FillFullscreenModes(monitor, current?.Width ?? monitor.DesktopWidth, current?.Height ?? monitor.DesktopHeight, current?.RefreshRate ?? monitor.DesktopRefresh);
      _loading = false;
      Display_Changed(sender, e);
   }

   private void Display_Changed(object sender, RoutedEventArgs e)
   {
      if (_loading)
         return;
      UpdateDisplayLabels();
      UpdateSettingsLabels();
   }

   private void UpdateDisplayLabels()
   {
      if (SelectedMonitor is not { } monitor)
         return;
      bool fullscreen = SelectedWindowMode == WindowMode.Fullscreen;
      FullscreenModeCombo.IsEnabled = fullscreen;
      FullscreenModeLabel.Opacity = fullscreen ? 1 : 0.5;
      DisplayHint.Text = SelectedWindowMode switch
      {
         WindowMode.Fullscreen => "Exclusive fullscreen switches the monitor to the mode selected here. Only modes this monitor supports are listed.",
         WindowMode.Borderless => $"A window covering the monitor at its desktop resolution ({monitor.DesktopWidth}×{monitor.DesktopHeight} @ {monitor.DesktopRefresh} Hz). The most reliable choice with several monitors or in VR.",
         _ => "The game's window setting is kept; only the monitor and resolution are written.",
      };
   }

   private void ShowSettings()
   {
      _loading = true;
      ModeCombo.SelectedIndex = (int)_settings.Mode;
      VrModeCombo.SelectedIndex = (int)_settings.VrMode;
      CustomScaleSlider.Value = Math.Round(_settings.CustomRenderScale * 100);
      VrCustomScaleSlider.Value = Math.Round(_settings.VrCustomRenderScale * 100);
      VrFactorSlider.Value = _settings.VrResolutionFactor;
      SuperSamplingSlider.Maximum = Math.Max(1.0, _settings.MaxSuperSampling);
      SuperSamplingSlider.Value = _settings.SuperSampling;
      PresetCombo.SelectedIndex = Math.Max(0, Array.FindIndex(ModSettings.Presets, p => p.Value == _settings.Preset));
      SharpnessSlider.Value = _settings.Sharpness;
      LodBiasSlider.Value = _settings.LodBias;
      AutoExposureCheck.IsChecked = _settings.AutoExposure;
      VrSkipMirrorCheck.IsChecked = _settings.VrSkipMirror;
      _loading = false;
      UpdateSettingsLabels();
   }

   private void Settings_Changed(object sender, RoutedEventArgs e)
   {
      if (_loading || ModeCombo.SelectedIndex < 0)
         return;
      _settings.Mode = (QualityMode)ModeCombo.SelectedIndex;
      if (VrModeCombo.SelectedIndex >= 0)
         _settings.VrMode = (QualityMode)VrModeCombo.SelectedIndex;
      _settings.CustomRenderScale = (float)(CustomScaleSlider.Value / 100.0);
      _settings.VrCustomRenderScale = (float)(VrCustomScaleSlider.Value / 100.0);
      _settings.VrResolutionFactor = (float)VrFactorSlider.Value;
      _settings.SuperSampling = (float)SuperSamplingSlider.Value;
      if (PresetCombo.SelectedIndex >= 0)
         _settings.Preset = ModSettings.Presets[PresetCombo.SelectedIndex].Value;
      _settings.Sharpness = (float)SharpnessSlider.Value;
      _settings.LodBias = (float)LodBiasSlider.Value;
      _settings.AutoExposure = AutoExposureCheck.IsChecked == true;
      _settings.VrSkipMirror = VrSkipMirrorCheck.IsChecked == true;
      _settings.Clamp();

      // The supersampling range depends on the render scale (DLSS upscales at most 3x)
      _loading = true;
      SuperSamplingSlider.Maximum = Math.Max(1.0, _settings.MaxSuperSampling);
      SuperSamplingSlider.Value = _settings.SuperSampling;
      _loading = false;
      UpdateSettingsLabels();
   }

   // The DLSS card shows the flat-screen or the VR section, picked with the segmented selector
   private void QualityTarget_Checked(object sender, RoutedEventArgs e)
   {
      if (FlatPanel == null || VrPanel == null)
         return; // during InitializeComponent
      bool vr = VrTab.IsChecked == true;
      FlatPanel.Visibility = vr ? Visibility.Collapsed : Visibility.Visible;
      VrPanel.Visibility = vr ? Visibility.Visible : Visibility.Collapsed;
   }

   /// <summary>The refresh rate of the monitor the game uses (the Display card's selection), 0 if unknown.</summary>
   private int MonitorRefreshRate()
   {
      if (SelectedMonitor is not { } monitor)
         return 0;
      return SelectedWindowMode == WindowMode.Fullscreen && SelectedDisplayMode is { } mode ? (int)Math.Round(mode.RefreshRate) : monitor.DesktopRefresh;
   }

   /// <summary>The display resolution the game uses: the profile's resolution, otherwise the primary screen.</summary>
   private (int Width, int Height) DisplayResolution()
   {
      if (SelectedMonitor is { } monitor && SelectedDisplayMode is { } mode)
         return SelectedWindowMode == WindowMode.Fullscreen ? (mode.Width, mode.Height) : (monitor.DesktopWidth, monitor.DesktopHeight);
      var profile = GameProfile.TryLoad();
      if (profile != null && int.TryParse(profile.Get("GstRender.ResolutionWidth"), out int w) && int.TryParse(profile.Get("GstRender.ResolutionHeight"), out int h) && w > 0 && h > 0)
         return (w, h);
      var dpi = VisualTreeHelper.GetDpi(this);
      return ((int)Math.Round(SystemParameters.PrimaryScreenWidth * dpi.DpiScaleX), (int)Math.Round(SystemParameters.PrimaryScreenHeight * dpi.DpiScaleY));
   }

   private void UpdateSettingsLabels()
   {
      var s = _settings;
      bool off = s.Mode == QualityMode.Off;
      bool vrOff = s.VrMode == QualityMode.Off;
      // The render scale sliders only for Custom (the other modes name their scale)
      var customVisibility = s.Mode == QualityMode.Custom ? Visibility.Visible : Visibility.Collapsed;
      CustomScaleLabel.Visibility = CustomScaleSlider.Visibility = CustomScaleValue.Visibility = customVisibility;
      CustomScaleValue.Text = $"{s.DlssRatio * 100:0.#}%";
      var vrCustomVisibility = s.VrMode == QualityMode.Custom ? Visibility.Visible : Visibility.Collapsed;
      VrCustomScaleLabel.Visibility = VrCustomScaleSlider.Visibility = VrCustomScaleValue.Visibility = vrCustomVisibility;
      VrCustomScaleValue.Text = $"{s.GameVrResolutionScale * 100:0.#}%";
      SuperSamplingSlider.IsEnabled = !off;
      SuperSamplingValue.Text = s.SuperSampling <= 1.0f ? "Off" : $"{s.SuperSampling.ToString("0.0", CultureInfo.InvariantCulture)}x";
      SharpnessValue.Text = s.Sharpness.ToString("0.00", CultureInfo.InvariantCulture);
      LodBiasValue.Text = s.LodBias.ToString("0.0", CultureInfo.InvariantCulture);
      PresetCombo.IsEnabled = s.AnyDlss;
      SharpnessSlider.IsEnabled = LodBiasSlider.IsEnabled = AutoExposureCheck.IsEnabled = s.AnyDlss;
      PresetHint.Text = PresetCombo.SelectedIndex >= 0 ? ModSettings.Presets[PresetCombo.SelectedIndex].Description : "";
      ModeHint.Text = Modes[(int)s.Mode].Hint + (s.SuperSampling > 1.0f && !off
         ? $"  With supersampling the game renders at {s.GameResolutionScale * 100:0.#}% of the display resolution." : "");
      if (off)
         ModeHint.Text = "DLSS is disabled on the flat screen: the game uses its own anti-aliasing at 100% render scale.";
      string factorText = s.VrResolutionFactor.ToString("0.0", CultureInfo.InvariantCulture);
      VrFactorValue.Text = s.VrResolutionFactor <= 1.0f ? "Off" : $"{factorText}x";
      bool vrDlaa = MathF.Abs(s.GameVrResolutionScale - s.VrResolutionFactor) < 0.001f;
      string vrTarget = s.VrResolutionFactor > 1.0f ? $"{factorText}x the headset's recommended resolution" : "the headset's recommended resolution";
      VrModeHint.Text = vrOff
         ? $"DLSS is disabled in VR: the game uses its own anti-aliasing at {s.GameVrResolutionScale * 100:0.#}% VR resolution scale."
         : $"The game renders each eye at {s.GameVrResolutionScale * 100:0.#}% of the headset's recommended resolution (its VR resolution scale)"
           + (vrDlaa ? " with DLSS anti-aliasing." : $" and DLSS upscales it to {vrTarget}.")
           + " Preset K suits VR; M costs about three times more.";
      // Per axis: pixels and GPU cost grow with its square
      VrFactorHint.Text = s.VrResolutionFactor <= 1.0f
         ? "Resolution factor: multiplies the resolution the VR runtime asks for (for example Virtual Desktop's, which can't be raised through SteamVR). Per axis, from 1.1x to 3.0x."
         : $"Each eye is {factorText}x wider and taller than the VR runtime's recommended resolution ({s.VrResolutionFactor * s.VrResolutionFactor:0.#}x the pixels, and about as much GPU time for DLSS and the game's per-pixel work). The headset's runtime scales it back down. Limited in game so both eyes fit in one 16384 pixel wide texture.";
      // The game's desktop window (a mirror of the headset) paces VR to the monitor unless the add-on skips it
      int hz = MonitorRefreshRate();
      string monitorHz = hz > 0 ? $"{hz} Hz" : "the monitor's refresh rate";
      // Not every setup is capped by the monitor: a fix for those who are, VSync off first
      VrMirrorNote.Text = $"Only if your VR frame rate is stuck at the monitor's refresh rate (yours: {monitorHz}; for example 60 fps with a 60 Hz monitor): "
         + "first turn VSync off in the game's video options. If it's still capped, skip the desktop mirror: in VR the game's window on the monitor "
         + $"then isn't updated (it keeps its last image) and VR runs at the headset's refresh rate. {ModSettings.SkipMirrorHotkey} toggles it in game. "
         + "Setting the monitor at or above the headset's refresh rate also avoids the cap.";

      var (dw, dh) = DisplayResolution();
      if (off)
      {
         ResolutionChain.Text = $"In flat-screen mode: game TAA at {dw}×{dh}";
         return;
      }
      int rw = (int)Math.Round(dw * s.GameResolutionScale), rh = (int)Math.Round(dh * s.GameResolutionScale);
      int ow = (int)Math.Round(dw * s.SuperSampling), oh = (int)Math.Round(dh * s.SuperSampling);
      ResolutionChain.Text = s.SuperSampling > 1.0f
         ? $"In flat-screen mode: render {rw}×{rh}  →  DLSS {ow}×{oh}  →  downsampled to {dw}×{dh}"
         : $"In flat-screen mode: render {rw}×{rh}  →  DLSS {dw}×{dh}";
   }

   private void Save_Click(object sender, RoutedEventArgs e) => SaveSettings(showMessage: true);

   private void SaveSettings(bool showMessage)
   {
      if (!HasGame)
      {
         ShowError("Select the game folder first (Install tab).");
         return;
      }
      try
      {
         _settings.Save(IniFile.Load(ReShadeIniPath));
         string profileNote;
         if (GameLocator.IsGameRunning())
            profileNote = "The game is running, so its Resolution Scale was not changed (the game would overwrite it). Close the game and save again to apply the quality mode.";
         else if (GameProfile.TryLoad() is { } profile)
         {
            _settings.ApplyToProfile(profile);
            profileNote = $"The game's Resolution Scale {_settings.GameResolutionScale * 100:0.#}% and VR resolution scale {_settings.GameVrResolutionScale * 100:0.#}% were set.";
            if (_display != null && SelectedMonitor is { } monitor && SelectedDisplayMode is { } mode)
            {
               _display.Mode = SelectedWindowMode;
               _display.Apply(profile, monitor, mode);
               profileNote += SelectedWindowMode switch
               {
                  WindowMode.Fullscreen => $"\nDisplay: fullscreen {mode} on monitor {monitor.Index + 1} ({monitor.Name}).",
                  WindowMode.Borderless => $"\nDisplay: borderless window on monitor {monitor.Index + 1} ({monitor.Name}).",
                  _ => $"\nDisplay: monitor {monitor.Index + 1} ({monitor.Name}).",
               };
               DisplayWarning.Visibility = Visibility.Collapsed;
            }
         }
         else
            profileNote = "The game's settings file was not found: start the game once, close it and save again.";
         SetStatus("Settings saved. " + profileNote.Replace("\n", " "));
         if (showMessage)
            MessageBox.Show("Settings saved.\n\n" + profileNote, "Settings", MessageBoxButton.OK, MessageBoxImage.Information);
      }
      catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
      {
         ShowError($"The settings could not be saved: {ex.Message}");
      }
      RefreshStatus();
   }

   private void Reload_Click(object sender, RoutedEventArgs e)
   {
      LoadSettings();
      SetStatus("Settings reloaded from ReShade.ini.");
   }

   private void Reset_Click(object sender, RoutedEventArgs e)
   {
      _settings = new ModSettings();
      ShowSettings();
      SetStatus("Defaults restored (not saved yet).");
   }

   // ------------------------------------------------------------------ updates

   private void CheckOnStartup_Changed(object sender, RoutedEventArgs e)
   {
      _config.CheckUpdatesOnStartup = CheckOnStartupCheck.IsChecked == true;
      _config.Save();
   }

   private async void CheckUpdates_Click(object sender, RoutedEventArgs e) => await CheckForUpdatesAsync(silent: false);

   private async Task CheckForUpdatesAsync(bool silent)
   {
      CheckUpdatesButton.IsEnabled = false;
      UpdateStatus.Text = "Checking for updates…";
      UpdateStatus.Foreground = (Brush)FindResource("Muted");
      try
      {
         _release = await Updater.CheckAsync();
         if (_release == null)
         {
            UpdateStatus.Text = $"You have the latest version (v{Version}).";
            ShowRelease(null);
         }
         else if (silent && _config.SkippedVersion == _release.Version.ToString(3))
         {
            UpdateStatus.Text = $"v{_release.Version.ToString(3)} is available (skipped).";
            ShowRelease(_release);
         }
         else
         {
            UpdateStatus.Text = $"Version {_release.Version.ToString(3)} is available.";
            UpdateStatus.Foreground = (Brush)FindResource("Good");
            ShowRelease(_release);
            if (silent)
            {
               SetStatus($"Update available: v{_release.Version.ToString(3)} (see the Updates tab).");
               Tabs.SelectedIndex = 2;
            }
         }
      }
      catch (Exception ex) when (ex is System.Net.Http.HttpRequestException or TaskCanceledException or System.Text.Json.JsonException or KeyNotFoundException or InvalidOperationException)
      {
         UpdateStatus.Text = silent ? "Couldn't check for updates (offline?)." : $"Couldn't check for updates: {ex.Message}";
         UpdateStatus.Foreground = (Brush)FindResource("Warn");
      }
      finally
      {
         CheckUpdatesButton.IsEnabled = true;
      }
   }

   private void ShowRelease(ReleaseInfo? release)
   {
      DownloadUpdateButton.Visibility = release != null ? Visibility.Visible : Visibility.Collapsed;
      SkipUpdateButton.Visibility = release != null ? Visibility.Visible : Visibility.Collapsed;
      NotesCard.Visibility = release != null && !string.IsNullOrWhiteSpace(release.Notes) ? Visibility.Visible : Visibility.Collapsed;
      if (release != null)
      {
         NotesTitle.Text = $"What's new in {release.Tag}";
         NotesText.Text = release.Notes.Trim();
      }
   }

   private void SkipUpdate_Click(object sender, RoutedEventArgs e)
   {
      if (_release == null)
         return;
      _config.SkippedVersion = _release.Version.ToString(3);
      _config.Save();
      UpdateStatus.Text = $"v{_config.SkippedVersion} will not be offered at startup again (you can still install it from here).";
      SkipUpdateButton.Visibility = Visibility.Collapsed;
   }

   private async void DownloadUpdate_Click(object sender, RoutedEventArgs e)
   {
      if (_release == null)
         return;
      bool reinstall = HasGame && CreateInstaller().IsInstalled;
      if (reinstall && GameLocator.IsGameRunning())
      {
         ShowError("Close the game before updating: the mod files in the game folder are updated too.");
         return;
      }
      _busy = true;
      UpdateGameRunning();
      DownloadUpdateButton.IsEnabled = CheckUpdatesButton.IsEnabled = false;
      UpdateProgress.Value = 0;
      UpdateProgress.Visibility = Visibility.Visible;
      UpdateStatus.Text = $"Downloading {_release.ZipName}…";
      UpdateStatus.Foreground = (Brush)FindResource("Muted");
      try
      {
         var zip = await Updater.DownloadAsync(_release, new Progress<double>(p => UpdateProgress.Value = p));
         UpdateStatus.Text = "Installing the update…";
         var exe = await Task.Run(() => Updater.ApplyUpdate(zip));
         Updater.Restart(exe, reinstall ? ReinstallArgument : null);
         Application.Current.Shutdown();
      }
      catch (Exception ex) when (ex is System.Net.Http.HttpRequestException or TaskCanceledException or IOException or UnauthorizedAccessException or InvalidOperationException or InvalidDataException)
      {
         UpdateStatus.Text = $"The update failed: {ex.Message}";
         UpdateStatus.Foreground = (Brush)FindResource("Bad");
         UpdateProgress.Visibility = Visibility.Collapsed;
         DownloadUpdateButton.IsEnabled = CheckUpdatesButton.IsEnabled = true;
         _busy = false;
         UpdateGameRunning();
      }
   }

   private static void OpenUrl(string url) => Process.Start(new ProcessStartInfo(url) { UseShellExecute = true });

   private void ReleasesPage_Click(object sender, RoutedEventArgs e) => OpenUrl(Updater.ReleasesPage);

   private void ProjectPage_Click(object sender, RoutedEventArgs e) => OpenUrl($"https://github.com/{Updater.Owner}/{Updater.Repository}");
}
