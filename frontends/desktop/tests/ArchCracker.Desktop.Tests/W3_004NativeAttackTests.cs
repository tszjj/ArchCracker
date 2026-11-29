// SPDX-License-Identifier: Apache-2.0
// Copyright (C) 2026 ArchCracker contributors

using System.Diagnostics;
using System.Windows.Input;
using ArchCracker.Desktop.Models;
using ArchCracker.Desktop.Native;
using ArchCracker.Desktop.Services;
using ArchCracker.Desktop.ViewModels;
using ArchCracker.Shared;
using ArchCracker.Shared.Testing;

namespace ArchCracker.Desktop.Tests;

public sealed class W3_004NativeAttackTests
{
    private const string Password = "ok";

    [Fact]
    public void DictionaryModeMatchesCli()
    {
        var root = CreateTempDirectory();
        try
        {
            var archive = CreateZip(root, "dict.zip");
            var dictionary = Write(root, "dict.txt", "wrong\nok\n");
            AssertWizardAndCli(
                archive,
                vm => { vm.AttackMode = AttackModeKind.Dictionary; vm.DictionaryPath = dictionary; },
                new[] { "-d", dictionary });
        }
        finally { Cleanup(root); }
    }

    [Fact]
    public void MaskModeMatchesCli()
    {
        var root = CreateTempDirectory();
        try
        {
            var archive = CreateZip(root, "mask.zip");
            AssertWizardAndCli(
                archive,
                vm => { vm.AttackMode = AttackModeKind.Mask; vm.MasksText = "?l?l"; },
                new[] { "--mask", "?l?l" });
        }
        finally { Cleanup(root); }
    }

    [Fact]
    public void BruteModeMatchesCli()
    {
        var root = CreateTempDirectory();
        try
        {
            var archive = CreateZip(root, "brute.zip");
            AssertWizardAndCli(
                archive,
                vm =>
                {
                    vm.AttackMode = AttackModeKind.Brute;
                    vm.Charset = "?l";
                    vm.MinLen = 2;
                    vm.MaxLen = 2;
                },
                new[] { "--brute", "?l", "--min-len", "2", "--max-len", "2" });
        }
        finally { Cleanup(root); }
    }

    [Fact]
    public void HybridModeMatchesCli()
    {
        var root = CreateTempDirectory();
        try
        {
            var archive = CreateZip(root, "hybrid.zip");
            var dictionary = Write(root, "hybrid.txt", "o\n");
            AssertWizardAndCli(
                archive,
                vm =>
                {
                    vm.AttackMode = AttackModeKind.Hybrid;
                    vm.DictionaryPath = dictionary;
                    vm.RulesText = "append:k\nidentity";
                },
                new[] { "-m", "hybrid", "-d", dictionary, "--rule", "append:k", "--rule", "identity" });
        }
        finally { Cleanup(root); }
    }

    [Fact]
    public void DictionaryModeReportsNotFound()
    {
        var root = CreateTempDirectory();
        try
        {
            var archive = CreateZip(root, "dict-miss.zip");
            var dictionary = Write(root, "dict-miss.txt", "wrong\nnope\n");
            AssertWizardAndCli(
                archive,
                vm => { vm.AttackMode = AttackModeKind.Dictionary; vm.DictionaryPath = dictionary; },
                new[] { "-d", dictionary },
                JobOutcomeKind.NotFound,
                1,
                false);
        }
        finally { Cleanup(root); }
    }

    [Fact]
    public void MaskModeReportsNotFound()
    {
        var root = CreateTempDirectory();
        try
        {
            var archive = CreateZip(root, "mask-miss.zip");
            AssertWizardAndCli(
                archive,
                vm => { vm.AttackMode = AttackModeKind.Mask; vm.MasksText = "?u?u"; },
                new[] { "--mask", "?u?u" },
                JobOutcomeKind.NotFound,
                1,
                false);
        }
        finally { Cleanup(root); }
    }

