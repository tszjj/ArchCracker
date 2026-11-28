// SPDX-License-Identifier: Apache-2.0
// Copyright (C) 2026 ArchCracker contributors

using System.Windows.Input;
using ArchCracker.Desktop.Models;
using ArchCracker.Desktop.Native;
using ArchCracker.Desktop.Services;
using ArchCracker.Desktop.ViewModels;
using ArchCracker.Shared;

namespace ArchCracker.Desktop.Tests;

public sealed class WizardAttackModeTests
{
    [Theory]
    [InlineData(AttackModeKind.Dictionary)]
    [InlineData(AttackModeKind.Mask)]
    [InlineData(AttackModeKind.Brute)]
    [InlineData(AttackModeKind.Hybrid)]
    public void EachModeCanBeEstimatedAndStarted(AttackModeKind mode)
    {
        var fixture = new TestFixture();
        fixture.Kernel.Inspection = SupportedInspection();
        var vm = fixture.CreateViewModel();
        ConfigureMode(vm, fixture, mode);

        ((ICommand)vm.InspectArchiveCommand).Execute(null);
        ((ICommand)vm.EstimateCommand).Execute(null);

        Assert.True(vm.CanStart, $"mode={mode} estimate={vm.EstimateText}");
        ((ICommand)vm.StartCommand).Execute(null);
        Assert.Equal(1, fixture.Kernel.StartCalls);
        Assert.Equal((uint)mode, fixture.Kernel.LastSpec.Mode);
    }

    [Fact]
    public void EstimateIsRequiredAndParameterChangesInvalidateIt()
    {
        var fixture = new TestFixture();
        fixture.Kernel.Inspection = SupportedInspection();
        var vm = fixture.CreateViewModel();
        ConfigureMode(vm, fixture, AttackModeKind.Dictionary);

        ((ICommand)vm.InspectArchiveCommand).Execute(null);
        Assert.False(vm.CanStart);

        ((ICommand)vm.EstimateCommand).Execute(null);
        Assert.True(vm.CanStart);
        Assert.Equal("view.estimate_result", vm.EstimateText);

        vm.DictionaryPath = fixture.DictionaryPath + "2";
        Assert.False(vm.HasEstimate);
        Assert.False(vm.CanStart);
    }

    [Fact]
    public void EstimateWarningRequiresExplicitAcknowledgement()
    {
        var fixture = new TestFixture();
        var estimate = fixture.Kernel.EstimateResult;
        estimate.EtaSec = 100_000;
        fixture.Kernel.EstimateResult = estimate;
        fixture.Kernel.Inspection = SupportedInspection();
        var vm = fixture.CreateViewModel();
        ConfigureMode(vm, fixture, AttackModeKind.Dictionary);

        ((ICommand)vm.InspectArchiveCommand).Execute(null);
        ((ICommand)vm.EstimateCommand).Execute(null);

        Assert.True(vm.HasEstimateWarning);
        Assert.False(vm.CanStart);
        vm.EstimateAccepted = true;
        Assert.True(vm.CanStart);
    }

    [Fact]
    public void NonFitableKeyspaceBlocksStart()
    {
        var fixture = new TestFixture();
        var estimate = fixture.Kernel.EstimateResult;
        estimate.FitsUsize = 0;
        fixture.Kernel.EstimateResult = estimate;
        fixture.Kernel.Inspection = SupportedInspection();
        var vm = fixture.CreateViewModel();
        ConfigureMode(vm, fixture, AttackModeKind.Dictionary);

        ((ICommand)vm.InspectArchiveCommand).Execute(null);
        ((ICommand)vm.EstimateCommand).Execute(null);

        Assert.False(vm.CanStart);
        vm.EstimateAccepted = true;
        Assert.False(vm.CanStart);
    }

