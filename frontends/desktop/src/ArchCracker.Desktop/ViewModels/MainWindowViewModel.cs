// SPDX-License-Identifier: Apache-2.0
// Copyright (C) 2026 ArchCracker contributors

using System.Collections.ObjectModel;
using System.Runtime.CompilerServices;
using System.Text;
using System.Windows.Input;
using ArchCracker.Desktop.Models;
using ArchCracker.Desktop.Native;
using ArchCracker.Desktop.Services;
using ArchCracker.Shared;

namespace ArchCracker.Desktop.ViewModels;

public sealed class MainWindowViewModel : ObservableObject, IDisposable
{
    private readonly IKernelService _kernel;
    private readonly ILocalizationService _localization;
    private readonly IThemeService _theme;
    private readonly NativeCallbackRouter _callbacks;
    private readonly INativeCallbackProvider _callbackProvider;
    private readonly IFilePickerService _filePicker;
    private readonly IShellService _shell;
    private readonly SidecarOptions _sidecar;

    private AcxJobHandle? _handle;
    private KernelProbeResult _probe = new(false, string.Empty, string.Empty, 0, string.Empty,
        AcxStatusKind.Internal, string.Empty, AcxLibraryIntegrity.NotPinned);
    private string _archivePath = string.Empty;
    private string _checkpointPath = string.Empty;
    private string _dictionaryPath = string.Empty;
    private ArchiveInspectionResult? _inspection;
    private string _setupError = string.Empty;
    private string _archiveInfo = string.Empty;
    private int _threads;
    private int _stageIndex;
    private AcxRunStateKind _runState = AcxRunStateKind.Idle;
    private JobOutcomeKind _outcome = JobOutcomeKind.Pending;
    private bool _terminalLocked;
    private string _progressText = string.Empty;
    private string _resultText = string.Empty;
    private string _checkpointResultText = string.Empty;
    private ProgressSnapshot? _progress;
    private byte[]? _passwordBytes;
    private string _statusText = string.Empty;

    private AttackModeKind _attackMode = AttackModeKind.Dictionary;
    private string _masksText = string.Empty;
    private string _charset = string.Empty;
    private uint _minLen = 1;
    private uint _maxLen = 4;
    private string _custom0 = string.Empty;
    private string _custom1 = string.Empty;
    private string _custom2 = string.Empty;
    private string _custom3 = string.Empty;
    private string _rulesText = string.Empty;
    private string _prefixMask = string.Empty;
    private string _suffixMask = string.Empty;
    private string _encoding = "auto";
    private bool _strict;
    private bool _rarNoFastReject;
    private bool _resume;

    private AcxEstimateInfo? _estimate;
    private string _estimateText = string.Empty;
    private bool _estimateWarning;
    private string _estimateWarningText = string.Empty;
    private bool _estimateAccepted;

    private StatsSnapshot? _stats;
    private JobReportSnapshot? _report;
    private AcxStatusKind _lastStatus = AcxStatusKind.Ok;
    private ErrorCategory _errorCategory = ErrorCategory.None;
    private string _statsText = string.Empty;
    private string _reportText = string.Empty;
    private double _lastStopLatencyMs;
    private bool _hasStopLatency;

    public MainWindowViewModel(
        IKernelService kernel,
        ILocalizationService localization,
        IThemeService theme,
        NativeCallbackRouter callbacks,
        INativeCallbackProvider callbackProvider,
        IFilePickerService filePicker,
        IShellService shell,
        SidecarOptions? sidecar = null)
    {
        _kernel = kernel;
        _localization = localization;
        _theme = theme;
        _callbacks = callbacks;
        _callbackProvider = callbackProvider;
        _filePicker = filePicker;
        _shell = shell;
        _sidecar = sidecar ?? new SidecarOptions(false);
        _threads = Math.Max(1, Math.Min(Environment.ProcessorCount, 8));

        _callbacks.Progress += OnProgress;
        _callbacks.HitBytes += OnHit;
        _callbacks.Log += OnLog;
        _callbacks.Finished += OnFinished;
        _localization.LanguageChanged += OnLocalizationChanged;
        _theme.ThemeChanged += OnThemeChanged;

        BrowseArchiveCommand = new AsyncRelayCommand(BrowseArchiveAsync);
        BrowseDictionaryCommand = new AsyncRelayCommand(BrowseDictionaryAsync);
        BrowseCheckpointCommand = new AsyncRelayCommand(BrowseCheckpointAsync);
        IgnoreCheckpointCommand = new RelayCommand(IgnoreCheckpoint);
        AddRuleCommand = new ParameterizedRelayCommand(AddRule);
        InspectArchiveCommand = new RelayCommand(InspectArchive, () => CanInspect);
        EstimateCommand = new RelayCommand(Estimate, () => CanEstimate);
        StartCommand = new RelayCommand(Start, () => CanStart);
        PauseCommand = new RelayCommand(Pause, () => CanPause);
        ResumeCommand = new RelayCommand(Resume, () => CanResume);
        StopCommand = new RelayCommand(Stop, () => CanStop);
        CopyPasswordCommand = new AsyncRelayCommand(CopyPasswordAsync, () => _passwordBytes is not null);
        OpenFolderCommand = new RelayCommand(OpenFolder, () => !string.IsNullOrWhiteSpace(_archivePath));
        ExportReportCommand = new AsyncRelayCommand(ExportReportAsync, () => _report is not null && IsResultStage);
        ExportDiagnosticsCommand = new AsyncRelayCommand(ExportDiagnosticsAsync);
        ResetCommand = new RelayCommand(Reset);
        RefreshCommand = new RelayCommand(Refresh);
        ToggleThemeCommand = new RelayCommand(ToggleTheme);
        ToggleLanguageCommand = new RelayCommand(ToggleLanguage);
        Refresh();
    }

