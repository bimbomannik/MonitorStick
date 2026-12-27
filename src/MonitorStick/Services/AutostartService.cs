using System.IO;
using Microsoft.Win32;

namespace MonitorStick.Services;

public sealed class AutostartService
{
    private const string RunKeyPath = @"Software\Microsoft\Windows\CurrentVersion\Run";
    private const string ValueName = "MonitorStick";

    public bool IsEnabled(string? expectedExecutablePath = null)
    {
        using var key = Registry.CurrentUser.OpenSubKey(RunKeyPath, writable: false);
        string? value = key?.GetValue(ValueName) as string;
        if (string.IsNullOrWhiteSpace(value))
        {
            return false;
        }

        string registeredPath = value.Trim().Trim('"');
        if (IsDotnetHost(registeredPath))
        {
            return false;
        }

        string? expected = string.IsNullOrWhiteSpace(expectedExecutablePath)
            ? Environment.ProcessPath
            : expectedExecutablePath;

        if (string.IsNullOrWhiteSpace(expected))
        {
            return File.Exists(registeredPath);
        }

        return string.Equals(registeredPath, expected.Trim().Trim('"'), StringComparison.OrdinalIgnoreCase);
    }

    public void SetEnabled(bool enabled, string? executablePath = null)
    {
        using var key = Registry.CurrentUser.OpenSubKey(RunKeyPath, writable: true)
            ?? Registry.CurrentUser.CreateSubKey(RunKeyPath, writable: true);

        if (enabled)
        {
            string? path = string.IsNullOrWhiteSpace(executablePath)
                ? Environment.ProcessPath
                : executablePath;

            if (string.IsNullOrWhiteSpace(path))
            {
                throw new InvalidOperationException("Nepodařilo se zjistit cestu ke spustitelnému souboru aplikace.");
            }

            if (IsDotnetHost(path))
            {
                throw new InvalidOperationException("Autostart lze zapnout jen ze spuštěného MonitorStick.exe (ne přes dotnet run).");
            }

            key.SetValue(ValueName, $"\"{path}\"");
        }
        else
        {
            key.DeleteValue(ValueName, throwOnMissingValue: false);
        }
    }

    private static bool IsDotnetHost(string path) =>
        string.Equals(Path.GetFileName(path), "dotnet.exe", StringComparison.OrdinalIgnoreCase);
}
