using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Security;
using Microsoft.Win32;
using MonitorStick.Core;

namespace MonitorStick.Services;

public enum GammaRangeChangeStatus
{
    Succeeded,
    Cancelled,
    Failed,
}

public sealed record GammaRangeChangeResult(GammaRangeChangeStatus Status, string? ErrorMessage = null);

public interface IGammaRangeRegistry
{
    int? ReadGammaRangeValue();
    void WriteGammaRangeValue(int value);
    void DeleteGammaRangeValue();
}

public interface IBootTimeProvider
{
    DateTimeOffset GetCurrentBootTimeUtc();
}

public interface IElevatedRangeRunner
{
    Task<GammaRangeChangeResult> RunElevatedAsync(string executablePath, string argument, AppStrings strings);
}

public sealed class WindowsGammaRangeRegistry : IGammaRangeRegistry
{
    public const string IcmRegistryKeyPath = @"SOFTWARE\Microsoft\Windows NT\CurrentVersion\ICM";
    public const string IcmValueName = "GdiIcmGammaRange";

    public int? ReadGammaRangeValue()
    {
        try
        {
            using RegistryKey baseKey = RegistryKey.OpenBaseKey(RegistryHive.LocalMachine, RegistryView.Registry64);
            using RegistryKey? icmKey = baseKey.OpenSubKey(IcmRegistryKeyPath, writable: false);
            object? raw = icmKey?.GetValue(IcmValueName);
            return raw is int intVal ? intVal : null;
        }
        catch (Exception ex) when (ex is SecurityException or UnauthorizedAccessException or IOException)
        {
            return null;
        }
    }

    public void WriteGammaRangeValue(int value)
    {
        using RegistryKey baseKey = RegistryKey.OpenBaseKey(RegistryHive.LocalMachine, RegistryView.Registry64);
        using RegistryKey icmKey = baseKey.CreateSubKey(IcmRegistryKeyPath, writable: true)
            ?? throw new IOException($"Could not open or create HKLM\\{IcmRegistryKeyPath}.");
        icmKey.SetValue(IcmValueName, value, RegistryValueKind.DWord);
    }

    public void DeleteGammaRangeValue()
    {
        using RegistryKey baseKey = RegistryKey.OpenBaseKey(RegistryHive.LocalMachine, RegistryView.Registry64);
        using RegistryKey? icmKey = baseKey.OpenSubKey(IcmRegistryKeyPath, writable: true);
        icmKey?.DeleteValue(IcmValueName, throwOnMissingValue: false);
    }
}

public sealed class EnvironmentBootTimeProvider : IBootTimeProvider
{
    public DateTimeOffset GetCurrentBootTimeUtc() =>
        DateTimeOffset.UtcNow - TimeSpan.FromMilliseconds(Environment.TickCount64);
}

public sealed class WindowsElevatedRangeRunner : IElevatedRangeRunner
{
    private const int ErrorCancelled = 1223;
    private static readonly TimeSpan ElevatedProcessTimeout = TimeSpan.FromMinutes(2);

    public async Task<GammaRangeChangeResult> RunElevatedAsync(string executablePath, string argument, AppStrings strings)
    {
        var startInfo = new ProcessStartInfo
        {
            FileName = executablePath,
            Arguments = argument,
            UseShellExecute = true,
            Verb = "runas",
        };

        try
        {
            using Process? process = Process.Start(startInfo);
            if (process is null)
            {
                return new GammaRangeChangeResult(GammaRangeChangeStatus.Failed, strings.GammaRangeError);
            }

            using var cts = new CancellationTokenSource(ElevatedProcessTimeout);
            await process.WaitForExitAsync(cts.Token).ConfigureAwait(false);
            return process.ExitCode == 0
                ? new GammaRangeChangeResult(GammaRangeChangeStatus.Succeeded)
                : new GammaRangeChangeResult(GammaRangeChangeStatus.Failed, strings.GammaRangeError);
        }
        catch (Win32Exception ex) when (ex.NativeErrorCode == ErrorCancelled)
        {
            return new GammaRangeChangeResult(GammaRangeChangeStatus.Cancelled);
        }
        catch (Exception)
        {
            return new GammaRangeChangeResult(GammaRangeChangeStatus.Failed, strings.GammaRangeError);
        }
    }
}