    public ICommand BrowseArchiveCommand { get; }
    public ICommand BrowseDictionaryCommand { get; }
    public ICommand BrowseCheckpointCommand { get; }
    public ICommand IgnoreCheckpointCommand { get; }
    public ICommand AddRuleCommand { get; }
    public ICommand InspectArchiveCommand { get; }
    public ICommand EstimateCommand { get; }
    public ICommand StartCommand { get; }
    public ICommand PauseCommand { get; }
    public ICommand ResumeCommand { get; }
    public ICommand StopCommand { get; }
    public ICommand CopyPasswordCommand { get; }
    public ICommand OpenFolderCommand { get; }
    public ICommand ExportReportCommand { get; }
    public ICommand ExportDiagnosticsCommand { get; }
    public ICommand ResetCommand { get; }
    public ICommand RefreshCommand { get; }
    public ICommand ToggleThemeCommand { get; }
    public ICommand ToggleLanguageCommand { get; }

    public ObservableCollection<string> Log { get; } = new();

    public ILocalizationService LocalizationService => _localization;

    public string TitleText => _localization["app.title"];
    public string SubtitleText => _localization["app.subtitle"];
    public string ProductLabel => _localization["view.product"];
    public string VersionLabel => _localization["view.version"];
    public string AbiLibraryLabel => _localization["view.abi_library"];
    public string ProductText => _probe.Product;
    public string VersionText => _probe.Version;
    public string AbiText => _probe.AbiVersion.ToString();
    public string LibraryPathText => _kernel.LibraryPath;
    public string KernelStatusText => _localization[_probe.Available ? "kernel.available" : "kernel.unavailable"];
    public string ErrorText => _probe.Error;
    public bool HasError => !string.IsNullOrWhiteSpace(_probe.Error);
    public string IntegrityText => $"{_localization["kernel.library"]}: {_probe.Integrity}";
    public string SidecarText => $"{_localization["view.sidecar"]}：{_localization[_sidecar.Enabled ? "view.sidecar_on" : "view.sidecar_off"]}";
    public bool SidecarEnabled => _sidecar.Enabled;
    public string SidecarNoticeText => _localization["view.sidecar_notice"];
    public double LastStopLatencyMs => _lastStopLatencyMs;
    public bool HasStopLatency => _hasStopLatency;
    public string StopLatencyText => _hasStopLatency
        ? string.Format(_localization["view.stop_latency"], _lastStopLatencyMs.ToString("F1"))
        : string.Empty;

    public int StageIndex
    {
        get => _stageIndex;
        set
        {
            var next = Math.Clamp(value, 0, 2);
            if (_stageIndex == next) return;
            if (next == 0 && _stageIndex != 0 && _terminalLocked)
            {
                Reset();
                return;
            }
            SetField(ref _stageIndex, next);
            RaisePropertyChanged(nameof(IsRunStage));
            RaisePropertyChanged(nameof(IsResultStage));
            RaisePropertyChanged(nameof(CanOpenSetup));
        }
    }

    public string ArchivePath
    {
        get => _archivePath;
        set
        {
            if (SetField(ref _archivePath, value ?? string.Empty))
            {
                _checkpointPath = string.IsNullOrWhiteSpace(_archivePath)
                    ? string.Empty
                    : _archivePath + ".acx-checkpoint";
                _resume = false;
                _inspection = null;
                _archiveInfo = string.Empty;
                _setupError = string.Empty;
                InvalidateEstimate();
                RaisePropertyChanged(nameof(CheckpointPath));
                RaisePropertyChanged(nameof(ResumeCheckpoint));
                RaisePropertyChanged(nameof(ArchiveInfoText));
                RaisePropertyChanged(nameof(SetupErrorText));
                RaisePropertyChanged(nameof(HasSetupError));
                RefreshCommands();
            }
        }
    }

    public string DictionaryPath
    {
        get => _dictionaryPath;
        set
        {
            if (SetField(ref _dictionaryPath, value ?? string.Empty)) InvalidateEstimate();
        }
    }

    public string CheckpointPath
    {
        get => _checkpointPath;
        set
        {
            if (SetField(ref _checkpointPath, value ?? string.Empty))
            {
                _resume = false;
                RaisePropertyChanged(nameof(ResumeCheckpoint));
                RaisePropertyChanged(nameof(CanUseResume));
                InvalidateEstimate();
            }
        }
    }

    public AttackModeKind AttackMode
    {
        get => _attackMode;
        set
        {
            if (!SetField(ref _attackMode, value)) return;
            RaisePropertyChanged(nameof(AttackModeIndex));
            RaisePropertyChanged(nameof(IsDictionaryMode));
            RaisePropertyChanged(nameof(IsMaskMode));
            RaisePropertyChanged(nameof(IsBruteMode));
            RaisePropertyChanged(nameof(IsHybridMode));
            InvalidateEstimate();
            RefreshCommands();
        }
    }

    public int AttackModeIndex
    {
        get => (int)_attackMode;
        set => AttackMode = (AttackModeKind)Math.Clamp(value, 0, 3);
    }

    public string MasksText
    {
        get => _masksText;
        set { if (SetField(ref _masksText, value ?? string.Empty)) InvalidateEstimate(); }
    }

    public string Charset
    {
        get => _charset;
        set { if (SetField(ref _charset, value ?? string.Empty)) InvalidateEstimate(); }
    }

    public uint MinLen
    {
        get => _minLen;
        set { if (SetField(ref _minLen, value)) InvalidateEstimate(); }
    }

    public uint MaxLen
    {
        get => _maxLen;
        set { if (SetField(ref _maxLen, value)) InvalidateEstimate(); }
    }

    public string Custom0 { get => _custom0; set { if (SetField(ref _custom0, value ?? string.Empty)) InvalidateEstimate(); } }
    public string Custom1 { get => _custom1; set { if (SetField(ref _custom1, value ?? string.Empty)) InvalidateEstimate(); } }
    public string Custom2 { get => _custom2; set { if (SetField(ref _custom2, value ?? string.Empty)) InvalidateEstimate(); } }
    public string Custom3 { get => _custom3; set { if (SetField(ref _custom3, value ?? string.Empty)) InvalidateEstimate(); } }

    public string RulesText
    {
        get => _rulesText;
        set { if (SetField(ref _rulesText, value ?? string.Empty)) InvalidateEstimate(); }
    }

    public string PrefixMask { get => _prefixMask; set { if (SetField(ref _prefixMask, value ?? string.Empty)) InvalidateEstimate(); } }
    public string SuffixMask { get => _suffixMask; set { if (SetField(ref _suffixMask, value ?? string.Empty)) InvalidateEstimate(); } }

