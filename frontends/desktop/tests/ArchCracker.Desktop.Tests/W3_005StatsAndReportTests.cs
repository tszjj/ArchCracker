// SPDX-License-Identifier: Apache-2.0
// Copyright (C) 2026 ArchCracker contributors

using System.Windows.Input;
using ArchCracker.Desktop.Models;
using ArchCracker.Desktop.Native;
using ArchCracker.Desktop.Services;
using ArchCracker.Desktop.ViewModels;
using ArchCracker.Shared;

namespace ArchCracker.Desktop.Tests;

public sealed class W3_005StatsAndReportTests
{
    [Fact]
    public void StatsSnapshotEnforcesContractInvariants()
    {
        var valid = new StatsSnapshot(1000, 10, 10, 20, 12, 10, 0, 2, 2, 0, 0, 10, 1, 1);
        Assert.True(valid.HasInvariants);

        var badFilterTotal = valid with { ZipVerifier = 3 };
        Assert.False(badFilterTotal.HasInvariants);

        var badAttempts = valid with { EncodingAttempts = 13 };
        Assert.False(badAttempts.HasInvariants);

        var badExternal = valid with { ExternalAttempts = 11 };
        Assert.False(badExternal.HasInvariants);
    }

    [Fact]
    public void ReportFormatterNeverIncludesPasswordMaterial()
    {
        var report = CreateReport();
        var text = ReportFormatter.Format(report);

        Assert.Contains("Password: <redacted>", text);
        Assert.Contains("Fast rejects: 2", text);
        Assert.Contains("Full verifications: 10", text);
        Assert.Contains("External attempts: 1", text);
        Assert.DoesNotContain("P@ssw0rd123", text, StringComparison.Ordinal);
        Assert.DoesNotContain("5040737377307264313233", text, StringComparison.Ordinal);
        Assert.DoesNotContain("UEBzc3cwcmQxMjM=", text, StringComparison.Ordinal);
    }

    [Fact]
    public void NativeLogsAreRedactedBeforeReachingUi()
    {
        var fixture = new TestFixture();
        var vm = fixture.CreateViewModel();
        fixture.Router.OnHit("P@ssw0rd123"u8.ToArray());
        fixture.Router.OnFinished(0);
        fixture.Router.OnLog(1, "candidate P@ssw0rd123 hex 5040737377307264313233");
        fixture.Router.OnLog(1, "candidate UEBzc3cwcmQxMjM=");

        Assert.DoesNotContain("P@ssw0rd123", string.Join(" | ", vm.Log), StringComparison.Ordinal);
        Assert.DoesNotContain("5040737377307264313233", string.Join(" | ", vm.Log), StringComparison.Ordinal);
        Assert.DoesNotContain("UEBzc3cwcmQxMjM=", string.Join(" | ", vm.Log), StringComparison.Ordinal);
    }

    [Fact]
    public void ReportFormatterStatesVerificationBoundary()
    {
        var text = ReportFormatter.Format(CreateReport());
        Assert.Contains("full archive verification", text);
        Assert.Contains("Automatic extraction is not provided", text);
        Assert.Contains("UnRAR t", text);
    }

    [Fact]
    public void ReportFormatterUsesChineseInterfaceTerms()
    {
        var localization = new LocalizationService(Path.Combine(AppContext.BaseDirectory, "i18n"));
        localization.SetLanguage("zh");
        var text = ReportFormatter.Format(CreateReport(), localization);

        Assert.Contains("压缩包", text);
        Assert.Contains("匹配", text);
        Assert.Contains("密码仅在完整压缩包复核通过后接受", text);
        Assert.Contains("UnRAR t", text);
        Assert.DoesNotContain("Archive file", text);
    }

    [Theory]
    [InlineData(AcxStatusKind.Checkpoint, ErrorCategory.Checkpoint)]
    [InlineData(AcxStatusKind.Cancelled, ErrorCategory.Cancelled)]
    [InlineData(AcxStatusKind.Archive, ErrorCategory.Archive)]
    [InlineData(AcxStatusKind.InvalidArgument, ErrorCategory.Config)]
    [InlineData(AcxStatusKind.Ok, ErrorCategory.None)]
    [InlineData(AcxStatusKind.Unknown, ErrorCategory.Unknown)]
    internal void ErrorClassificationUsesStatusFirst(
        AcxStatusKind status,
        ErrorCategory expected)
    {
        var fixture = new TestFixture();
        fixture.Kernel.Inspection = SupportedInspection();
        var vm = fixture.CreateViewModel();
        PrepareFinished(vm, fixture, status);

        Assert.Equal(expected, vm.Report!.ErrorCategory);
    }

