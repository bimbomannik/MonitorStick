using System.Diagnostics;
using System.Runtime.InteropServices;

namespace GammaSpike;

internal static class Program
{
    private const int RampLength = 256;
    private const int TotalRampEntries = RampLength * 3;
    private const uint DISPLAY_DEVICE_ATTACHED_TO_DESKTOP = 0x1;

    private const int WH_KEYBOARD_LL = 13;
    private const int WM_KEYDOWN = 0x0100;
    private const int WM_SYSKEYDOWN = 0x0104;
    private const uint VK_ESCAPE = 0x1B;
    private const uint PM_REMOVE = 0x0001;

    private static LowLevelKeyboardProc? _hookCallback;
    private static IntPtr _hookHandle = IntPtr.Zero;
    private static bool _stopKeyLoop;

    public static int Main(string[] args)
    {
        bool keysMode = args.Any(a => string.Equals(a, "--keys", StringComparison.OrdinalIgnoreCase));

        if (keysMode)
        {
            RunKeysTest();
            return 0;
        }

        RunGammaTest();
        return 0;
    }

    private static void RunGammaTest()
    {
        var displays = EnumerateActiveDisplays();
        Console.WriteLine($"Nalezeno aktivních displejů: {displays.Count}");

        foreach (var (deviceName, adapterString, monitorString, monitorId) in displays)
        {
            Console.WriteLine();
            Console.WriteLine($"=== {deviceName} ===");
            Console.WriteLine($"  Adaptér: {adapterString}");
            Console.WriteLine($"  Monitor: {monitorString} ({monitorId})");

            IntPtr hdc = CreateDC("DISPLAY", deviceName, null, IntPtr.Zero);
            if (hdc == IntPtr.Zero)
            {
                Console.WriteLine($"  CHYBA: CreateDC selhalo (Win32 error: {Marshal.GetLastWin32Error()})");
                continue;
            }

            try
            {
                var originalRamp = new ushort[TotalRampEntries];
                bool gotOriginal = GetDeviceGammaRamp(hdc, originalRamp);
                int getErr = gotOriginal ? 0 : Marshal.GetLastWin32Error();
                Console.WriteLine($"  GetDeviceGammaRamp (záloha): {gotOriginal}" +
                    (gotOriginal
                        ? $" | R[255]={originalRamp[255]}, G[255]={originalRamp[511]}, B[255]={originalRamp[767]}"
                        : $" (Win32 error: {getErr})"));

                var restoreRamp = gotOriginal ? originalRamp : CreateIdentityRamp();

                try
                {
                    (int Brightness, int Warmth)[] probes =
                    [
                        (90, 0),
                        (80, 0),
                        (70, 0),
                        (60, 0),
                        (55, 0),
                        (50, 0),
                        (45, 0),
                        (75, 40),
                        (65, 50),
                    ];

                    (int Brightness, int Warmth)? lastAccepted = null;
                    ushort[]? lastAcceptedRamp = null;

                    Console.WriteLine("  Testuji práh SetDeviceGammaRamp:");
                    foreach (var (brightness, warmth) in probes)
                    {
                        var probeRamp = CreateTestRamp(brightness / 100.0, warmth / 100.0);
                        bool ok = SetDeviceGammaRamp(hdc, probeRamp);
                        int err = ok ? 0 : Marshal.GetLastWin32Error();
                        Console.WriteLine($"    jas {brightness,3} %, filtr {warmth,2} % -> {ok}" +
                            $" (cíl R/G/B[255]={probeRamp[255]}/{probeRamp[511]}/{probeRamp[767]}" +
                            (ok ? ")" : $", err={err})"));

                        if (ok)
                        {
                            lastAccepted = (brightness, warmth);
                            lastAcceptedRamp = probeRamp;
                        }
                    }

                    if (lastAccepted is not null && lastAcceptedRamp is not null)
                    {
                        bool reapplyOk = SetDeviceGammaRamp(hdc, lastAcceptedRamp);
                        var readbackRamp = new ushort[TotalRampEntries];
                        bool readbackOk = GetDeviceGammaRamp(hdc, readbackRamp);
                        Console.WriteLine($"  Držím poslední přijatou rampu ({lastAccepted.Value.Brightness} % jas, {lastAccepted.Value.Warmth} % filtr, reapply={reapplyOk}):");
                        Console.WriteLine($"  GetDeviceGammaRamp (readback): {readbackOk}" +
                            (readbackOk
                                ? $" | R[255]={readbackRamp[255]}, G[255]={readbackRamp[511]}, B[255]={readbackRamp[767]}"
                                : $" (Win32 error: {Marshal.GetLastWin32Error()})"));
                        Console.WriteLine("  Čekám 2500 ms pro vizuální ověření...");
                        Thread.Sleep(2500);
                    }
                    else
                    {
                        Console.WriteLine("  Žádná z testovaných ramp nebyla přijata.");
                    }
                }
                finally
                {
                    bool restored = SetDeviceGammaRamp(hdc, restoreRamp);
                    int restoreErr = restored ? 0 : Marshal.GetLastWin32Error();
                    Console.WriteLine($"  Obnova původní rampy: {restored}" +
                        (restored ? "" : $" (Win32 error: {restoreErr})"));
                }
            }
            finally
            {
                DeleteDC(hdc);
            }
        }
    }