    public string Encoding
    {
        get => _encoding;
        set { if (SetField(ref _encoding, value ?? "auto")) InvalidateEstimate(); }
    }

    public bool Strict { get => _strict; set { if (SetField(ref _strict, value)) InvalidateEstimate(); } }
    public bool RarNoFastReject { get => _rarNoFastReject; set { if (SetField(ref _rarNoFastReject, value)) InvalidateEstimate(); } }

    public bool ResumeCheckpoint
    {
        get => _resume;
        set
        {
            if (!SetField(ref _resume, value && CanUseResume)) return;
            RaisePropertyChanged(nameof(HasCheckpointNotice));
            RaisePropertyChanged(nameof(CheckpointNoticeText));
        }
    }

    public bool CanUseResume => !string.IsNullOrWhiteSpace(_checkpointPath) && File.Exists(_checkpointPath);
    public bool HasCheckpointNotice => _resume && CanUseResume;
    public string CheckpointNoticeText => HasCheckpointNotice ? _localization["view.checkpoint_notice"] : string.Empty;

    public int Threads
    {
        get => _threads;
        set { if (SetField(ref _threads, Math.Max(1, Math.Min(value, Environment.ProcessorCount)))) InvalidateEstimate(); }
    }

    public int MaxThreads => Environment.ProcessorCount;
    public IReadOnlyList<int> ThreadOptions => Enumerable.Range(1, MaxThreads).ToArray();
    public IReadOnlyList<AttackModeKind> AttackModeOptions => Enum.GetValues<AttackModeKind>();
    public IReadOnlyList<string> EncodingOptions => new[] { "auto", "utf8", "gbk", "cp437", "oem" };

    public bool IsDictionaryMode => _attackMode is AttackModeKind.Dictionary or AttackModeKind.Hybrid;
    public bool IsMaskMode => _attackMode == AttackModeKind.Mask;
    public bool IsBruteMode => _attackMode == AttackModeKind.Brute;
    public bool IsHybridMode => _attackMode == AttackModeKind.Hybrid;
    public bool IsRunStage => _stageIndex == 1;
    public bool IsResultStage => _stageIndex == 2;
    public bool CanOpenSetup => _handle is null || _terminalLocked;
    public double ProgressPercent => _progress is null || _progress.Total == 0
        ? 0
        : Math.Clamp(100.0 * _progress.Tried / _progress.Total, 0, 100);
    public string ArchiveInfoText => _archiveInfo;
    public string SetupErrorText => _setupError;
    public bool HasSetupError => !string.IsNullOrWhiteSpace(_setupError);
    public string ValidationErrorText => ValidateAttackConfig(out var error) ? string.Empty : error;
    public string RunStateText =>
        $"{_localization["view.state"]}：{_localization[$"runstate.{_runState}".ToLowerInvariant()]}";
    public string ProgressText => _progressText;
    public string ResultText => _resultText;
    public string CheckpointText => _checkpointResultText;
    public string ResumeStatusText => _resume ? _localization["log.resume_started"] : string.Empty;
    public string PasswordText => _passwordBytes is null ? string.Empty : SafePasswordText(_passwordBytes);
    public string PasswordHex => _passwordBytes is null ? string.Empty : Convert.ToHexString(_passwordBytes);
    public bool HasPassword => _passwordBytes is not null;
    public AcxJobHandle? ActiveHandle => _handle;
    public JobOutcomeKind Outcome => _outcome;
    public AcxRunStateKind RunState => _runState;
    public bool HasStatistics => _kernel.StatsAvailable;
    public StatsSnapshot? Stats => _stats;
    public JobReportSnapshot? Report => _report;
    public string ErrorCategoryText => _localization[$"error.category.{_errorCategory}".ToLowerInvariant()];
    public string StatsText => _statsText;
    public string ReportText => _reportText;

    public bool HasEstimate => _estimate is not null;
    public AcxEstimateInfo? EstimateInfo => _estimate;
    public bool HasEstimateWarning => _estimateWarning;
    public string EstimateWarningText => _estimateWarningText;
    public string EstimateText => _estimateText;
    public bool EstimateAccepted { get => _estimateAccepted; set => SetField(ref _estimateAccepted, value); }

    public bool CanInspect => _probe.Available && !string.IsNullOrWhiteSpace(_archivePath) && _handle is null;
    public bool CanEstimate => _probe.Available && _handle is null && _inspection?.Success == true && ValidateAttackConfig(out _);
    public bool CanStart
    {
        get
        {
            if (!_probe.Available || _inspection?.Success != true || _handle is not null
                || _outcome != JobOutcomeKind.Pending || _threads is < 1 or > 256)
                return false;
            if (!ValidateAttackConfig(out _)) return false;
            if (_resume && !CanUseResume) return false;
            if (_estimate is not { } estimate || estimate.FitsUsize == 0) return false;
            return !_estimateWarning || _estimateAccepted;
        }
    }

    public bool CanPause => _runState == AcxRunStateKind.Running && _handle is not null;
    public bool CanResume => _runState == AcxRunStateKind.Paused && _handle is not null;
    public bool CanStop => _handle is not null && _runState is AcxRunStateKind.Running or AcxRunStateKind.Paused;

