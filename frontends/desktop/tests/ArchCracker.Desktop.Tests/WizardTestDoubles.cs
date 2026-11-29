// SPDX-License-Identifier: Apache-2.0
// Copyright (C) 2026 ArchCracker contributors

using ArchCracker.Desktop.Models;
using ArchCracker.Desktop.Native;
using ArchCracker.Desktop.Services;
using ArchCracker.Shared;

namespace ArchCracker.Desktop.Tests;

internal sealed class FakeKernelService : IKernelService
{
    public ArchiveInspectionResult Inspection { get; set; } = new(
        true,
        AcxStatusKind.Ok,
        AcxInspectionInfo.Create(),
        string.Empty);

    public JobStatusSnapshot Status { get; set; } = new(
        AcxRunStateKind.Idle, 0, 0, 0, 0, AcxStatusKind.Ok);

    public int StartCalls { get; private set; }
    public int PauseCalls { get; private set; }
    public int ResumeCalls { get; private set; }
    public int StopCalls { get; private set; }
    public bool ThrowOnStart { get; set; }
    public bool ThrowOnPause { get; set; }
    public bool ThrowOnResume { get; set; }
    public bool ThrowOnStop { get; set; }
    public int StopDelayMs { get; set; }
    public bool ThrowOnGetStats { get; set; }
    public AcxEstimateInfo EstimateResult { get; set; } = CreateEstimate();
    public StatsSnapshot StatsResult { get; set; } = new(
        1200, 8, 8, 10, 8, 8, 0, 2, 2, 0, 0, 6, 0, 0);
    public AcxAttackSpec LastSpec { get; private set; }
    public AcxAttackSpec LastEstimateSpec { get; private set; }

    private static AcxEstimateInfo CreateEstimate()
    {
        var info = AcxEstimateInfo.Create();
        info.FitsUsize = 1;
        info.TotalLow = 10_000;
        info.MeasuredRate = 10_000.0;
        info.EncodingVariants = 1;
        return info;
    }

    public string LibraryPath => "fake-acx.dll";
    public bool StatsAvailable { get; set; } = true;

    public KernelProbeResult Probe() => new(
        true, "ArchCracker", "test", 1, LibraryPath, AcxStatusKind.Ok, string.Empty,
        AcxLibraryIntegrity.NotPinned);

    public ArchiveInspectionResult Inspect(string path) => Inspection;

    public AcxJobHandle CreateHandle() => AcxJobHandle.CreateTestHandle();

    public void DestroyHandle(AcxJobHandle handle) => handle.Dispose();

    public JobStatusSnapshot GetStatus(AcxJobHandle handle) => Status;

    public AcxStatsInfo GetStats(AcxJobHandle handle)
    {
        if (ThrowOnGetStats) throw new InvalidOperationException("stats unavailable");
        var stats = StatsResult;
        var info = AcxStatsInfo.Create();
        info.ElapsedMs = stats.ElapsedMs;
        info.Tried = stats.Tried;
        info.CompletedThrough = stats.CompletedThrough;
        info.Total = stats.Total;
        info.EncodingAttempts = stats.EncodingAttempts;
        info.EncodingCandidates = stats.EncodingCandidates;
        info.EncodingVariantsSkipped = stats.EncodingVariantsSkipped;
        info.FastRejected = stats.FastRejected;
        info.ZipVerifier = stats.ZipVerifier;
        info.SevenZFirstBlock = stats.SevenZFirstBlock;
        info.Rar5CheckValue = stats.Rar5CheckValue;
        info.FullAttempted = stats.FullAttempted;
        info.ExternalAttempts = stats.ExternalAttempts;
        info.ExternalConfirmed = stats.ExternalConfirmed;
        return info;
    }

    public AcxStatusKind Start(AcxJobHandle handle, in AcxAttackSpec spec, in AcxCallbacks callbacks)
    {
        LastSpec = spec;
        StartCalls++;
        if (ThrowOnStart) throw new InvalidOperationException("start failed");
        Status = Status with { State = AcxRunStateKind.Running };
        return AcxStatusKind.Ok;
    }

    public AcxStatusKind Pause(AcxJobHandle handle)
    {
        PauseCalls++;
        if (ThrowOnPause) throw new InvalidOperationException("pause failed");
        Status = Status with { State = AcxRunStateKind.Paused };
        return AcxStatusKind.Ok;
    }

    public AcxStatusKind Resume(AcxJobHandle handle)
    {
        ResumeCalls++;
        Status = Status with { State = AcxRunStateKind.Running };
        return AcxStatusKind.Ok;
    }

    public AcxStatusKind Stop(AcxJobHandle handle)
    {
        StopCalls++;
        if (StopDelayMs > 0) Thread.Sleep(StopDelayMs);
        if (ThrowOnStop) throw new InvalidOperationException("stop failed");
        Status = Status with { State = AcxRunStateKind.Stopped };
        return AcxStatusKind.Ok;
    }

    public AcxEstimateInfo Estimate(in AcxAttackSpec spec)
    {
        LastEstimateSpec = spec;
        return EstimateResult;
    }
}

internal sealed class FakeCallbackProvider : INativeCallbackProvider
{
    public unsafe AcxCallbacks Callbacks { get; } = new()
    {
        StructSize = (uint)sizeof(AcxCallbacks),
        Version = 1,
    };
}

internal sealed class FakeFilePickerService : IFilePickerService
{
    public string? ArchiveResult { get; set; }
    public string? DictionaryResult { get; set; }

    public Task<string?> PickArchiveAsync() => Task.FromResult(ArchiveResult);

    public Task<string?> PickDictionaryAsync() => Task.FromResult(DictionaryResult);

    public string? CheckpointResult { get; set; }
    public string? ReportResult { get; set; }
    public string? DiagnosticsResult { get; set; }
    public string? SavedReportPath { get; private set; }
    public string? SavedDiagnosticsPath { get; private set; }

    public Task<string?> PickCheckpointAsync() => Task.FromResult(CheckpointResult);

    public Task<string?> SaveReportAsync(string suggestedName)
    {
        SavedReportPath = ReportResult;
        return Task.FromResult(ReportResult);
    }

    public Task<string?> SaveDiagnosticsAsync(string suggestedName)
    {
        SavedDiagnosticsPath = DiagnosticsResult;
        return Task.FromResult(DiagnosticsResult);
    }
}

internal sealed class FakeShellService : IShellService
{
    public string? CopiedText { get; private set; }
    public string? OpenedPath { get; private set; }

    public void OpenContainingFolder(string path) => OpenedPath = path;

    public bool Succeeds { get; set; } = true;

    public Task<bool> CopyToClipboardAsync(string text)
    {
        if (Succeeds) CopiedText = text;
        return Task.FromResult(Succeeds);
    }
}

internal sealed class FakeLocalizationService : ILocalizationService
{
    public string Language => "en";
    public IReadOnlyList<string> Languages => new[] { "en" };
    public string this[string key] => key;
    public event EventHandler? LanguageChanged;

    public void SetLanguage(string language) => LanguageChanged?.Invoke(this, EventArgs.Empty);
}

internal sealed class FakeThemeService : IThemeService
{
    public ThemeKind Current { get; private set; } = ThemeKind.Dark;
    public event EventHandler? ThemeChanged;

    public void Set(ThemeKind theme)
    {
        Current = theme;
        ThemeChanged?.Invoke(this, EventArgs.Empty);
    }
}

internal sealed class ImmediateUiDispatcher : IUiDispatcher
{
    public void Post(Action action) => action();
}