    [Fact]
    public void BruteModeReportsNotFound()
    {
        var root = CreateTempDirectory();
        try
        {
            var archive = CreateZip(root, "brute-miss.zip");
            AssertWizardAndCli(
                archive,
                vm =>
                {
                    vm.AttackMode = AttackModeKind.Brute;
                    vm.Charset = "?d";
                    vm.MinLen = 1;
                    vm.MaxLen = 2;
                },
                new[] { "--brute", "?d", "--min-len", "1", "--max-len", "2" },
                JobOutcomeKind.NotFound,
                1,
                false);
        }
        finally { Cleanup(root); }
    }

    [Fact]
    public void HybridModeReportsNotFound()
    {
        var root = CreateTempDirectory();
        try
        {
            var archive = CreateZip(root, "hybrid-miss.zip");
            var dictionary = Write(root, "hybrid-miss.txt", "x\n");
            AssertWizardAndCli(
                archive,
                vm =>
                {
                    vm.AttackMode = AttackModeKind.Hybrid;
                    vm.DictionaryPath = dictionary;
                    vm.RulesText = "append:q";
                },
                new[] { "-m", "hybrid", "-d", dictionary, "--rule", "append:q" },
                JobOutcomeKind.NotFound,
                1,
                false);
        }
        finally { Cleanup(root); }
    }

    [Fact]
    public void EstimateMatchesCliKeyspace()
    {
        var root = CreateTempDirectory();
        try
        {
            var archive = CreateZip(root, "estimate.zip");
            var wizard = CreateWizard();
            try
            {
                var vm = wizard.ViewModel;
                vm.ArchivePath = archive;
                vm.AttackMode = AttackModeKind.Mask;
                vm.MasksText = "?d?d";
                ((ICommand)vm.InspectArchiveCommand).Execute(null);
                ((ICommand)vm.EstimateCommand).Execute(null);
                var estimate = vm.EstimateInfo;
                Assert.True(estimate is not null, "estimate must be available");
                var cli = RunCli(archive, new[] { "--estimate", "--mask", "?d?d" });
                Assert.Equal(0, cli.ExitCode);
                Assert.Contains("Keyspace: 100", cli.StandardOutput);
                Assert.True(vm.HasEstimate);
            }
            finally { wizard.Dispose(); }
        }
        finally { Cleanup(root); }
    }

    [Fact]
    public void StoppedJobCanResumeToHit()
    {
        var root = CreateTempDirectory();
        try
        {
            var archive = CreateZip(root, "resume.zip", "okay");
            var wizard = CreateWizard();
            try
            {
                var vm = wizard.ViewModel;
                vm.ArchivePath = archive;
                vm.CheckpointPath = Path.Combine(root, "resume.acx-checkpoint");
                vm.AttackMode = AttackModeKind.Mask;
                vm.MasksText = "?l?l?l?l";
                ((ICommand)vm.InspectArchiveCommand).Execute(null);
                ((ICommand)vm.EstimateCommand).Execute(null);
                ((ICommand)vm.StartCommand).Execute(null);
                Assert.Equal(AcxRunStateKind.Running, WaitForRunning(vm, wizard.Dispatcher, wizard.Probe));
                AssertLiveStats(vm, wizard.Dispatcher);
                var stopStarted = Stopwatch.StartNew();
                ((ICommand)vm.StopCommand).Execute(null);
                stopStarted.Stop();
                Assert.True(stopStarted.Elapsed <= TimeSpan.FromMilliseconds(200),
                    $"native stop request took {stopStarted.ElapsedMilliseconds} ms");
                Assert.Equal(JobOutcomeKind.Stopped, WaitForOutcome(vm, wizard.Dispatcher, wizard.Probe));
                Assert.True(File.Exists(vm.CheckpointPath), "stop must save the checkpoint");

                vm.StageIndex = 0;
                wizard.Probe.Reset();
                vm.ResumeCheckpoint = true;
                ((ICommand)vm.InspectArchiveCommand).Execute(null);
                ((ICommand)vm.EstimateCommand).Execute(null);
                Assert.True(vm.CanStart, $"resume start must be enabled; validate={vm.ValidationErrorText}");
                ((ICommand)vm.StartCommand).Execute(null);
                Assert.Equal(JobOutcomeKind.Found, WaitForOutcome(vm, wizard.Dispatcher, wizard.Probe));
                Assert.Equal("okay", vm.PasswordText);
            }
            finally { wizard.Dispose(); }
        }
        finally { Cleanup(root); }
    }