    public string SetupHeader => _localization["view.setup"];
    public string RunHeader => _localization["view.run"];
    public string ResultHeader => _localization["view.result"];
    public string ArchiveLabel => _localization["view.archive"];
    public string DictionaryLabel => _localization["view.dictionary"];
    public string CheckpointLabel => _localization["view.checkpoint"];
    public string ThreadsLabel => _localization["view.threads"];
    public string ModeLabel => _localization["view.mode"];
    public string ModeDictionaryLabel => _localization["view.mode.dictionary"];
    public string ModeMaskLabel => _localization["view.mode.mask"];
    public string ModeBruteLabel => _localization["view.mode.brute"];
    public string ModeHybridLabel => _localization["view.mode.hybrid"];
    public string DictionaryHintText => _localization["view.dictionary_hint"];
    public string DictionaryPlaceholder => _localization["view.dictionary_placeholder"];
    public string MasksLabel => _localization["view.masks"];
    public string MaskHintText => _localization["view.mask_hint"];
    public string MaskHelpLabel => _localization["view.mask_help"];
    public string BruteHintText => _localization["view.brute_hint"];
    public string HybridHintText => _localization["view.hybrid_hint"];
    public string RulesPlaceholder => _localization["view.rules_placeholder"];
    public string RuleIdentityLabel => _localization["view.rule.identity"];
    public string RuleLowerLabel => _localization["view.rule.lower"];
    public string RuleUpperLabel => _localization["view.rule.upper"];
    public string RuleCapitalizeLabel => _localization["view.rule.capitalize"];
    public string RuleReverseLabel => _localization["view.rule.reverse"];
    public string CharsetLabel => _localization["view.charset"];
    public string MinLenLabel => _localization["view.min_len"];
    public string MaxLenLabel => _localization["view.max_len"];
    public string CustomLabel => _localization["view.custom_sets"];
    public string RulesLabel => _localization["view.rules"];
    public string PrefixMaskLabel => _localization["view.prefix_mask"];
    public string SuffixMaskLabel => _localization["view.suffix_mask"];
    public string EncodingLabel => _localization["view.encoding"];
    public string StrictLabel => _localization["view.strict"];
    public string RarNoFastRejectLabel => _localization["view.rar_no_fast_reject"];
    public string ResumeLabel => _localization["view.resume_checkpoint"];
    public string AdvancedLabel => _localization["view.advanced"];
    public string EstimateLabel => _localization["view.estimate"];
    public string EstimateAckLabel => _localization["view.estimate_ack"];
    public string BrowseLabel => _localization["view.browse"];
    public string InspectLabel => _localization["view.inspect"];
    public string StartLabel => _localization["view.start"];
    public string PauseLabel => _localization["view.pause"];
    public string RunResumeLabel => _localization["view.resume"];
    public string StopLabel => _localization["view.stop"];
    public string CopyPasswordLabel => _localization["view.copy_password"];
    public string OpenFolderLabel => _localization["view.open_folder"];
    public string ResetLabel => _localization["view.reset"];
    public string ExportReportLabel => _localization["view.export_report"];
    public string ExportDiagnosticsLabel => _localization["view.export_diagnostics"];
    public string StatisticsLabel => _localization["view.statistics"];
    public string ReportLabel => _localization["view.report"];
    public string VerificationNote => _localization["view.verification_note"];
    public string RefreshLabel => _localization["view.refresh"];
    public string ThemeLabel =>
        $"{_localization["view.toggle_theme"]}（{_localization[$"theme.{_theme.Current}".ToLowerInvariant()]}）";
    public string LanguageLabel => _localization["view.toggle_language"];
    public string LogLabel => _localization["view.log"];
    public string RunInfoLabel => _localization["view.run_info"];
    public string ArchivePlaceholder => _localization["view.archive_placeholder"];
    public string CheckpointIgnoreLabel => _localization["view.checkpoint_ignore"];

    public void SetArchivePath(string path)
    {
        ArchivePath = path;
        InspectArchive();
    }

    public void Dispose()
    {
        if (_handle is not null && CanStop)
        {
            try { _kernel.Stop(_handle); } catch { /* disposal must not throw */ }
        }
        _handle?.Dispose();
        _handle = null;
        _callbacks.Progress -= OnProgress;
        _callbacks.HitBytes -= OnHit;
        _callbacks.Log -= OnLog;
        _callbacks.Finished -= OnFinished;
        _localization.LanguageChanged -= OnLocalizationChanged;
        _theme.ThemeChanged -= OnThemeChanged;
    }

    private async Task BrowseArchiveAsync()
    {
        var path = await _filePicker.PickArchiveAsync();
        if (!string.IsNullOrWhiteSpace(path)) SetArchivePath(path);
    }

    private async Task BrowseDictionaryAsync()
    {
        var path = await _filePicker.PickDictionaryAsync();
        if (!string.IsNullOrWhiteSpace(path)) DictionaryPath = path;
    }

    private async Task BrowseCheckpointAsync()
    {
        var path = await _filePicker.PickCheckpointAsync();
        if (!string.IsNullOrWhiteSpace(path)) CheckpointPath = path;
    }

    private void InspectArchive()
    {
        if (!CanInspect) return;
        var result = _kernel.Inspect(_archivePath);
        _inspection = result;
        if (!result.Success)
        {
            _setupError = $"{_localization[AcxStatusMap.Key(result.Status)]}: {result.Error}";
            _archiveInfo = string.Empty;
        }
        else if (result.Info.Format is not (AcxFormatCode.Zip or AcxFormatCode.SevenZ or AcxFormatCode.Rar4 or AcxFormatCode.Rar5))
        {
            _setupError = _localization["error.unsupported_format"];
            _archiveInfo = string.Empty;
            _inspection = result with { Success = false };
        }
        else if (result.Info.Encryption == AcxEncryptionCode.None || result.Info.HasVerificationTarget == 0)
        {
            _setupError = _localization["error.no_target"];
            _archiveInfo = string.Empty;
            _inspection = result with { Success = false };
        }
        else
        {
            _setupError = string.Empty;
            _archiveInfo = string.Format(
                _localization["view.archive_info"],
                result.Info.EntryCount,
                EncryptionName(result.Info.Encryption),
                result.Info.HeaderEncrypted != 0);
        }

        InvalidateEstimate();
        RaisePropertyChanged(nameof(ArchiveInfoText));
        RaisePropertyChanged(nameof(SetupErrorText));
        RaisePropertyChanged(nameof(HasSetupError));
        RefreshCommands();
    }

