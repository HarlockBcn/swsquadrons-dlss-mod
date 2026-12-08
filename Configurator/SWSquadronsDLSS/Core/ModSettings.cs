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

   // Core (Luma Framework)
   public const string KeySrUserType = "SRUserType";
   public const string KeyDlssPreset = "DLSSRenderPreset";
   // Mod
   public const string KeyQualityMode = "SWS_QualityMode";
   public const string KeyCustomRenderScale = "SWS_CustomRenderScale";
   public const string KeySuperSampling = "SWS_SuperSampling";
   public const string KeyVrQualityMode = "SWS_VRQualityMode";
   public const string KeySharpness = "SWS_Sharpness";
   public const string KeyLodBias = "SWS_LodBias";
   public const string KeyAutoExposure = "SWS_AutoExposure";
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
   /// VR's quality mode (DLAA to Ultra Performance; DLSS on/off follows <see cref="Mode"/>). In VR the add-on's DLSS target
   /// is the headset's recommended eye resolution (from the VR runtime), so only the game's VR render scale is set: the ratio.
   /// </summary>
   public QualityMode VrMode { get; set; } = QualityMode.DLAA;
   public float CustomRenderScale { get; set; } = 1.0f;
   public float SuperSampling { get; set; } = 1.0f;
   public int Preset { get; set; } = 11;
   public float Sharpness { get; set; } = 1.0f;
   public float LodBias { get; set; } = -1.0f;
   public bool AutoExposure { get; set; } = true;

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

   /// <summary>The game's VR render scale (relative to the headset's recommended eye resolution): the VR mode's DLSS ratio.</summary>
   public float GameVrResolutionScale => MathF.Round(RenderScaleFor(VrMode, 1.0f), 4);

   public void Clamp()
   {
      CustomRenderScale = Math.Clamp(CustomRenderScale, 0.33f, 1.0f);
      SuperSampling = MathF.Round(Math.Clamp(SuperSampling, 1.0f, MathF.Max(1.0f, MaxSuperSampling)) * 10f) / 10f;
      Sharpness = Math.Clamp(Sharpness, 0f, 2f);
      LodBias = Math.Clamp(LodBias, -2f, 0f);
      if (VrMode < QualityMode.DLAA || VrMode > QualityMode.UltraPerformance)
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
      if (ParseInt(ini.Get(Section, KeySrUserType), 2) == 0)
         s.Mode = QualityMode.Off;
      s.CustomRenderScale = ParseFloat(ini.Get(Section, KeyCustomRenderScale), s.CustomRenderScale);
      s.SuperSampling = ParseFloat(ini.Get(Section, KeySuperSampling), s.SuperSampling);
      s.VrMode = (QualityMode)ParseInt(ini.Get(Section, KeyVrQualityMode), 0);
      s.Preset = ParseInt(ini.Get(Section, KeyDlssPreset), s.Preset);
      s.Sharpness = ParseFloat(ini.Get(Section, KeySharpness), s.Sharpness);
      s.LodBias = ParseFloat(ini.Get(Section, KeyLodBias), s.LodBias);
      s.AutoExposure = ParseInt(ini.Get(Section, KeyAutoExposure), 1) != 0;
      s.Clamp();
      return s;
   }

   public void Save(IniFile ini)
   {
      Clamp();
      ini.Set(Section, KeySrUserType, Mode == QualityMode.Off ? "0" : "2");
      ini.Set(Section, KeyQualityMode, ((int)Mode).ToString(CultureInfo.InvariantCulture));
      ini.Set(Section, KeyCustomRenderScale, F(CustomRenderScale));
      ini.Set(Section, KeySuperSampling, F(SuperSampling));
      ini.Set(Section, KeyVrQualityMode, ((int)VrMode).ToString(CultureInfo.InvariantCulture));
      ini.Set(Section, KeyDlssPreset, Preset.ToString(CultureInfo.InvariantCulture));
      ini.Set(Section, KeySharpness, F(Sharpness));
      ini.Set(Section, KeyLodBias, F(LodBias));
      ini.Set(Section, KeyAutoExposure, AutoExposure ? "1" : "0");
      // Until ReShade's tutorial is marked done it keeps its "Press Home to open the overlay" banner on screen forever
      if (!int.TryParse(ini.Get("OVERLAY", "TutorialProgress"), NumberStyles.Integer, CultureInfo.InvariantCulture, out var tutorial) || tutorial < 4)
         ini.Set("OVERLAY", "TutorialProgress", "4");
      ini.Save();
   }

   /// <summary>
   /// The game profile values the mod needs, plus the render scales unless Off: flat = supersampling x DLSS ratio, VR = the
   /// VR mode's DLSS ratio.
   /// </summary>
   public void ApplyToProfile(GameProfile profile)
   {
      profile.Set(ProfileDx12, "0");
      profile.Set(ProfileDynamicResolution, "0");
      if (Mode != QualityMode.Off)
      {
         profile.SetFloat(ProfileResolutionScale, GameResolutionScale);
         profile.SetFloat(ProfileResolutionScaleVR, GameVrResolutionScale);
      }
      profile.Save();
   }
}
