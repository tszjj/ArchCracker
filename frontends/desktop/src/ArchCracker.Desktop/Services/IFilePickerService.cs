// SPDX-License-Identifier: Apache-2.0
// Copyright (C) 2026 ArchCracker contributors

namespace ArchCracker.Desktop.Services;

public interface IFilePickerService
{
    Task<string?> PickArchiveAsync();

    Task<string?> PickDictionaryAsync();

    Task<string?> PickCheckpointAsync();

    Task<string?> SaveReportAsync(string suggestedName);

    Task<string?> SaveDiagnosticsAsync(string suggestedName);
}