    private void Estimate()
    {
        if (!CanEstimate) return;
        try
        {
            using var spec = AttackSpecFactory.Create(BuildAttackConfig(forEstimate: true));
            var info = _kernel.Estimate(spec.Spec);
            _estimate = info;
            var keyspace = ((UInt128)info.TotalHigh << 64) | info.TotalLow;
            var warnings = new List<string>();
            if (info.FitsUsize == 0) warnings.Add(_localization["error.keyspace_too_large"]);
            if (info.EtaSec > 86_400) warnings.Add(_localization["error.eta_over_24h"]);
            if (info.WatermarkBytes > 128_000_000UL) warnings.Add(_localization["error.high_memory"]);
            if (_attackMode == AttackModeKind.Mask
                && SplitLines(_masksText).Any(mask => mask.Length > 16))
                warnings.Add(_localization["error.long_mask"]);

            _estimateWarning = warnings.Count > 0;
            _estimateWarningText = string.Join(" ", warnings);
            _estimateAccepted = false;
            var capacity = (ulong)(info.MeasuredRate * 86_400.0);
            _estimateText = string.Format(
                _localization["view.estimate_result"],
                keyspace,
                info.FitsUsize != 0 ? _localization["status.ok"] : _localization["status.unsupported"],
                info.EncodingVariants,
                FormatDuration(info.EtaSec),
                FormatRate(info.MeasuredRate),
                FormatBytes(info.EstimatedPeakBytes),
                FormatBytes(info.WatermarkBytes),
                capacity.ToString("N0"));
            Log.Add($"[ui] {_localization["log.estimated"]}");
        }
        catch (Exception ex)
        {
            _setupError = ex.Message;
            InvalidateEstimate();
        }

        RaisePropertyChanged(nameof(EstimateText));
        RaisePropertyChanged(nameof(HasEstimate));
        RaisePropertyChanged(nameof(EstimateWarningText));
        RaisePropertyChanged(nameof(HasEstimateWarning));
        RaisePropertyChanged(nameof(EstimateAccepted));
        RaisePropertyChanged(nameof(SetupErrorText));
        RaisePropertyChanged(nameof(HasSetupError));
        RefreshCommands();
    }

    private void Start()
    {
        if (!CanStart) return;
        try
        {
            _callbacks.Reset();
            _handle = _kernel.CreateHandle();
            using var spec = AttackSpecFactory.Create(BuildAttackConfig());
            _kernel.Start(_handle, spec.Spec, _callbackProvider.Callbacks);

            _outcome = JobOutcomeKind.Pending;
            _terminalLocked = false;
            _runState = AcxRunStateKind.Running;
            _progressText = string.Empty;
            _progress = null;
            _resultText = string.Empty;
            _checkpointResultText = string.Empty;
            _passwordBytes = null;
            _setupError = string.Empty;
            _stats = null;
            _report = null;
            _statsText = string.Empty;
            _reportText = string.Empty;
            _lastStopLatencyMs = 0;
            _hasStopLatency = false;
            _lastStatus = AcxStatusKind.Ok;
            _errorCategory = ErrorCategory.None;
            Log.Clear();
            Log.Add($"[ui] {_localization["log.started"]}");
            if (_resume) Log.Add($"[ui] {_localization["log.resume_started"]}");
            StageIndex = 1;
            RefreshCommands();
            RaiseAll();
        }
        catch (Exception ex)
        {
            CleanupJob();
            _setupError = ex.Message;
            StageIndex = 0;
            RaiseAll();
            RefreshCommands();
        }
    }

    private void Pause()
    {
        if (!CanPause || _handle is null) return;
        try
        {
            _kernel.Pause(_handle);
            _runState = AcxRunStateKind.Paused;
            Log.Add($"[ui] {_localization["log.paused"]}");
            RefreshCommands();
            RaisePropertyChanged(nameof(RunStateText));
        }
        catch (Exception ex) { ShowRuntimeError(ex); }
    }

    private void Resume()
    {
        if (!CanResume || _handle is null) return;
        try
        {
            _kernel.Resume(_handle);
            _runState = AcxRunStateKind.Running;
            Log.Add($"[ui] {_localization["log.resumed"]}");
            RefreshCommands();
            RaisePropertyChanged(nameof(RunStateText));
        }
        catch (Exception ex) { ShowRuntimeError(ex); }
    }

    private void Stop()
    {
        if (!CanStop || _handle is null) return;
        var started = System.Diagnostics.Stopwatch.StartNew();
        try
        {
            _kernel.Stop(_handle);
            started.Stop();
            _lastStopLatencyMs = started.Elapsed.TotalMilliseconds;
            _hasStopLatency = true;
            _runState = AcxRunStateKind.Stopped;
            Log.Add($"[ui] {_localization["log.stopped"]} ({_lastStopLatencyMs:F1} ms)");
            RaisePropertyChanged(nameof(StopLatencyText));
            RaisePropertyChanged(nameof(HasStopLatency));
            RefreshCommands();
            RaisePropertyChanged(nameof(RunStateText));
        }
        catch (Exception ex) { ShowRuntimeError(ex); }
    }

    private async Task CopyPasswordAsync()
    {
        if (_passwordBytes is null) return;
        if (await _shell.CopyToClipboardAsync(PasswordText))
            Log.Add($"[ui] {_localization["log.copied"]}");
        else
            Log.Add($"[ui] {_localization["log.copy_failed"]}");
    }

    private void IgnoreCheckpoint()
    {
        ResumeCheckpoint = false;
        _setupError = string.Empty;
        RaisePropertyChanged(nameof(SetupErrorText));
        RaisePropertyChanged(nameof(HasSetupError));
        RefreshCommands();
    }

    private void AddRule(object? parameter)
    {
        if (parameter is not string rule || string.IsNullOrWhiteSpace(rule)) return;
        var existing = SplitLines(_rulesText);
        if (!existing.Contains(rule, StringComparer.OrdinalIgnoreCase))
            RulesText = string.Join('\n', existing.Append(rule));
    }

    private void OpenFolder()
    {
        if (!string.IsNullOrWhiteSpace(_archivePath)) _shell.OpenContainingFolder(_archivePath);
    }

    private void Reset()
    {
        _callbacks.Reset();
        CleanupJob();
        _outcome = JobOutcomeKind.Pending;
        _terminalLocked = false;
        _runState = AcxRunStateKind.Idle;
        _progressText = string.Empty;
        _progress = null;
        _resultText = string.Empty;
        _checkpointResultText = string.Empty;
        _passwordBytes = null;
        _stats = null;
        _report = null;
        _statsText = string.Empty;
        _reportText = string.Empty;
        _lastStopLatencyMs = 0;
        _hasStopLatency = false;
        _lastStatus = AcxStatusKind.Ok;
        _errorCategory = ErrorCategory.None;
        StageIndex = 0;
        RefreshCommands();
        RaiseAll();
    }

    private void Refresh()
    {
        _probe = _kernel.Probe();
        if (_handle is not null && !_probe.Available) CleanupJob();
        RaiseAll();
        RefreshCommands();
    }