    [Fact]
    public void CheckpointRejectionIsClassifiedInResult()
    {
        var fixture = new TestFixture();
        fixture.Kernel.Inspection = SupportedInspection();
        var vm = fixture.CreateViewModel();
        ConfigureMode(vm, fixture, AttackModeKind.Dictionary);
        ((ICommand)vm.InspectArchiveCommand).Execute(null);
        ((ICommand)vm.EstimateCommand).Execute(null);
        ((ICommand)vm.StartCommand).Execute(null);

        fixture.Kernel.Status = new JobStatusSnapshot(
            AcxRunStateKind.Failed, 0, 0, 0, 0, AcxStatusKind.Checkpoint);
        fixture.Router.OnFinished((int)AcxStatusKind.Checkpoint);

        Assert.Equal(JobOutcomeKind.Failed, vm.Outcome);
        Assert.Equal("error.checkpoint_rejected", vm.ResultText);
    }

    [Fact]
    public void CheckpointNoticeCanBeDismissed()
    {
        var fixture = new TestFixture();
        fixture.Kernel.Inspection = SupportedInspection();
        var vm = fixture.CreateViewModel();
        ConfigureMode(vm, fixture, AttackModeKind.Dictionary);
        File.WriteAllText(vm.CheckpointPath, "checkpoint");
        vm.CheckpointPath = string.Empty;
        vm.CheckpointPath = Path.Combine(fixture.Directory, "job.acx-checkpoint");
        vm.ResumeCheckpoint = true;

        Assert.True(vm.HasCheckpointNotice);
        ((ICommand)vm.IgnoreCheckpointCommand).Execute(null);
        Assert.False(vm.ResumeCheckpoint);
        Assert.False(vm.HasCheckpointNotice);
    }

    [Fact]
    public void RulePresetCommandAppendsToRuleText()
    {
        var fixture = new TestFixture();
        var vm = fixture.CreateViewModel();
        ((ParameterizedRelayCommand)vm.AddRuleCommand).Execute("upper");
        Assert.Equal("upper", vm.RulesText);
        ((ParameterizedRelayCommand)vm.AddRuleCommand).Execute("upper");
        Assert.Equal("upper", vm.RulesText);
        ((ParameterizedRelayCommand)vm.AddRuleCommand).Execute("reverse");
        Assert.Equal("upper\nreverse", vm.RulesText);
    }

    [Fact]
    public void ResumeIsEnabledOnlyForExistingCheckpoint()
    {
        var fixture = new TestFixture();
        fixture.Kernel.Inspection = SupportedInspection();
        var vm = fixture.CreateViewModel();
        ConfigureMode(vm, fixture, AttackModeKind.Dictionary);

        Assert.False(vm.CanUseResume);
        vm.ResumeCheckpoint = true;
        Assert.False(vm.ResumeCheckpoint);

        File.WriteAllText(vm.CheckpointPath, "checkpoint");
        var checkpoint = vm.CheckpointPath;
        vm.CheckpointPath = string.Empty;
        vm.CheckpointPath = checkpoint;
        Assert.True(vm.CanUseResume);
        vm.ResumeCheckpoint = true;

        ((ICommand)vm.InspectArchiveCommand).Execute(null);
        ((ICommand)vm.EstimateCommand).Execute(null);
        ((ICommand)vm.StartCommand).Execute(null);

        Assert.Equal(1, fixture.Kernel.LastSpec.Resume);
    }

    private static ArchiveInspectionResult SupportedInspection()
    {
        var info = AcxInspectionInfo.Create();
        info.Format = AcxFormatCode.Zip;
        info.Encryption = AcxEncryptionCode.ZipCrypto;
        info.EntryCount = 1;
        info.SelectedIndex = 0;
        info.HasVerificationTarget = 1;
        return new ArchiveInspectionResult(true, AcxStatusKind.Ok, info, string.Empty);
    }

    private static void ConfigureMode(MainWindowViewModel vm, TestFixture fixture, AttackModeKind mode)
    {
        vm.AttackMode = mode;
        vm.ArchivePath = fixture.ArchivePath;
        vm.DictionaryPath = fixture.DictionaryPath;
        vm.CheckpointPath = Path.Combine(fixture.Directory, "job.acx-checkpoint");
        vm.MasksText = "?d?d";
        vm.Charset = "?l";
        vm.MinLen = 1;
        vm.MaxLen = 2;
        vm.RulesText = "append:x";
        vm.SuffixMask = "?d";
    }
}