public sealed class GammaRangeService
{
    public const string UnlockArg = "--unlock-gamma-range";
    public const string LockArg = "--lock-gamma-range";
    public const int IcmUnlockedValue = 256;

    private readonly IGammaRangeRegistry _registry;
    private readonly IBootTimeProvider _bootTimeProvider;
    private readonly IElevatedRangeRunner _elevatedRunner;

    public GammaRangeService(
        IGammaRangeRegistry? registry = null,
        IBootTimeProvider? bootTimeProvider = null,
        IElevatedRangeRunner? elevatedRunner = null)
    {
        _registry = registry ?? new WindowsGammaRangeRegistry();
        _bootTimeProvider = bootTimeProvider ?? new EnvironmentBootTimeProvider();
        _elevatedRunner = elevatedRunner ?? new WindowsElevatedRangeRunner();
    }

    public bool IsRegistryUnlocked() =>
        _registry.ReadGammaRangeValue() == IcmUnlockedValue;

    public GammaRangeState GetState(DateTimeOffset? pendingUnlockUtc)
    {
        if (!IsRegistryUnlocked())
        {
            return GammaRangeState.Locked;
        }

        if (pendingUnlockUtc.HasValue && _bootTimeProvider.GetCurrentBootTimeUtc() < pendingUnlockUtc.Value)
        {
            return GammaRangeState.PendingRestart;
        }

        return GammaRangeState.Unlocked;
    }

    public Task<GammaRangeChangeResult> RequestUnlockAsync(AppStrings? strings = null, string? executablePath = null) =>
        RunElevationCommandAsync(UnlockArg, strings, executablePath);

    public Task<GammaRangeChangeResult> RequestLockAsync(AppStrings? strings = null, string? executablePath = null) =>
        RunElevationCommandAsync(LockArg, strings, executablePath);

    public static bool TryHandleElevatedCommand(string[] args, out int exitCode, IGammaRangeRegistry? registry = null)
    {
        exitCode = 0;
        if (args is null || args.Length == 0)
        {
            return false;
        }

        bool isUnlock = args.Any(a => string.Equals(a, UnlockArg, StringComparison.OrdinalIgnoreCase));
        bool isLock = args.Any(a => string.Equals(a, LockArg, StringComparison.OrdinalIgnoreCase));

        if (!isUnlock && !isLock)
        {
            return false;
        }

        if (isUnlock && isLock)
        {
            exitCode = 1;
            return true;
        }

        IGammaRangeRegistry targetRegistry = registry ?? new WindowsGammaRangeRegistry();
        try
        {
            if (isUnlock)
            {
                targetRegistry.WriteGammaRangeValue(IcmUnlockedValue);
            }
            else
            {
                targetRegistry.DeleteGammaRangeValue();
            }

            exitCode = 0;
        }
        catch (Exception)
        {
            exitCode = 1;
        }

        return true;
    }

    public static bool RequestSystemRestart()
    {
        try
        {
            string shutdownPath = Path.Combine(Environment.SystemDirectory, "shutdown.exe");
            var startInfo = new ProcessStartInfo
            {
                FileName = shutdownPath,
                Arguments = "/r /t 0",
                UseShellExecute = false,
                CreateNoWindow = true,
            };

            using Process? process = Process.Start(startInfo);
            if (process is null)
            {
                return false;
            }

            return process.WaitForExit(3000) && process.ExitCode == 0;
        }
        catch (Exception)
        {
            return false;
        }
    }

    private Task<GammaRangeChangeResult> RunElevationCommandAsync(
        string argument,
        AppStrings? strings,
        string? executablePath)
    {
        AppStrings localized = strings ?? new AppStrings(AppLanguage.English);
        string? path = string.IsNullOrWhiteSpace(executablePath)
            ? Environment.ProcessPath
            : executablePath;

        if (string.IsNullOrWhiteSpace(path))
        {
            return Task.FromResult(new GammaRangeChangeResult(GammaRangeChangeStatus.Failed, localized.AutostartPathError));
        }

        if (IsDotnetHost(path))
        {
            return Task.FromResult(new GammaRangeChangeResult(GammaRangeChangeStatus.Failed, localized.GammaRangeDotnetError));
        }

        return _elevatedRunner.RunElevatedAsync(path, argument, localized);
    }

    private static bool IsDotnetHost(string path) =>
        string.Equals(Path.GetFileName(path), "dotnet.exe", StringComparison.OrdinalIgnoreCase);
}