    private void ToggleTheme() =>
        _theme.Set(_theme.Current == ThemeKind.Dark ? ThemeKind.Light : ThemeKind.Dark);

    private void ToggleLanguage() =>
        _localization.SetLanguage(string.Equals(_localization.Language, "zh", StringComparison.Ordinal) ? "en" : "zh");

    private void OnProgress(ProgressSnapshot snapshot)
    {
        _progress = snapshot;
        _progressText = string.Format(
            _localization["view.progress"],
            snapshot.Tried,
            snapshot.Total,
            snapshot.Rate.ToString("F1"),
            snapshot.EtaSec);
        RaisePropertyChanged(nameof(ProgressText));
        RaisePropertyChanged(nameof(ProgressPercent));
        RefreshStats();
    }

    private void RefreshStats()
    {
        if (!_kernel.StatsAvailable || _handle is null) return;
        var handle = _handle;
        _ = Task.Run(() =>
        {
            try
            {
                var stats = StatsSnapshot.From(_kernel.GetStats(handle));
                _callbacks.Post(() =>
                {
                    if (_handle != handle) return;
                    _stats = stats;
                    _statsText = FormatStats(stats);
                    RaisePropertyChanged(nameof(Stats));
                    RaisePropertyChanged(nameof(StatsText));
                });
            }
            catch (Exception ex)
            {
                _callbacks.Post(() => Log.Add(LogRedactor.Redact($"[ui] {ex.Message}", _passwordBytes)));
            }
        });
    }

    private void OnHit(byte[] password)
    {
        _passwordBytes = password.ToArray();
        RaisePropertyChanged(nameof(PasswordText));
        RaisePropertyChanged(nameof(PasswordHex));
        RaisePropertyChanged(nameof(HasPassword));
        ((AsyncRelayCommand)CopyPasswordCommand).RaiseCanExecuteChanged();
    }

    private void OnLog(string message)
    {
        Log.Add(LogRedactor.Redact(message, _passwordBytes));
        while (Log.Count > 100) Log.RemoveAt(0);
    }

    private void OnFinished(int status)
    {
        if (_terminalLocked) return;
        var lastStatus = AcxStatusMap.FromCode(status);
        try
        {
            if (_handle is not null)
            {
                var snapshot = _kernel.GetStatus(_handle);
                _runState = snapshot.State;
                lastStatus = snapshot.LastStatus;
            }
        }
        catch (Exception ex)
        {
            lastStatus = AcxStatusKind.Internal;
            Log.Add(LogRedactor.Redact($"[ui] {ex.Message}", _passwordBytes));
        }

        if (_handle is not null && _kernel.StatsAvailable)
        {
            try
            {
                _stats = StatsSnapshot.From(_kernel.GetStats(_handle));
                _statsText = FormatStats(_stats);
            }
            catch (Exception ex)
            {
                Log.Add(LogRedactor.Redact($"[ui] {ex.Message}", _passwordBytes));
            }
        }

        _outcome = (lastStatus, _runState, _passwordBytes is not null) switch
        {
            (not AcxStatusKind.Ok, _, _) => JobOutcomeKind.Failed,
            (_, AcxRunStateKind.Finished, true) => JobOutcomeKind.Found,
            (_, AcxRunStateKind.Finished, false) => JobOutcomeKind.NotFound,
            (_, AcxRunStateKind.Stopped, _) => JobOutcomeKind.Stopped,
            (_, AcxRunStateKind.Failed, _) => JobOutcomeKind.Failed,
            _ => JobOutcomeKind.NotFound,
        };
        _resultText = lastStatus == AcxStatusKind.Checkpoint
            ? _localization["error.checkpoint_rejected"]
            : _localization[_outcome switch
            {
                JobOutcomeKind.Found => "result.found",
                JobOutcomeKind.NotFound => "result.not_found",
                JobOutcomeKind.Stopped => "result.stopped",
                _ => "result.failed",
            }];
        _checkpointResultText = string.IsNullOrWhiteSpace(_checkpointPath)
            ? string.Empty
            : File.Exists(_checkpointPath)
                ? $"{_localization["view.checkpoint"]}: {_checkpointPath}"
                : _localization["view.checkpoint_absent"];
        _lastStatus = lastStatus;
        _errorCategory = ClassifyError(lastStatus, _outcome);
        BuildReport();
        _terminalLocked = true;
        StageIndex = 2;
        RefreshCommands();
        RaiseAll();
    }

    private void ShowRuntimeError(Exception ex)
    {
        _terminalLocked = true;
        _outcome = JobOutcomeKind.Failed;
        _lastStatus = AcxStatusKind.Internal;
        _errorCategory = ErrorCategory.Engine;
        _resultText = LogRedactor.Redact(ex.Message, _passwordBytes);
        BuildReport();
        if (CanStop)
        {
            try { _kernel.Stop(_handle!); } catch { /* best effort */ }
        }
        CleanupJob();
        StageIndex = 2;
        RefreshCommands();
        RaiseAll();
    }

    private void CleanupJob()
    {
        if (_handle is not null)
        {
            _handle.Dispose();
            _handle = null;
        }
    }

    private void InvalidateEstimate()
    {
        _estimate = null;
        _estimateText = string.Empty;
        _estimateWarning = false;
        _estimateWarningText = string.Empty;
        _estimateAccepted = false;
    }

    private AttackConfig BuildAttackConfig(bool forEstimate = false)
    {
        return new AttackConfig
        {
            Mode = _attackMode,
            ArchivePath = _archivePath,
            DictionaryPath = _dictionaryPath,
            Masks = SplitLines(_masksText),
            Charset = _charset,
            MinLen = _minLen,
            MaxLen = _maxLen,
            CustomCharsets = new[] { _custom0, _custom1, _custom2, _custom3 },
            Rules = SplitLines(_rulesText),
            PrefixMask = _prefixMask,
            SuffixMask = _suffixMask,
            Threads = (uint)_threads,
            CheckpointPath = _checkpointPath,
            Resume = !forEstimate && _resume,
            Encoding = _encoding,
            Strict = _strict,
            RarNoFastReject = _rarNoFastReject,
        };
    }

    private bool ValidateAttackConfig(out string error)
    {
        try
        {
            AttackSpecFactory.Validate(BuildAttackConfig(forEstimate: true));
            error = string.Empty;
            return true;
        }
        catch (Exception ex)
        {
            error = ex.Message;
            return false;
        }
    }

