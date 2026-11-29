// SPDX-License-Identifier: Apache-2.0
// Copyright (C) 2026 ArchCracker contributors

using ArchCracker.Desktop.Views;
using Avalonia.Automation;
using Avalonia.Controls;

namespace ArchCracker.Desktop.Tests;

public sealed class KeyboardAndAccessibilityTests
{
    [Fact]
    public void AutomationAssignmentPreservesSemanticNames()
    {
        var min = new NumericUpDown { Name = "MinLengthUpDown" };
        var max = new NumericUpDown { Name = "MaxLengthUpDown" };
        AutomationProperties.SetName(min, "Minimum password length");
        AutomationProperties.SetName(max, "Maximum password length");
        var root = new StackPanel();
        root.Children.Add(min);
        root.Children.Add(max);

        MainWindow.AssignAutomationMetadata(root);

        Assert.Equal("Minimum password length", AutomationProperties.GetName(min));
        Assert.Equal("Maximum password length", AutomationProperties.GetName(max));
        Assert.Equal("numeric-1", AutomationProperties.GetAutomationId(min));
        Assert.Equal("numeric-2", AutomationProperties.GetAutomationId(max));
    }

    [Fact]
    public void AutomationAssignmentGeneratesNameForUnnamedControl()
    {
        var button = new Button { Content = "Start" };
        var root = new StackPanel();
        root.Children.Add(button);

        MainWindow.AssignAutomationMetadata(root);

        Assert.Equal("Start", AutomationProperties.GetName(button));
        Assert.Equal("button-1", AutomationProperties.GetAutomationId(button));
    }
}