    private static void RunKeysTest()
    {
        Console.WriteLine("Spouštím 10s test globálního hooku klávesnice (WH_KEYBOARD_LL).");
        Console.WriteLine("Mačkej klávesy jasu (Fn+jas) nebo jiné klávesy. Esc test ukončí dříve.");

        _stopKeyLoop = false;
        _hookCallback = HookCallback;

        using var process = Process.GetCurrentProcess();
        using var module = process.MainModule!;
        _hookHandle = SetWindowsHookEx(WH_KEYBOARD_LL, _hookCallback, GetModuleHandle(module.ModuleName), 0);

        if (_hookHandle == IntPtr.Zero)
        {
            Console.WriteLine($"CHYBA: SetWindowsHookEx selhalo (Win32 error: {Marshal.GetLastWin32Error()})");
            return;
        }

        try
        {
            var sw = Stopwatch.StartNew();
            while (!_stopKeyLoop && sw.Elapsed < TimeSpan.FromSeconds(10))
            {
                while (PeekMessage(out MSG msg, IntPtr.Zero, 0, 0, PM_REMOVE))
                {
                    TranslateMessage(ref msg);
                    DispatchMessage(ref msg);
                }

                Thread.Sleep(15);
            }

            Console.WriteLine("Test kláves ukončen.");
        }
        finally
        {
            UnhookWindowsHookEx(_hookHandle);
            _hookHandle = IntPtr.Zero;
        }
    }

    private static IntPtr HookCallback(int nCode, IntPtr wParam, IntPtr lParam)
    {
        if (nCode >= 0)
        {
            int msg = wParam.ToInt32();
            if (msg == WM_KEYDOWN || msg == WM_SYSKEYDOWN)
            {
                var info = Marshal.PtrToStructure<KBDLLHOOKSTRUCT>(lParam);
                Console.WriteLine($"  Klávesa: vkCode=0x{info.vkCode:X2} ({info.vkCode}), scanCode=0x{info.scanCode:X2}, flags=0x{info.flags:X2}");

                if (info.vkCode == VK_ESCAPE)
                {
                    _stopKeyLoop = true;
                }
            }
        }

        return CallNextHookEx(_hookHandle, nCode, wParam, lParam);
    }

    private static List<(string DeviceName, string AdapterString, string MonitorString, string MonitorId)> EnumerateActiveDisplays()
    {
        var result = new List<(string, string, string, string)>();

        for (uint deviceIndex = 0; ; deviceIndex++)
        {
            var adapter = new DISPLAY_DEVICE { cb = (uint)Marshal.SizeOf<DISPLAY_DEVICE>() };
            if (!EnumDisplayDevices(null, deviceIndex, ref adapter, 0))
            {
                break;
            }

            if ((adapter.StateFlags & DISPLAY_DEVICE_ATTACHED_TO_DESKTOP) == 0)
            {
                continue;
            }

            var monitor = new DISPLAY_DEVICE { cb = (uint)Marshal.SizeOf<DISPLAY_DEVICE>() };
            string monitorString = "(neznámý monitor)";
            string monitorId = "-";
            if (EnumDisplayDevices(adapter.DeviceName, 0, ref monitor, 0))
            {
                monitorString = monitor.DeviceString;
                monitorId = monitor.DeviceID;
            }

            result.Add((adapter.DeviceName, adapter.DeviceString, monitorString, monitorId));
        }

        return result;
    }

