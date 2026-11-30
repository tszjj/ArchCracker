// SPDX-License-Identifier: Apache-2.0
// Copyright (C) 2026 ArchCracker contributors

using ArchCracker.Desktop.ViewModels;
using Avalonia.Controls;
using Avalonia.Interactivity;

namespace ArchCracker.Desktop.Views;

public partial class MaskHelpWindow : Window
{
    public MaskHelpWindow()
    {
        InitializeComponent();
    }

    private void OnCloseClick(object? sender, RoutedEventArgs e) => Close();
}
