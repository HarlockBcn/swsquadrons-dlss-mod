using System.Globalization;
using System.Runtime.InteropServices;

namespace SWSquadronsDLSS.Core;

/// <summary>A fullscreen display mode as DXGI reports it (the refresh rate is a rational, e.g. 75029/1000).</summary>
public sealed record DisplayMode(int Width, int Height, uint RefreshNumerator, uint RefreshDenominator)
{
   public double RefreshRate => RefreshDenominator == 0 ? 0 : (double)RefreshNumerator / RefreshDenominator;

   /// <summary>The refresh rate as the game writes it in its profile (float, 6 decimals: 75.028999).</summary>
   public string ProfileRefreshRate => ((float)RefreshRate).ToString("0.000000", CultureInfo.InvariantCulture);

   public override string ToString() => $"{Width}×{Height} @ {Math.Round(RefreshRate)} Hz";
}

/// <summary>One monitor, in the order the game numbers them (GstRender.FullscreenScreen = DXGI output index of the first GPU).</summary>
public sealed record DisplayMonitor(int Index, string DeviceName, string Name, bool Primary, int DesktopWidth, int DesktopHeight, int DesktopRefresh, IReadOnlyList<DisplayMode> Modes)
{
   /// <summary>The mode matching the desktop (resolution and refresh), used as the default fullscreen mode.</summary>
   public DisplayMode? DesktopMode =>
      Modes.Where(m => m.Width == DesktopWidth && m.Height == DesktopHeight).OrderBy(m => Math.Abs(m.RefreshRate - DesktopRefresh)).FirstOrDefault();

   public DisplayMode? Find(int width, int height, double refresh) =>
      Modes.Where(m => m.Width == width && m.Height == height && Math.Abs(m.RefreshRate - refresh) < 0.5).OrderBy(m => Math.Abs(m.RefreshRate - refresh)).FirstOrDefault();

   public override string ToString() => $"{Index + 1}: {Name}{(Primary ? " (main)" : "")} — {DesktopWidth}×{DesktopHeight} @ {DesktopRefresh} Hz";
}

/// <summary>Lists the monitors of the first GPU through DXGI (no extra dependencies: COM calls through the vtables).</summary>
public static class DisplayInfo
{
   private const int DxgiFormatR8G8B8A8Unorm = 28;
   private const int DxgiErrorNotFound = unchecked((int)0x887A0002);

   [DllImport("dxgi.dll")]
   private static extern int CreateDXGIFactory1(ref Guid riid, out IntPtr factory);

   [UnmanagedFunctionPointer(CallingConvention.StdCall)] private delegate uint ReleaseFn(IntPtr self);
   [UnmanagedFunctionPointer(CallingConvention.StdCall)] private delegate int EnumFn(IntPtr self, uint index, out IntPtr result);
   [UnmanagedFunctionPointer(CallingConvention.StdCall)] private delegate int GetDescFn(IntPtr self, IntPtr desc);
   [UnmanagedFunctionPointer(CallingConvention.StdCall)] private delegate int GetModesFn(IntPtr self, int format, uint flags, ref uint count, IntPtr modes);

   private static T Method<T>(IntPtr obj, int slot) where T : Delegate =>
      Marshal.GetDelegateForFunctionPointer<T>(Marshal.ReadIntPtr(Marshal.ReadIntPtr(obj), slot * IntPtr.Size));

   private static void Release(IntPtr obj)
   {
      if (obj != IntPtr.Zero)
         Method<ReleaseFn>(obj, 2)(obj);
   }

