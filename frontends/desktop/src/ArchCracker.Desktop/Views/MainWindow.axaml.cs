// SPDX-License-Identifier: Apache-2.0
// Copyright (C) 2026 ArchCracker contributors

using ArchCracker.Desktop.ViewModels;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Platform.Storage;
using Avalonia.VisualTree;

namespace ArchCracker.Desktop.Views;

public partial class MainWindow : Window
{
    public MainWindow()
    {
        InitializeComponent();
        AddHandler(DragDrop.DragOverEvent, OnDragOver);
        AddHandler(DragDrop.DropEvent, OnDrop);
        Opened += (_, _) => AssignAutomationMetadata(this);
    }

    internal static void AssignAutomationMetadata(Control root)
    {
        var counters = new Dictionary<string, int>(StringComparer.Ordinal);
        void Assign(Control control, string kind, string fallbackName)
        {
            counters.TryGetValue(kind, out var index);
            counters[kind] = index + 1;
            var id = $"{kind}-{index + 1}";
            AutomationProperties.SetAutomationId(control, id);
            if (!string.IsNullOrWhiteSpace(AutomationProperties.GetName(control))) return;
            var name = fallbackName.Trim();
            AutomationProperties.SetName(control, name.Length == 0 ? id : name);
        }

        foreach (var control in root.GetVisualDescendants().OfType<Control>())
        {
            switch (control)
            {
                case TabItem tab:
                    Assign(tab, "tab", tab.Header as string ?? string.Empty);
                    break;
                case TextBox text:
                    Assign(text, "text", text.PlaceholderText ?? text.Name ?? string.Empty);
                    break;
                case ComboBox combo:
                    Assign(combo, "combo", combo.Name ?? "Select value");
                    break;
                case NumericUpDown numeric:
                    Assign(numeric, "numeric", numeric.Name ?? "Number");
                    break;
                case CheckBox check:
                    Assign(check, "check", check.Content as string ?? string.Empty);
                    break;
                case Button button:
                    Assign(button, "button", button.Content as string ?? string.Empty);
                    break;
                case Expander expander:
                    Assign(expander, "expander", expander.Header as string ?? string.Empty);
                    break;
            }
        }
    }

    private async void OnMaskHelpClick(object? sender, RoutedEventArgs e)
    {
        if (DataContext is not MainWindowViewModel viewModel) return;
        var help = new MaskHelpWindow
        {
            DataContext = new MaskHelpViewModel(viewModel.LocalizationService)
        };
        await help.ShowDialog(this);
    }

    private void OnDragOver(object? sender, DragEventArgs e)
    {
        e.DragEffects = DragDropEffects.Copy;
        e.Handled = true;
    }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        if (DataContext is MainWindowViewModel vm)
        {
            if (e.KeyModifiers.HasFlag(KeyModifiers.Control) && e.Key == Key.O)
            {
                vm.BrowseArchiveCommand.Execute(null);
                e.Handled = true;
            }
            else if (e.Key == Key.F5)
            {
                vm.StartCommand.Execute(null);
                e.Handled = true;
            }
            else if (e.Key == Key.Escape)
            {
                if (vm.CanStop) vm.StopCommand.Execute(null);
                else if (vm.IsResultStage) vm.StageIndex = 0;
                e.Handled = true;
            }
        }
        base.OnKeyDown(e);
    }

    private void OnDrop(object? sender, DragEventArgs e)
    {
        if (DataContext is not MainWindowViewModel vm) return;
        var path = e.DataTransfer.TryGetFiles()?.FirstOrDefault()?.TryGetLocalPath();
        if (!string.IsNullOrWhiteSpace(path))
        {
            vm.SetArchivePath(path);
            e.Handled = true;
        }
    }
}