    private static ushort[] CreateIdentityRamp()
    {
        var ramp = new ushort[TotalRampEntries];
        for (int i = 0; i < RampLength; i++)
        {
            ushort value = (ushort)(i * 257);
            ramp[i] = value;
            ramp[RampLength + i] = value;
            ramp[RampLength * 2 + i] = value;
        }
        return ramp;
    }

    private static ushort[] CreateTestRamp(double brightness, double warmth)
    {
        double redScale = brightness;
        double greenScale = brightness * (1.0 - 0.18 * warmth);
        double blueScale = brightness * (1.0 - 0.45 * warmth);

        var ramp = new ushort[TotalRampEntries];
        for (int i = 0; i < RampLength; i++)
        {
            double normalized = i / 255.0;
            ramp[i] = ToRampValue(normalized * redScale);
            ramp[RampLength + i] = ToRampValue(normalized * greenScale);
            ramp[RampLength * 2 + i] = ToRampValue(normalized * blueScale);
        }
        return ramp;
    }

    private static ushort ToRampValue(double value) =>
        (ushort)Math.Clamp(Math.Round(value * 65535.0), 0, 65535);

    private delegate IntPtr LowLevelKeyboardProc(int nCode, IntPtr wParam, IntPtr lParam);

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct DISPLAY_DEVICE
    {
        public uint cb;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)]
        public string DeviceName;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)]
        public string DeviceString;
        public uint StateFlags;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)]
        public string DeviceID;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)]
        public string DeviceKey;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct KBDLLHOOKSTRUCT
    {
        public uint vkCode;
        public uint scanCode;
        public uint flags;
        public uint time;
        public IntPtr dwExtraInfo;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct POINT
    {
        public int x;
        public int y;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct MSG
    {
        public IntPtr hwnd;
        public uint message;
        public IntPtr wParam;
        public IntPtr lParam;
        public uint time;
        public POINT pt;
    }

    [DllImport("gdi32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern IntPtr CreateDC(string lpszDriver, string lpszDevice, string? lpszOutput, IntPtr lpInitData);

    [DllImport("gdi32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool DeleteDC(IntPtr hdc);

    [DllImport("gdi32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GetDeviceGammaRamp(IntPtr hdc, [Out] ushort[] lpRamp);

    [DllImport("gdi32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool SetDeviceGammaRamp(IntPtr hdc, [In] ushort[] lpRamp);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool EnumDisplayDevices(string? lpDevice, uint iDevNum, ref DISPLAY_DEVICE lpDisplayDevice, uint dwFlags);

    [DllImport("user32.dll", CharSet = CharSet.Auto, SetLastError = true)]
    private static extern IntPtr SetWindowsHookEx(int idHook, LowLevelKeyboardProc lpfn, IntPtr hMod, uint dwThreadId);

    [DllImport("user32.dll", CharSet = CharSet.Auto, SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool UnhookWindowsHookEx(IntPtr hhk);

    [DllImport("user32.dll", CharSet = CharSet.Auto, SetLastError = true)]
    private static extern IntPtr CallNextHookEx(IntPtr hhk, int nCode, IntPtr wParam, IntPtr lParam);

    [DllImport("kernel32.dll", CharSet = CharSet.Auto, SetLastError = true)]
    private static extern IntPtr GetModuleHandle(string? lpModuleName);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool PeekMessage(out MSG lpMsg, IntPtr hWnd, uint wMsgFilterMin, uint wMsgFilterMax, uint wRemoveMsg);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool TranslateMessage(ref MSG lpMsg);

    [DllImport("user32.dll")]
    private static extern IntPtr DispatchMessage(ref MSG lpMsg);
}