    [Fact]
    public void LargeEntryStreamingMaintainsUiProgress()
    {
        var root = CreateTempDirectory();
        try
        {
            var large = new string('A', 2 * 1024 * 1024);
            var path = Path.Combine(root, "large.zip");
            ZipCryptoFixture.Write(path, Password, "large.txt", large);
            var dictionary = Write(root, "large-dict.txt", "wrong\nok\n");
            var wizard = CreateWizard();
            try
            {
                var vm = wizard.ViewModel;
                vm.ArchivePath = path;
                vm.DictionaryPath = dictionary;
                ((ICommand)vm.InspectArchiveCommand).Execute(null);
                ((ICommand)vm.EstimateCommand).Execute(null);
                var started = Stopwatch.StartNew();
                ((ICommand)vm.StartCommand).Execute(null);
                var outcome = WaitForOutcome(vm, wizard.Dispatcher, wizard.Probe);
                started.Stop();

                Assert.Equal(JobOutcomeKind.Found, outcome);
                Assert.Equal(Password, vm.PasswordText);
                Assert.True(started.Elapsed < TimeSpan.FromSeconds(60), $"large entry took {started.Elapsed}");
                Assert.True(vm.Stats is not null && vm.Stats.Total >= 2, "large-entry run must publish statistics");
            }
            finally { wizard.Dispose(); }
        }
        finally { Cleanup(root); }
    }

    [Fact]
    public void SevenZipDictionaryModeMatchesCli()
    {
        var root = CreateTempDirectory();
        try
        {
            var fixtureRoot = GenerateFixtures(root);
            var archive = Path.Combine(fixtureRoot, "aes.7z");
            Assert.SkipUnless(File.Exists(archive), "7z fixture generator did not produce aes.7z");
            var dictionary = Write(root, "7z-dict.txt", "wrong\nok\n");
            AssertWizardAndCli(
                archive,
                vm => { vm.AttackMode = AttackModeKind.Dictionary; vm.DictionaryPath = dictionary; },
                new[] { "-d", dictionary });
        }
        finally { Cleanup(root); }
    }

    [Fact]
    public void Rar5DictionaryModeMatchesCli()
    {
        var root = CreateTempDirectory();
        try
        {
            var unrar = FindTool("ACX_UNRAR", @"C:\Program Files\WinRAR\UnRAR.exe");
            Assert.SkipUnless(unrar is not null, "RAR5 differential requires an explicit UnRAR path");
            Environment.SetEnvironmentVariable("ACX_UNRAR", unrar);
            var fixtureRoot = GenerateFixtures(root);
            var archive = Path.Combine(fixtureRoot, "rar5.rar");
            Assert.SkipUnless(File.Exists(archive), "RAR5 fixture requires WinRAR Rar.exe and UnRAR.exe");
            var dictionary = Write(root, "rar-dict.txt", "wrong\nok\n");
            AssertWizardAndCli(
                archive,
                vm => { vm.AttackMode = AttackModeKind.Dictionary; vm.DictionaryPath = dictionary; },
                new[] { "-d", dictionary });
        }
        finally { Cleanup(root); }
    }

    private static string CreateZip(string root, string name, string password = Password)
    {
        var path = Path.Combine(root, name);
        ZipCryptoFixture.Write(path, password, "hello.txt", "hello");
        return path;
    }

    private static string Write(string root, string name, string content)
    {
        var path = Path.Combine(root, name);
        File.WriteAllText(path, content);
        return path;
    }

    private static string GenerateFixtures(string root)
    {
        var fixtureRoot = Path.Combine(root, "fixtures");
        Directory.CreateDirectory(fixtureRoot);
        var generator = FindRepoFile("core", "target", "debug", "examples", "w2_008_fixtures.exe");
        Assert.True(generator is not null,
            "build core examples with `cargo build -p acx-cli --examples` before format differential");

        var start = new ProcessStartInfo
        {
            FileName = generator!,
            UseShellExecute = false,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
        };
        start.ArgumentList.Add(fixtureRoot);
        start.ArgumentList.Add(Password);
        var result = ProcessRunner.Run(start, TimeSpan.FromSeconds(120));
        Assert.True(result.ExitCode == 0, $"fixture generator failed: {result.StandardError}");
        return fixtureRoot;
    }