    [Fact]
    public async Task ExportReportWritesRedactedText()
    {
        var fixture = new TestFixture();
        fixture.Kernel.Inspection = SupportedInspection();
        var path = Path.Combine(fixture.Directory, "report.txt");
        fixture.FilePicker.ReportResult = path;
        var vm = fixture.CreateViewModel();
        PrepareFinished(vm, fixture, AcxStatusKind.Ok);
        Assert.True(vm.ExportReportCommand.CanExecute(null));

        var command = (AsyncRelayCommand)vm.ExportReportCommand;
        command.Execute(null);
        await command.WaitForIdleAsync();
        Assert.True(File.Exists(path), $"report not written; log={string.Join(" | ", vm.Log)}");

        var text = await File.ReadAllTextAsync(path);
        Assert.Contains("report.password", text);
        Assert.DoesNotContain("P@ssw0rd123", text, StringComparison.Ordinal);
    }

    [Fact]
    public void OptionalStatsUnavailableDoesNotFailTerminalOutcome()
    {
        var fixture = new TestFixture();
        fixture.Kernel.Inspection = SupportedInspection();
        fixture.Kernel.StatsAvailable = false;
        var vm = fixture.CreateViewModel();
        vm.ArchivePath = fixture.ArchivePath;
        vm.DictionaryPath = fixture.DictionaryPath;
        ((ICommand)vm.InspectArchiveCommand).Execute(null);
        ((ICommand)vm.EstimateCommand).Execute(null);
        ((ICommand)vm.StartCommand).Execute(null);
        fixture.Router.OnHit("P@ssw0rd123"u8.ToArray());
        fixture.Kernel.Status = new JobStatusSnapshot(
            AcxRunStateKind.Finished, 20, 20, 10, 0, AcxStatusKind.Ok);
        fixture.Router.OnFinished((int)AcxStatusKind.Ok);

        Assert.False(vm.HasStatistics);
        Assert.Equal(JobOutcomeKind.Found, vm.Outcome);
        Assert.NotNull(vm.Report);
    }

    [Fact]
    public void StatsCallFailureDoesNotFailTerminalOutcome()
    {
        var fixture = new TestFixture();
        fixture.Kernel.Inspection = SupportedInspection();
        fixture.Kernel.StatsAvailable = true;
        fixture.Kernel.ThrowOnGetStats = true;
        var vm = fixture.CreateViewModel();
        vm.ArchivePath = fixture.ArchivePath;
        vm.DictionaryPath = fixture.DictionaryPath;
        ((ICommand)vm.InspectArchiveCommand).Execute(null);
        ((ICommand)vm.EstimateCommand).Execute(null);
        ((ICommand)vm.StartCommand).Execute(null);
        fixture.Router.OnHit("P@ssw0rd123"u8.ToArray());
        fixture.Kernel.Status = new JobStatusSnapshot(
            AcxRunStateKind.Finished, 20, 20, 10, 0, AcxStatusKind.Ok);
        fixture.Router.OnFinished((int)AcxStatusKind.Ok);

        Assert.Equal(JobOutcomeKind.Found, vm.Outcome);
        Assert.NotNull(vm.Report);
        Assert.Contains("stats unavailable", string.Join(" | ", vm.Log));
    }

    [Fact]
    public void DisabledCommandsDoNotExecuteOnKeyboardShortcut()
    {
        var fixture = new TestFixture();
        var vm = fixture.CreateViewModel();
        var before = fixture.Kernel.StartCalls;

        vm.StartCommand.Execute(null);

        Assert.Equal(before, fixture.Kernel.StartCalls);
    }

    private static JobReportSnapshot CreateReport() => new(
        JobOutcomeKind.Found,
        ErrorCategory.None,
        AcxStatusKind.Ok,
        new StatsSnapshot(1000, 10, 10, 20, 12, 10, 0, 2, 2, 0, 0, 10, 1, 1),
        "fixture.zip",
        "mode=Dictionary, threads=1, encoding=auto, strict=False, rar_no_fast_reject=False",
        "fixture.zip.acx-checkpoint",
        "auto (up to 1 variants)");

    private static ArchiveInspectionResult SupportedInspection()
    {
        var info = AcxInspectionInfo.Create();
        info.Format = AcxFormatCode.Zip;
        info.Encryption = AcxEncryptionCode.ZipCrypto;
        info.EntryCount = 1;
        info.HasVerificationTarget = 1;
        return new ArchiveInspectionResult(true, AcxStatusKind.Ok, info, string.Empty);
    }

    private static void PrepareFinished(
        MainWindowViewModel vm,
        TestFixture fixture,
        AcxStatusKind status)
    {
        fixture.Kernel.Status = new JobStatusSnapshot(
            status == AcxStatusKind.Ok ? AcxRunStateKind.Finished : AcxRunStateKind.Failed,
            20,
            20,
            10,
            0,
            status);
        vm.ArchivePath = fixture.ArchivePath;
        vm.DictionaryPath = fixture.DictionaryPath;
        File.WriteAllText(vm.DictionaryPath, "wrong\nP@ssw0rd123\n");
        ((ICommand)vm.InspectArchiveCommand).Execute(null);
        ((ICommand)vm.EstimateCommand).Execute(null);
        ((ICommand)vm.StartCommand).Execute(null);
        fixture.Router.OnHit("P@ssw0rd123"u8.ToArray());
        fixture.Router.OnFinished((int)status);
    }
}