    private static IReadOnlyList<string> SplitLines(string text) => text
        .Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries)
        .Select(line => line.Trim())
        .Where(line => line.Length > 0)
        .ToArray();

    private static string FormatDuration(ulong seconds)
    {
        if (seconds >= 86_400) return $"{seconds / 86_400.0:F1} d";
        if (seconds >= 3_600) return $"{seconds / 3_600.0:F1} h";
        if (seconds >= 60) return $"{seconds / 60.0:F1} min";
        return $"{seconds} s";
    }

    private static string FormatRate(double rate) => rate.ToString("F1");

    private static string FormatBytes(ulong bytes)
    {
        if (bytes >= 1UL << 30) return $"{bytes / (double)(1UL << 30):F1} GiB";
        if (bytes >= 1UL << 20) return $"{bytes / (double)(1UL << 20):F1} MiB";
        if (bytes >= 1UL << 10) return $"{bytes / (double)(1UL << 10):F1} KiB";
        return $"{bytes} B";
    }

    private void RefreshCommands()
    {
        ((RelayCommand)InspectArchiveCommand).RaiseCanExecuteChanged();
        ((RelayCommand)EstimateCommand).RaiseCanExecuteChanged();
        ((RelayCommand)StartCommand).RaiseCanExecuteChanged();
        ((RelayCommand)PauseCommand).RaiseCanExecuteChanged();
        ((RelayCommand)ResumeCommand).RaiseCanExecuteChanged();
        ((RelayCommand)StopCommand).RaiseCanExecuteChanged();
        ((AsyncRelayCommand)CopyPasswordCommand).RaiseCanExecuteChanged();
        ((RelayCommand)OpenFolderCommand).RaiseCanExecuteChanged();
        ((AsyncRelayCommand)ExportReportCommand).RaiseCanExecuteChanged();
        ((AsyncRelayCommand)ExportDiagnosticsCommand).RaiseCanExecuteChanged();
        ((RelayCommand)RefreshCommand).RaiseCanExecuteChanged();
    }

    private bool SetField<T>(ref T field, T value, [CallerMemberName] string? name = null)
    {
        if (EqualityComparer<T>.Default.Equals(field, value)) return false;
        field = value;
        RaisePropertyChanged(name);
        return true;
    }

    private static ErrorCategory ClassifyError(AcxStatusKind status, JobOutcomeKind outcome) =>
        status switch
        {
            AcxStatusKind.Checkpoint => ErrorCategory.Checkpoint,
            AcxStatusKind.Cancelled => ErrorCategory.Cancelled,
            AcxStatusKind.Archive or AcxStatusKind.MissingVolume or AcxStatusKind.Unsupported =>
                ErrorCategory.Archive,
            AcxStatusKind.InvalidArgument => ErrorCategory.Config,
            AcxStatusKind.Io or AcxStatusKind.Internal or AcxStatusKind.Panic => ErrorCategory.Engine,
            AcxStatusKind.Unknown => ErrorCategory.Unknown,
            _ => outcome == JobOutcomeKind.Stopped ? ErrorCategory.Stopped : ErrorCategory.None,
        };

    private string FormatStats(StatsSnapshot stats) => string.Format(
        _localization["view.stats"],
        stats.ElapsedMs,
        stats.Tried,
        stats.Total,
        stats.CompletedThrough,
        stats.EncodingAttempts,
        stats.EncodingCandidates,
        stats.EncodingVariantsSkipped,
        stats.FastRejected,
        stats.ZipVerifier,
        stats.SevenZFirstBlock,
        stats.Rar5CheckValue,
        stats.FullAttempted,
        stats.ExternalAttempts,
        stats.ExternalConfirmed);

    private void BuildReport()
    {
        var stats = _stats ?? new StatsSnapshot(0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0);
        var checkpoint = string.IsNullOrWhiteSpace(_checkpointPath)
            ? _localization["view.checkpoint_absent"]
            : File.Exists(_checkpointPath)
                ? Path.GetFileName(_checkpointPath)
                : _localization["view.checkpoint_absent"];
        _report = new JobReportSnapshot(
            _outcome,
            _errorCategory,
            _lastStatus,
            stats,
            Path.GetFileName(_archivePath),
            $"mode={_attackMode}, threads={_threads}, encoding={_encoding}, strict={_strict}, rar_no_fast_reject={_rarNoFastReject}",
            checkpoint,
            $"{_encoding} (up to {_estimate?.EncodingVariants ?? 1} variants)");
        _reportText = ReportFormatter.Format(_report, _localization);
        RaisePropertyChanged(nameof(Report));
        RaisePropertyChanged(nameof(ReportText));
        RaisePropertyChanged(nameof(ErrorCategoryText));
    }

    private DiagnosticSnapshot BuildDiagnostic()
    {
        var format = _inspection?.Info.Format.ToString() ?? "unknown";
        var trailing = Log.TakeLast(20).ToArray();
        return new DiagnosticSnapshot(
            _probe.Product,
            _probe.Version,
            _probe.AbiVersion,
            _probe.Integrity.ToString(),
            _sidecar.Enabled,
            _lastStatus,
            _errorCategory,
            format,
            _attackMode.ToString(),
            _stats?.Tried ?? _progress?.Tried ?? 0,
            _stats?.Total ?? _progress?.Total ?? 0,
            string.IsNullOrWhiteSpace(_checkpointPath)
                ? _localization["view.checkpoint_absent"]
                : File.Exists(_checkpointPath) ? "present" : "absent",
            trailing);
    }

    private async Task ExportDiagnosticsAsync()
    {
        try
        {
            var path = await _filePicker.SaveDiagnosticsAsync("archcracker-diagnostics.txt");
            if (string.IsNullOrWhiteSpace(path)) return;
            var text = DiagnosticFormatter.Format(BuildDiagnostic(), _passwordBytes);
            await File.WriteAllTextAsync(path, LogRedactor.Redact(text, _passwordBytes));
            Log.Add(_localization["log.diagnostics_exported"]);
        }
        catch (Exception ex)
        {
            Log.Add($"{_localization["log.diagnostics_failed"]} {LogRedactor.Redact(ex.Message, _passwordBytes)}");
        }
    }

    private async Task ExportReportAsync()
    {
        if (_report is null) return;
        try
        {
            var suggested = string.IsNullOrWhiteSpace(_archivePath)
                ? "archcracker-report.txt"
                : $"{Path.GetFileNameWithoutExtension(_archivePath)}-report.txt";
            var path = await _filePicker.SaveReportAsync(suggested);
            if (string.IsNullOrWhiteSpace(path)) return;
            await File.WriteAllTextAsync(path, ReportFormatter.Format(_report, _localization));
            Log.Add($"[ui] {_localization["log.report_exported"]}");
        }
        catch (Exception ex)
        {
            Log.Add(LogRedactor.Redact($"[ui] {_localization["log.report_failed"]} {ex.Message}", _passwordBytes));
        }
    }

    private string EncryptionName(uint code) => code switch
    {
        AcxEncryptionCode.ZipCrypto => "ZipCrypto",
        AcxEncryptionCode.Aes => "AES",
        AcxEncryptionCode.Rar => "RAR",
        _ => _localization["encryption.unknown"],
    };

    private static string SafePasswordText(byte[] bytes)
    {
        try
        {
            return new UTF8Encoding(false, true).GetString(bytes);
        }
        catch (DecoderFallbackException)
        {
            return Convert.ToHexString(bytes);
        }
    }

    private void OnLocalizationChanged(object? sender, EventArgs e)
    {
        if (_inspection is not null) InspectArchive();
        RaiseAll();
    }

    private void OnThemeChanged(object? sender, EventArgs e) => RaisePropertyChanged(nameof(ThemeLabel));

    private void RaiseAll()
    {
        foreach (var name in new[]
                 {
                     nameof(TitleText), nameof(SubtitleText), nameof(ProductLabel), nameof(VersionLabel),
                     nameof(AbiLibraryLabel), nameof(ProductText), nameof(VersionText),
                     nameof(AbiText), nameof(LibraryPathText), nameof(KernelStatusText), nameof(ErrorText),
                     nameof(HasError), nameof(IntegrityText), nameof(SidecarText), nameof(SidecarEnabled),
                     nameof(SidecarNoticeText), nameof(StopLatencyText), nameof(HasStopLatency), nameof(StageIndex),
                     nameof(ArchivePath), nameof(DictionaryPath), nameof(CheckpointPath), nameof(Threads),
                     nameof(MaxThreads), nameof(ThreadOptions), nameof(AttackMode), nameof(AttackModeIndex), nameof(AttackModeOptions),
                     nameof(MasksText), nameof(Charset), nameof(MinLen), nameof(MaxLen),
                     nameof(Custom0), nameof(Custom1), nameof(Custom2), nameof(Custom3),
                     nameof(RulesText), nameof(PrefixMask), nameof(SuffixMask), nameof(Encoding),
                     nameof(EncodingOptions), nameof(Strict), nameof(RarNoFastReject), nameof(ResumeCheckpoint),
                     nameof(CanUseResume), nameof(IsDictionaryMode), nameof(IsMaskMode), nameof(IsBruteMode),
                     nameof(IsHybridMode), nameof(IsRunStage), nameof(IsResultStage), nameof(CanOpenSetup),
                     nameof(ArchiveInfoText), nameof(SetupErrorText), nameof(HasSetupError),
                     nameof(HasEstimate), nameof(EstimateInfo), nameof(EstimateText), nameof(HasEstimateWarning),
                     nameof(EstimateWarningText), nameof(EstimateAccepted),
                     nameof(RunStateText), nameof(ProgressText), nameof(ProgressPercent), nameof(ResultText),
                     nameof(CheckpointText), nameof(ResumeStatusText), nameof(PasswordText), nameof(PasswordHex), nameof(HasPassword), nameof(ActiveHandle),
                     nameof(HasStatistics), nameof(Stats), nameof(StatsText), nameof(Report), nameof(ReportText), nameof(ErrorCategoryText),
                     nameof(Outcome), nameof(RunState), nameof(CanInspect), nameof(CanEstimate), nameof(CanStart),
                     nameof(SetupHeader), nameof(RunHeader), nameof(ResultHeader), nameof(ArchiveLabel),
                     nameof(DictionaryLabel), nameof(CheckpointLabel), nameof(ThreadsLabel), nameof(ModeLabel),
                     nameof(ModeDictionaryLabel), nameof(ModeMaskLabel), nameof(ModeBruteLabel), nameof(ModeHybridLabel),
                     nameof(DictionaryHintText), nameof(DictionaryPlaceholder), nameof(MasksLabel), nameof(MaskHintText),
                     nameof(MaskHelpLabel), nameof(BruteHintText), nameof(HybridHintText), nameof(RulesPlaceholder),
                     nameof(RuleIdentityLabel), nameof(RuleLowerLabel), nameof(RuleUpperLabel), nameof(RuleCapitalizeLabel),
                     nameof(RuleReverseLabel), nameof(CharsetLabel), nameof(MinLenLabel), nameof(MaxLenLabel),
                     nameof(CustomLabel), nameof(RulesLabel), nameof(PrefixMaskLabel), nameof(SuffixMaskLabel),
                     nameof(HasCheckpointNotice), nameof(CheckpointNoticeText),
                     nameof(EncodingLabel), nameof(StrictLabel), nameof(RarNoFastRejectLabel),
                     nameof(ResumeLabel), nameof(AdvancedLabel), nameof(EstimateLabel), nameof(EstimateAckLabel),
                     nameof(BrowseLabel), nameof(InspectLabel), nameof(StartLabel), nameof(PauseLabel),
                     nameof(RunResumeLabel), nameof(StopLabel), nameof(CopyPasswordLabel),
                     nameof(OpenFolderLabel), nameof(ExportReportLabel), nameof(ExportDiagnosticsLabel), nameof(StatisticsLabel), nameof(ReportLabel),
                     nameof(VerificationNote), nameof(ResetLabel), nameof(RefreshLabel), nameof(ThemeLabel),
                     nameof(LanguageLabel), nameof(LogLabel), nameof(RunInfoLabel), nameof(ArchivePlaceholder),
                     nameof(CheckpointIgnoreLabel),
                 })
        {
            RaisePropertyChanged(name);
        }
    }
}