    private static void AssertWizardAndCli(
        string archive,
        Action<MainWindowViewModel> configure,
        string[] cliArgs,
        JobOutcomeKind expectedOutcome = JobOutcomeKind.Found,
        int expectedExitCode = 0,
        bool expectPassword = true)
    {
        var wizard = CreateWizard();
        try
        {
            var vm = wizard.ViewModel;
            vm.ArchivePath = archive;
            vm.CheckpointPath = Path.Combine(Path.GetDirectoryName(archive)!, Path.GetFileName(archive) + ".acx-checkpoint");
            configure(vm);
            ((ICommand)vm.InspectArchiveCommand).Execute(null);
            Assert.True(vm.CanEstimate, $"inspect={vm.SetupErrorText} validate={vm.ValidationErrorText}");
            ((ICommand)vm.EstimateCommand).Execute(null);
            Assert.True(vm.CanStart, $"estimate={vm.EstimateText} error={vm.SetupErrorText}");
            ((ICommand)vm.StartCommand).Execute(null);
            var actualOutcome = WaitForOutcome(vm, wizard.Dispatcher, wizard.Probe);
            Assert.True(
                actualOutcome == expectedOutcome,
                $"expected={expectedOutcome} actual={actualOutcome} result={vm.ResultText} report={vm.Report} log={string.Join(" | ", vm.Log)}");
            Assert.Equal(expectPassword, vm.HasPassword);
            if (expectPassword) Assert.Equal(Password, vm.PasswordText);
        }
        finally
        {
            wizard.Dispose();
        }

        Assert.Equal(expectedExitCode, RunCli(archive, cliArgs).ExitCode);
    }

    private static AcxRunStateKind WaitForRunning(
        MainWindowViewModel vm,
        QueuedUiDispatcher dispatcher,
        CallbackProbe probe)
    {
        var deadline = DateTime.UtcNow.AddSeconds(10);
        while (DateTime.UtcNow < deadline)
        {
            dispatcher.Drain();
            if (vm.RunState == AcxRunStateKind.Running) return vm.RunState;
            Thread.Sleep(20);
        }
        Assert.Fail("job did not reach Running state");
        return AcxRunStateKind.Unknown;
    }

    private static void AssertLiveStats(MainWindowViewModel vm, QueuedUiDispatcher dispatcher)
    {
        var deadline = DateTime.UtcNow.AddSeconds(5);
        while ((vm.Stats?.ElapsedMs ?? 0) == 0 && DateTime.UtcNow < deadline)
        {
            dispatcher.Drain();
            Thread.Sleep(20);
        }
        Assert.True(vm.Stats is not null, "live stats snapshot must be available while running");
        Assert.True(vm.Stats.ElapsedMs > 0, "live elapsed_ms must be published by the progress hook");
        Assert.True(vm.Stats.Total > 0, "live total must be published by the progress hook");
    }

    private static JobOutcomeKind WaitForOutcome(
        MainWindowViewModel vm,
        QueuedUiDispatcher dispatcher,
        CallbackProbe probe)
    {
        var deadline = DateTime.UtcNow.AddSeconds(60);
        while (!probe.Finished.IsSet && DateTime.UtcNow < deadline)
        {
            dispatcher.Drain();
            Thread.Sleep(20);
        }
        Assert.True(probe.Finished.IsSet, "GUI attack timed out");
        dispatcher.Drain();
        var reportDeadline = DateTime.UtcNow.AddSeconds(10);
        while (vm.Report is null && DateTime.UtcNow < reportDeadline)
        {
            dispatcher.Drain();
            Thread.Sleep(20);
        }
        Assert.True(vm.Report is not null, $"report was not assembled; result={vm.ResultText}");
        return vm.Outcome;
    }

    private static WizardHarness CreateWizard()
    {
        var library = FindRepoFile("core", "target", "debug", "acx.dll");
        Assert.True(library is not null, "build core/target/debug/acx.dll before native tests");
        AcxNative.Configure(library);
        var dispatcher = new QueuedUiDispatcher();
        var router = new NativeCallbackRouter(dispatcher);
        var probe = new CallbackProbe(router);
        var bridge = new AcxCallbackBridge(probe);
        var vm = new MainWindowViewModel(
            new KernelService(FindRepoFile("core", "target", "debug", "acx.dll")),
            new FakeLocalizationService(),
            new FakeThemeService(),
            router,
            bridge,
            new FakeFilePickerService(),
            new FakeShellService());
        return new WizardHarness(vm, bridge, dispatcher, probe);
    }

