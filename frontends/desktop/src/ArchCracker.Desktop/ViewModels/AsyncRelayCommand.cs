// SPDX-License-Identifier: Apache-2.0
// Copyright (C) 2026 ArchCracker contributors

using System.Windows.Input;

namespace ArchCracker.Desktop.ViewModels;

public sealed class AsyncRelayCommand : ICommand
{
    private readonly Func<Task> _execute;
    private readonly List<Task> _pending = new();
    private readonly Func<bool>? _canExecute;
    private bool _running;

    public AsyncRelayCommand(Func<Task> execute, Func<bool>? canExecute = null)
    {
        _execute = execute;
        _canExecute = canExecute;
    }

    public event EventHandler? CanExecuteChanged;

    public bool CanExecute(object? parameter) => !_running && (_canExecute?.Invoke() ?? true);

    public async void Execute(object? parameter)
    {
        if (_running || !(_canExecute?.Invoke() ?? true)) return;
        _running = true;
        RaiseCanExecuteChanged();
        try
        {
            var task = _execute();
            lock (_pending) _pending.Add(task);
            try { await task; }
            finally { lock (_pending) _pending.Remove(task); }
        }
        finally
        {
            _running = false;
            RaiseCanExecuteChanged();
        }
    }

    public void RaiseCanExecuteChanged() => CanExecuteChanged?.Invoke(this, EventArgs.Empty);

    public Task WaitForIdleAsync()
    {
        Task[] pending;
        lock (_pending) pending = _pending.ToArray();
        return Task.WhenAll(pending);
    }
}
