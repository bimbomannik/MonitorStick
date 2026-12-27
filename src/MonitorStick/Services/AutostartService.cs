using System.IO;
using System.Security;
using Microsoft.Win32;
using MonitorStick.Core;

namespace MonitorStick.Services;

public sealed class AutostartService
{
    private const string RunKeyPath = @"Software\Microsoft\Windows\CurrentVersion\Run";
    private const string ValueName = "MonitorStick";

    public bool IsEnabled(string? expectedExecutablePath = null)
    {
        string? value;
        try
        {
            using var key = Registry.CurrentUser.OpenSubKey(RunKeyPath, writable: false);
            value = key?.GetValue(ValueName) as string;
        }
        catch (Exception ex) when (ex is SecurityException or UnauthorizedAccessException or IOException)
        {
            return false;
        }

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

    public void SetEnabled(bool enabled, string? executablePath = null, AppStrings? strings = null)
    {
        AppStrings localized = strings ?? new AppStrings(AppLanguage.English);

        using var key = Registry.CurrentUser.OpenSubKey(RunKeyPath, writable: true)
            ?? Registry.CurrentUser.CreateSubKey(RunKeyPath, writable: true);

        if (enabled)
        {
            string? path = string.IsNullOrWhiteSpace(executablePath)
                ? Environment.ProcessPath
                : executablePath;

            if (string.IsNullOrWhiteSpace(path))
            {
                throw new InvalidOperationException(localized.AutostartPathError);
            }

            if (IsDotnetHost(path))
            {
                throw new InvalidOperationException(localized.AutostartDotnetError);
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