    private static ProcessResult RunCli(string archive, string[] args)
    {
        var executable = FindRepoFile("core", "target", "debug", "acx.exe");
        Assert.True(executable is not null, "core/target/debug/acx.exe is required");
        var start = new ProcessStartInfo { FileName = executable!, UseShellExecute = false, RedirectStandardOutput = true, RedirectStandardError = true };
        start.ArgumentList.Add("-f");
        start.ArgumentList.Add(archive);
        start.ArgumentList.Add("-t");
        start.ArgumentList.Add("1");
        foreach (var arg in args) start.ArgumentList.Add(arg);
        return ProcessRunner.Run(start, TimeSpan.FromSeconds(30));
    }

    private static string? FindRepoFile(params string[] parts)
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory is not null)
        {
            var candidate = Path.Combine(directory.FullName, Path.Combine(parts));
            if (File.Exists(candidate)) return candidate;
            directory = directory.Parent;
        }
        return null;
    }

    private static string? FindTool(string environmentName, string fallback)
    {
        var configured = Environment.GetEnvironmentVariable(environmentName);
        if (!string.IsNullOrWhiteSpace(configured) && File.Exists(configured)) return configured;
        return File.Exists(fallback) ? fallback : null;
    }

    private static string? FindRepoDirectory(params string[] parts)
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory is not null)
        {
            var candidate = Path.Combine(directory.FullName, Path.Combine(parts));
            if (Directory.Exists(candidate)) return candidate;
            directory = directory.Parent;
        }
        return null;
    }

    private static string CreateTempDirectory()
    {
        var preferred = Path.Combine(Path.GetTempPath(), $"acx-w3-004-{Guid.NewGuid():N}");
        try { Directory.CreateDirectory(preferred); return preferred; }
        catch (UnauthorizedAccessException)
        {
            var fallback = Path.Combine(AppContext.BaseDirectory, $"acx-w3-004-{Guid.NewGuid():N}");
            Directory.CreateDirectory(fallback);
            return fallback;
        }
    }

    private static void Cleanup(string root)
    {
        try { Directory.Delete(root, true); }
        catch (IOException) { }
    }

    private sealed class WizardHarness : IDisposable
    {
        public WizardHarness(MainWindowViewModel viewModel, AcxCallbackBridge bridge, QueuedUiDispatcher dispatcher, CallbackProbe probe)
        {
            ViewModel = viewModel;
            Bridge = bridge;
            Dispatcher = dispatcher;
            Probe = probe;
        }

        public MainWindowViewModel ViewModel { get; }
        public AcxCallbackBridge Bridge { get; }
        public QueuedUiDispatcher Dispatcher { get; }
        public CallbackProbe Probe { get; }

        public void Dispose()
        {
            ViewModel.Dispose();
            Bridge.Dispose();
            Probe.Finished.Dispose();
        }
    }

    private sealed class QueuedUiDispatcher : IUiDispatcher
    {
        private readonly System.Collections.Concurrent.ConcurrentQueue<Action> _queue = new();

        public void Post(Action action) => _queue.Enqueue(action);

        public void Drain()
        {
            while (_queue.TryDequeue(out var action)) action();
        }
    }

    private sealed class CallbackProbe : INativeCallbackSink
    {
        private readonly NativeCallbackRouter _router;
        public CallbackProbe(NativeCallbackRouter router) => _router = router;
        public ManualResetEventSlim Finished { get; } = new(false);

        public void Reset() => Finished.Reset();

        public void OnProgress(ulong tried, ulong total, double rate, ulong etaSec) => _router.OnProgress(tried, total, rate, etaSec);
        public void OnHit(byte[] password) => _router.OnHit(password);
        public void OnLog(int level, string message) => _router.OnLog(level, message);
        public void OnFinished(int status)
        {
            _router.OnFinished(status);
            Finished.Set();
        }
    }
}
