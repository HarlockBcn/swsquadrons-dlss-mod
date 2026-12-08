using System.Globalization;

namespace SWSquadronsDLSS.Core;

public enum QualityMode
{
   DLAA = 0,
   Quality = 1,
   Balanced = 2,
   Performance = 3,
   UltraPerformance = 4,
   Custom = 5,
   Off = 6,
}

public sealed record DlssPreset(string Name, int Value, string Description);

/// <summary>
/// The mod settings, mirroring docs/settings-contract.md (ReShade.ini section [Luma] + the game's render scale).
/// Every key name lives here only.
/// </summary>
public sealed class ModSettings
{
   public const string Section = "Luma";
   public const float MaxSuperSamplingFactor = 3.0f;
   public const float MaxVrResolutionFactor = 3.0f;

   // Core (Luma Framework)
   public const string KeySrUserType = "SRUserType";
   public const string KeyDlssPreset = "DLSSRenderPreset";
   // Mod
   public const string KeyQualityMode = "SWS_QualityMode";
   public const string KeyCustomRenderScale = "SWS_CustomRenderScale";
   public const string KeySuperSampling = "SWS_SuperSampling";
   public const string KeyVrQualityMode = "SWS_VRQualityMode";
   public const string KeyVrCustomRenderScale = "SWS_VRCustomRenderScale";
   public const string KeyVrResolutionFactor = "SWS_VRResolutionFactor";
   public const string KeySharpness = "SWS_Sharpness";
   public const string KeyLodBias = "SWS_LodBias";
   public const string KeyAutoExposure = "SWS_AutoExposure";
   public const string KeyVrSkipMirror = "SWS_VRSkipMirror";
   /// <summary>The add-on's in-game shortcut that toggles <see cref="VrSkipMirror"/>.</summary>
   public const string SkipMirrorHotkey = "Ctrl+Shift+M";
   // Game profile
   public const string ProfileResolutionScale = "GstRender.ResolutionScale";
   public const string ProfileResolutionScaleVR = "GstRender.ResolutionScaleVR";
   public const string ProfileDx12 = "GstRender.EnableDx12";
   public const string ProfileDynamicResolution = "GstRender.EnableDynamicResolution";

   public static readonly DlssPreset[] Presets =
   {
      new("Default", 0, "NVIDIA's recommended preset for each mode"),
      new("K (transformer)", 11, "DLSS 4 transformer: best for DLAA and Quality"),
      new("M (transformer)", 13, "DLSS 4.5 transformer: tuned for Performance modes"),
      new("L (transformer)", 12, "DLSS 4.5 transformer: tuned for Ultra Performance"),
      new("J (transformer)", 10, "First DLSS 4 transformer"),
      new("E (CNN)", 5, "Legacy CNN model: faster, blurrier"),
      new("F (CNN)", 6, "Legacy CNN model for Ultra Performance / DLAA"),
   };

   public QualityMode Mode { get; set; } = QualityMode.DLAA;
   /// <summary>
   /// VR's quality mode, the same choices as flat screen. In VR the add-on's DLSS target is the headset's recommended eye
   /// resolution (from the VR runtime), so only the game's VR render scale is set: the ratio (no supersampling).
   /// </summary>
   public QualityMode VrMode { get; set; } = QualityMode.DLAA;
   public float CustomRenderScale { get; set; } = 1.0f;
   public float VrCustomRenderScale { get; set; } = 1.0f;
   /// <summary>
   /// VR resolution factor (per axis): DLSS's VR output is the headset's recommended eye resolution x this factor, and the
   /// game's VR render scale is factor x the VR mode's ratio. With VR Off the game renders natively at the factor.
   /// </summary>
   public float VrResolutionFactor { get; set; } = 1.0f;
   public float SuperSampling { get; set; } = 1.0f;
   public int Preset { get; set; } = 11;
   public float Sharpness { get; set; } = 1.0f;
   public float LodBias { get; set; } = -1.0f;
   public bool AutoExposure { get; set; } = true;
   /// <summary>
   /// VR: the game's desktop window (a mirror of the headset) isn't presented, so the monitor's refresh rate doesn't cap VR.
   /// </summary>
   public bool VrSkipMirror { get; set; } = false;

   public static float RenderScaleFor(QualityMode mode, float custom) => mode switch
   {
      QualityMode.DLAA => 1.0f,
      QualityMode.Quality => 2.0f / 3.0f,
      QualityMode.Balanced => 0.58f,
      QualityMode.Performance => 0.5f,
      QualityMode.UltraPerformance => 1.0f / 3.0f,
      QualityMode.Custom => Math.Clamp(custom, 0.33f, 1.0f),
      _ => 1.0f,
   };

   /// <summary>DLSS input/output ratio of the quality mode (render size relative to the DLSS output).</summary>
   public float DlssRatio => RenderScaleFor(Mode, CustomRenderScale);

   /// <summary>
   /// The game's render scale (relative to the display): the DLSS output is display x supersampling and the quality mode
   /// applies to it, so render = display x supersampling x ratio. Above 1.0 with supersampling.
   /// </summary>
   // Rounded so exact products stay exact (1.5 x 2/3 = 1.0000, not a 1921 px wide render)
   public float GameResolutionScale => MathF.Round((Mode == QualityMode.Off ? 1.0f : SuperSampling) * DlssRatio, 4);

   public float MaxSuperSampling => MaxSuperSamplingFactor;

   /// <summary>
   /// The game's VR render scale (relative to the headset's recommended eye resolution): resolution factor x the VR mode's
   /// DLSS ratio (Off: the factor alone, the game's TAA at that resolution).
   /// </summary>
   public float GameVrResolutionScale => MathF.Round(VrResolutionFactor * RenderScaleFor(VrMode, VrCustomRenderScale), 4);

