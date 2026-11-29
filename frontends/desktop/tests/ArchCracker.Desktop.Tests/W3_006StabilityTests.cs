// SPDX-License-Identifier: Apache-2.0
// Copyright (C) 2026 ArchCracker contributors

using System.Diagnostics;
using System.Windows.Input;
using ArchCracker.Desktop.Models;
using ArchCracker.Desktop.Native;
using ArchCracker.Desktop.Services;
using ArchCracker.Desktop.ViewModels;
using ArchCracker.Shared;

namespace ArchCracker.Desktop.Tests;

public sealed class W3_006StabilityTests
{
    [Theory]
    [InlineData(null, false)]
    [InlineData("false", false)]
    [InlineData("true", true)]
    [InlineData("TRUE", true)]
    [InlineData("invalid", false)]
    public void SidecarOptionDefaultsOffAndParsesExplicitValue(string? value, bool expected)
    {
        if (value is null) Environment.SetEnvironmentVariable("ACX_DESKTOP_SIDECAR", null);
        else Environment.SetEnvironmentVariable("ACX_DESKTOP_SIDECAR", value);
        try
        {
            Assert.Equal(expected, SidecarOptions.Load().Enabled);
        }
        finally
        {
            Environment.SetEnvironmentVariable("ACX_DESKTOP_SIDECAR", null);
        }
    }

    [Fact]
    public void SidecarConfigurationNeverStartsAProcess()
    {
        var options = new SidecarOptions(true);
        var source = File.ReadAllText(Path.Combine(
            AppContext.BaseDirectory,
            "..", "..", "..", "..", "..", "..", "src", "ArchCracker.Desktop", "Models", "SidecarOptions.cs"));

        Assert.True(options.Enabled);
        Assert.DoesNotContain("Process.Start", source, StringComparison.Ordinal);
        Assert.DoesNotContain("ProcessStartInfo", source, StringComparison.Ordinal);
    }

    [Fact]
    public void DiagnosticFormatterNeverIncludesPasswordMaterial()
    {
        var diagnostic = CreateDiagnostic();
        var text = DiagnosticFormatter.Format(diagnostic, "P@ssw0rd123"u8.ToArray());

        Assert.Contains("ABI: 1", text);
        Assert.Contains("Sidecar configured: True", text);
        Assert.Contains("Status: 0 (Ok)", text);
        Assert.Contains("no process is started", text);
        Assert.DoesNotContain("P@ssw0rd123", text, StringComparison.Ordinal);
        Assert.DoesNotContain("5040737377307264313233", text, StringComparison.Ordinal);
        Assert.DoesNotContain("UEBzc3cwcmQxMjM=", text, StringComparison.Ordinal);
    }

    [Fact]
    public async Task ExportDiagnosticsWritesRedactedText()
    {
        var fixture = new TestFixture();
        fixture.FilePicker.DiagnosticsResult = Path.Combine(fixture.Directory, "diagnostics.txt");
        var vm = fixture.CreateViewModel();
        fixture.Router.OnHit("P@ssw0rd123"u8.ToArray());
        fixture.Router.OnLog(1, "candidate P@ssw0rd123 hex 5040737377307264313233");
        fixture.Router.OnLog(1, "candidate UEBzc3cwcmQxMjM=");

        var command = (AsyncRelayCommand)vm.ExportDiagnosticsCommand;
        command.Execute(null);
        await command.WaitForIdleAsync();

        Assert.True(File.Exists(fixture.FilePicker.DiagnosticsResult!));
        var text = await File.ReadAllTextAsync(fixture.FilePicker.DiagnosticsResult!);
        Assert.DoesNotContain("P@ssw0rd123", text, StringComparison.Ordinal);
        Assert.DoesNotContain("5040737377307264313233", text, StringComparison.Ordinal);
        Assert.DoesNotContain("UEBzc3cwcmQxMjM=", text, StringComparison.Ordinal);
    }

    [Fact]
    public void StopLatencyIsObservedWithinBudget()
    {
        var fixture = new TestFixture();
        fixture.Kernel.Inspection = SupportedInspection();
        fixture.Kernel.StopDelayMs = 25;
        var vm = fixture.CreateViewModel();
        vm.ArchivePath = fixture.ArchivePath;
        vm.DictionaryPath = fixture.DictionaryPath;
        ((ICommand)vm.InspectArchiveCommand).Execute(null);
        ((ICommand)vm.EstimateCommand).Execute(null);
        ((ICommand)vm.StartCommand).Execute(null);

        var stopwatch = Stopwatch.StartNew();
        ((ICommand)vm.StopCommand).Execute(null);
        stopwatch.Stop();

        Assert.Equal(AcxRunStateKind.Stopped, vm.RunState);
        Assert.True(vm.HasStopLatency);
        Assert.True(vm.LastStopLatencyMs <= 200, $"stop latency {vm.LastStopLatencyMs} ms");
        Assert.True(stopwatch.Elapsed.TotalMilliseconds <= 200);
        Assert.Contains("log.stopped", string.Join(" | ", vm.Log));
    }

    private static ArchiveInspectionResult SupportedInspection()
    {
        var info = AcxInspectionInfo.Create();
        info.Format = AcxFormatCode.Zip;
        info.Encryption = AcxEncryptionCode.ZipCrypto;
        info.EntryCount = 1;
        info.HasVerificationTarget = 1;
        return new ArchiveInspectionResult(true, AcxStatusKind.Ok, info, string.Empty);
    }

    private static DiagnosticSnapshot CreateDiagnostic() => new(
        "ArchCracker",
        "test",
        1,
        "NotPinned",
        true,
        AcxStatusKind.Ok,
        ErrorCategory.None,
        "Zip",
        "Dictionary",
        1,
        2,
        "absent",
        new[]
        {
            "[1] password P@ssw0rd123",
            "[1] hex 5040737377307264313233",
            "[1] base64 UEBzc3cwcmQxMjM=",
        });
}
