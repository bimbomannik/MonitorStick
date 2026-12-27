using MonitorStick.Core;
using MonitorStick.Services;

namespace MonitorStick.Tests;

public sealed class GammaRangeServiceTests
{
    private sealed class FakeRegistry : IGammaRangeRegistry
    {
        public int? Value { get; set; }
        public bool ThrowOnWrite { get; set; }

        public int? ReadGammaRangeValue() => Value;

        public void WriteGammaRangeValue(int value)
        {
            if (ThrowOnWrite)
            {
                throw new UnauthorizedAccessException("Access denied");
            }

            Value = value;
        }

        public void DeleteGammaRangeValue()
        {
            if (ThrowOnWrite)
            {
                throw new UnauthorizedAccessException("Access denied");
            }

            Value = null;
        }
    }

    private sealed class FakeBootTimeProvider(DateTimeOffset bootTimeUtc) : IBootTimeProvider
    {
        public DateTimeOffset BootTimeUtc { get; set; } = bootTimeUtc;
        public DateTimeOffset GetCurrentBootTimeUtc() => BootTimeUtc;
    }

    private sealed class FakeElevatedRunner(GammaRangeChangeResult result) : IElevatedRangeRunner
    {
        public string? LastExecutablePath { get; private set; }
        public string? LastArgument { get; private set; }

        public Task<GammaRangeChangeResult> RunElevatedAsync(string executablePath, string argument, AppStrings strings)
        {
            LastExecutablePath = executablePath;
            LastArgument = argument;
            return Task.FromResult(result);
        }
    }

    [Fact]
    public void GetState_WhenRegistryKeyMissingOrNot256_ReturnsLocked()
    {
        var registry = new FakeRegistry { Value = null };
        var boot = new FakeBootTimeProvider(new DateTimeOffset(2026, 12, 27, 10, 0, 0, TimeSpan.Zero));
        var service = new GammaRangeService(registry, boot);

        Assert.Equal(GammaRangeState.Locked, service.GetState(pendingUnlockUtc: null));

        registry.Value = 128;
        Assert.Equal(GammaRangeState.Locked, service.GetState(pendingUnlockUtc: null));
    }

    [Fact]
    public void GetState_WhenRegistry256AndBootTimePredatesUnlock_ReturnsPendingRestart()
    {
        var bootTime = new DateTimeOffset(2026, 12, 27, 10, 0, 0, TimeSpan.Zero);
        var unlockTime = bootTime.AddSeconds(30);
        var registry = new FakeRegistry { Value = GammaRangeService.IcmUnlockedValue };
        var boot = new FakeBootTimeProvider(bootTime);
        var service = new GammaRangeService(registry, boot);

        Assert.Equal(GammaRangeState.PendingRestart, service.GetState(unlockTime));
        Assert.Equal(GammaRangeState.PendingRestart, service.GetState(bootTime.AddHours(5)));
    }

    [Fact]
    public void GetState_WhenRegistry256AndAfterFastRebootOrPreExisting_ReturnsUnlocked()
    {
        var unlockTime = new DateTimeOffset(2026, 12, 27, 10, 0, 30, TimeSpan.Zero);
        var registry = new FakeRegistry { Value = GammaRangeService.IcmUnlockedValue };
        var boot = new FakeBootTimeProvider(unlockTime.AddSeconds(15));
        var service = new GammaRangeService(registry, boot);

        // Pre-existing key (e.g. from f.lux or manual regedit)
        Assert.Equal(GammaRangeState.Unlocked, service.GetState(pendingUnlockUtc: null));

        // Fast NVMe reboot right after unlocking (only 15s after unlockTime)
        Assert.Equal(GammaRangeState.Unlocked, service.GetState(unlockTime));
    }

    [Fact]
    public async Task RequestUnlockAsync_WhenRunningUnderDotnetHost_FailsWithLocalizedError()
    {
        var runner = new FakeElevatedRunner(new GammaRangeChangeResult(GammaRangeChangeStatus.Succeeded));
        var service = new GammaRangeService(new FakeRegistry(), new FakeBootTimeProvider(DateTimeOffset.UtcNow), runner);
        var strings = new AppStrings(AppLanguage.Czech);

        GammaRangeChangeResult result = await service.RequestUnlockAsync(strings, @"C:\Program Files\dotnet\dotnet.exe");

        Assert.Equal(GammaRangeChangeStatus.Failed, result.Status);
        Assert.Equal(strings.GammaRangeDotnetError, result.ErrorMessage);
        Assert.Null(runner.LastArgument);
    }

    [Fact]
    public async Task RequestUnlockAndLockAsync_InvokeElevatedRunnerWithExpectedArgs()
    {
        var runner = new FakeElevatedRunner(new GammaRangeChangeResult(GammaRangeChangeStatus.Succeeded));
        var service = new GammaRangeService(new FakeRegistry(), new FakeBootTimeProvider(DateTimeOffset.UtcNow), runner);

        var unlock = await service.RequestUnlockAsync(executablePath: @"C:\Apps\MonitorStick.exe");
        Assert.Equal(GammaRangeChangeStatus.Succeeded, unlock.Status);
        Assert.Equal(GammaRangeService.UnlockArg, runner.LastArgument);

        var lockResult = await service.RequestLockAsync(executablePath: @"C:\Apps\MonitorStick.exe");
        Assert.Equal(GammaRangeChangeStatus.Succeeded, lockResult.Status);
        Assert.Equal(GammaRangeService.LockArg, runner.LastArgument);
    }

    [Fact]
    public async Task RequestUnlockAsync_WhenUacCancelled_ReturnsCancelled()
    {
        var runner = new FakeElevatedRunner(new GammaRangeChangeResult(GammaRangeChangeStatus.Cancelled));
        var service = new GammaRangeService(new FakeRegistry(), new FakeBootTimeProvider(DateTimeOffset.UtcNow), runner);

        var result = await service.RequestUnlockAsync(executablePath: @"C:\Apps\MonitorStick.exe");

        Assert.Equal(GammaRangeChangeStatus.Cancelled, result.Status);
    }

    [Fact]
    public void TryHandleElevatedCommand_HandlesUnlockLockAndRegularArgs()
    {
        var registry = new FakeRegistry();

        Assert.False(GammaRangeService.TryHandleElevatedCommand([], out int exitCode, registry));
        Assert.Equal(0, exitCode);

        Assert.True(GammaRangeService.TryHandleElevatedCommand([GammaRangeService.UnlockArg], out exitCode, registry));
        Assert.Equal(0, exitCode);
        Assert.Equal(GammaRangeService.IcmUnlockedValue, registry.Value);

        Assert.True(GammaRangeService.TryHandleElevatedCommand([GammaRangeService.LockArg], out exitCode, registry));
        Assert.Equal(0, exitCode);
        Assert.Null(registry.Value);

        Assert.True(GammaRangeService.TryHandleElevatedCommand([GammaRangeService.UnlockArg, GammaRangeService.LockArg], out exitCode, registry));
        Assert.Equal(1, exitCode);
        Assert.Null(registry.Value);

        registry.ThrowOnWrite = true;
        Assert.True(GammaRangeService.TryHandleElevatedCommand([GammaRangeService.UnlockArg], out exitCode, registry));
        Assert.Equal(1, exitCode);
    }
}