   /// <summary>DLSS is used somewhere (flat screen or VR): the upscaler stays selected, each Off target keeps the game's TAA.</summary>
   public bool AnyDlss => Mode != QualityMode.Off || VrMode != QualityMode.Off;

   public void Clamp()
   {
      CustomRenderScale = Math.Clamp(CustomRenderScale, 0.33f, 1.0f);
      VrCustomRenderScale = Math.Clamp(VrCustomRenderScale, 0.33f, 1.0f);
      SuperSampling = MathF.Round(Math.Clamp(SuperSampling, 1.0f, MathF.Max(1.0f, MaxSuperSampling)) * 10f) / 10f;
      VrResolutionFactor = MathF.Round(Math.Clamp(VrResolutionFactor, 1.0f, MaxVrResolutionFactor) * 10f) / 10f;
      Sharpness = Math.Clamp(Sharpness, 0f, 2f);
      LodBias = Math.Clamp(LodBias, -2f, 0f);
      if (Mode < QualityMode.DLAA || Mode > QualityMode.Off)
         Mode = QualityMode.DLAA;
      if (VrMode < QualityMode.DLAA || VrMode > QualityMode.Off)
         VrMode = QualityMode.DLAA;
      if (Presets.All(p => p.Value != Preset))
         Preset = 0;
   }

   private static float ParseFloat(string? s, float fallback) =>
      float.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out var v) ? v : fallback;

   private static int ParseInt(string? s, int fallback) =>
      int.TryParse(s, NumberStyles.Integer, CultureInfo.InvariantCulture, out var v) ? v : fallback;

   private static string F(float v) => v.ToString("0.######", CultureInfo.InvariantCulture);

   public static ModSettings Load(IniFile ini)
   {
      var s = new ModSettings();
      s.Mode = (QualityMode)Math.Clamp(ParseInt(ini.Get(Section, KeyQualityMode), 0), 0, 6);
      s.VrMode = (QualityMode)ParseInt(ini.Get(Section, KeyVrQualityMode), 0);
      // No upscaler selected: DLSS is off everywhere (before 0.2, Off was one setting for flat screen and VR)
      if (ParseInt(ini.Get(Section, KeySrUserType), 2) == 0)
         s.Mode = s.VrMode = QualityMode.Off;
      s.CustomRenderScale = ParseFloat(ini.Get(Section, KeyCustomRenderScale), s.CustomRenderScale);
      s.VrCustomRenderScale = ParseFloat(ini.Get(Section, KeyVrCustomRenderScale), s.VrCustomRenderScale);
      s.VrResolutionFactor = ParseFloat(ini.Get(Section, KeyVrResolutionFactor), s.VrResolutionFactor);
      s.SuperSampling = ParseFloat(ini.Get(Section, KeySuperSampling), s.SuperSampling);
      s.Preset = ParseInt(ini.Get(Section, KeyDlssPreset), s.Preset);
      s.Sharpness = ParseFloat(ini.Get(Section, KeySharpness), s.Sharpness);
      s.LodBias = ParseFloat(ini.Get(Section, KeyLodBias), s.LodBias);
      s.AutoExposure = ParseInt(ini.Get(Section, KeyAutoExposure), 1) != 0;
      s.VrSkipMirror = ParseInt(ini.Get(Section, KeyVrSkipMirror), 0) != 0;
      s.Clamp();
      return s;
   }

   public void Save(IniFile ini)
   {
      Clamp();
      ini.Set(Section, KeySrUserType, AnyDlss ? "2" : "0");
      ini.Set(Section, KeyQualityMode, ((int)Mode).ToString(CultureInfo.InvariantCulture));
      ini.Set(Section, KeyCustomRenderScale, F(CustomRenderScale));
      ini.Set(Section, KeySuperSampling, F(SuperSampling));
      ini.Set(Section, KeyVrQualityMode, ((int)VrMode).ToString(CultureInfo.InvariantCulture));
      ini.Set(Section, KeyVrCustomRenderScale, F(VrCustomRenderScale));
      ini.Set(Section, KeyVrResolutionFactor, F(VrResolutionFactor));
      ini.Set(Section, KeyDlssPreset, Preset.ToString(CultureInfo.InvariantCulture));
      ini.Set(Section, KeySharpness, F(Sharpness));
      ini.Set(Section, KeyLodBias, F(LodBias));
      ini.Set(Section, KeyAutoExposure, AutoExposure ? "1" : "0");
      ini.Set(Section, KeyVrSkipMirror, VrSkipMirror ? "1" : "0");
      // Until ReShade's tutorial is marked done it keeps its "Press Home to open the overlay" banner on screen forever
      if (!int.TryParse(ini.Get("OVERLAY", "TutorialProgress"), NumberStyles.Integer, CultureInfo.InvariantCulture, out var tutorial) || tutorial < 4)
         ini.Set("OVERLAY", "TutorialProgress", "4");
      ini.Save();
   }

   /// <summary>
   /// The game profile values the mod needs, plus each target's render scale: flat = supersampling x DLSS ratio (100% when
   /// Off), VR = resolution factor x the VR mode's DLSS ratio (the factor alone when Off).
   /// </summary>
   public void ApplyToProfile(GameProfile profile)
   {
      profile.Set(ProfileDx12, "0");
      profile.Set(ProfileDynamicResolution, "0");
      profile.SetFloat(ProfileResolutionScale, GameResolutionScale);
      profile.SetFloat(ProfileResolutionScaleVR, GameVrResolutionScale);
      profile.Save();
   }
}