   [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
   private struct DisplayDevice
   {
      public int cb;
      [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] public string DeviceName;
      [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)] public string DeviceString;
      public int StateFlags;
      [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)] public string DeviceID;
      [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)] public string DeviceKey;
   }

   [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
   private struct DevMode
   {
      [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] public string DeviceName;
      public short SpecVersion, DriverVersion, Size, DriverExtra;
      public int Fields, PositionX, PositionY, DisplayOrientation, DisplayFixedOutput;
      public short Color, Duplex, YResolution, TTOption, Collate;
      [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] public string FormName;
      public short LogPixels;
      public int BitsPerPel, PelsWidth, PelsHeight, DisplayFlags, DisplayFrequency;
   }

   [DllImport("user32.dll", CharSet = CharSet.Unicode)]
   private static extern bool EnumDisplayDevices(string? device, uint index, ref DisplayDevice dd, uint flags);

   [DllImport("user32.dll", CharSet = CharSet.Unicode)]
   private static extern bool EnumDisplaySettings(string device, int mode, ref DevMode dm);

   private const int EnumCurrentSettings = -1;
   private const int DisplayDevicePrimary = 0x4;

   private static string FriendlyName(string device)
   {
      var dd = new DisplayDevice { cb = Marshal.SizeOf<DisplayDevice>() };
      return EnumDisplayDevices(device, 0, ref dd, 0) && !string.IsNullOrWhiteSpace(dd.DeviceString) ? dd.DeviceString.Trim() : device.Replace(@"\\.\", "");
   }

   private static bool IsPrimary(string device)
   {
      var dd = new DisplayDevice { cb = Marshal.SizeOf<DisplayDevice>() };
      for (uint i = 0; EnumDisplayDevices(null, i, ref dd, 0); i++)
      {
         if (string.Equals(dd.DeviceName, device, StringComparison.OrdinalIgnoreCase))
            return (dd.StateFlags & DisplayDevicePrimary) != 0;
         dd.cb = Marshal.SizeOf<DisplayDevice>();
      }
      return false;
   }

   private static List<DisplayMode> Modes(IntPtr output)
   {
      var getModes = Method<GetModesFn>(output, 8);
      uint count = 0;
      if (getModes(output, DxgiFormatR8G8B8A8Unorm, 0, ref count, IntPtr.Zero) < 0 || count == 0)
         return new();
      const int modeSize = 28; // DXGI_MODE_DESC
      var buffer = Marshal.AllocHGlobal((int)count * modeSize);
      try
      {
         if (getModes(output, DxgiFormatR8G8B8A8Unorm, 0, ref count, buffer) < 0)
            return new();
         var modes = new List<DisplayMode>();
         for (int i = 0; i < count; i++)
         {
            var p = buffer + i * modeSize;
            modes.Add(new DisplayMode(Marshal.ReadInt32(p), Marshal.ReadInt32(p, 4), (uint)Marshal.ReadInt32(p, 8), (uint)Marshal.ReadInt32(p, 12)));
         }
         // DXGI repeats each mode per scaling / scanline variant
         return modes.Distinct().OrderByDescending(m => m.Width * m.Height).ThenByDescending(m => m.Width).ThenByDescending(m => m.RefreshRate).ToList();
      }
      finally
      {
         Marshal.FreeHGlobal(buffer);
      }
   }

   /// <summary>The monitors of the first GPU, in DXGI order. Empty if DXGI is unavailable.</summary>
   public static List<DisplayMonitor> GetMonitors()
   {
      var monitors = new List<DisplayMonitor>();
      var iid = new Guid("770aae78-f26f-4dba-a829-253c83d1b387"); // IDXGIFactory1
      if (CreateDXGIFactory1(ref iid, out var factory) < 0)
         return monitors;
      IntPtr adapter = IntPtr.Zero;
      try
      {
         if (Method<EnumFn>(factory, 12)(factory, 0, out adapter) < 0) // EnumAdapters1(0)
            return monitors;
         var desc = Marshal.AllocHGlobal(128); // DXGI_OUTPUT_DESC (96 bytes)
         try
         {
            for (uint i = 0; ; i++)
            {
               int hr = Method<EnumFn>(adapter, 7)(adapter, i, out var output); // EnumOutputs
               if (hr == DxgiErrorNotFound || hr < 0)
                  break;
               try
               {
                  if (Method<GetDescFn>(output, 7)(output, desc) < 0)
                     continue;
                  var device = Marshal.PtrToStringUni(desc) ?? "";
                  int width = Marshal.ReadInt32(desc, 72) - Marshal.ReadInt32(desc, 64);
                  int height = Marshal.ReadInt32(desc, 76) - Marshal.ReadInt32(desc, 68);
                  var dm = new DevMode { Size = (short)Marshal.SizeOf<DevMode>() };
                  int refresh = EnumDisplaySettings(device, EnumCurrentSettings, ref dm) ? dm.DisplayFrequency : 60;
                  monitors.Add(new DisplayMonitor((int)i, device, FriendlyName(device), IsPrimary(device), width, height, refresh, Modes(output)));
               }
               finally
               {
                  Release(output);
               }
            }
         }
         finally
         {
            Marshal.FreeHGlobal(desc);
         }
      }
      catch (Exception ex) when (ex is DllNotFoundException or EntryPointNotFoundException or SEHException)
      {
      }
      finally
      {
         Release(adapter);
         Release(factory);
      }
      return monitors;
   }
}
