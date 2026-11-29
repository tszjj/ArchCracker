// SPDX-License-Identifier: Apache-2.0
// Copyright (C) 2026 ArchCracker contributors

using System.Text;
using ArchCracker.Desktop.Models;

namespace ArchCracker.Desktop.Services;

public static class DiagnosticFormatter
{
    public static string Format(DiagnosticSnapshot diagnostic, byte[]? password = null)
    {
        var text = new StringBuilder();
        text.AppendLine("ArchCracker diagnostics");
        text.AppendLine($"Product: {Safe(diagnostic.Product)}");
        text.AppendLine($"Version: {Safe(diagnostic.Version)}");
        text.AppendLine($"ABI: {diagnostic.AbiVersion}");
        text.AppendLine($"Library integrity: {Safe(diagnostic.LibraryIntegrity)}");
        text.AppendLine($"Sidecar configured: {diagnostic.SidecarConfigured} (reserved, no process is started)");
        text.AppendLine($"Status: {(int)diagnostic.LastStatus} ({diagnostic.LastStatus})");
        text.AppendLine($"Error category: {diagnostic.ErrorCategory}");
        text.AppendLine($"Archive format: {Safe(diagnostic.ArchiveFormat)}");
        text.AppendLine($"Attack mode: {Safe(diagnostic.AttackMode)}");
        text.AppendLine($"Progress: {diagnostic.Tried}/{diagnostic.Total}");
        text.AppendLine($"Checkpoint: {Safe(diagnostic.CheckpointStatus)}");
        text.AppendLine();
        text.AppendLine("Log tail (redacted)");
        foreach (var line in diagnostic.LogTail) text.AppendLine($"  {Safe(line)}");
        return LogRedactor.Redact(text.ToString(), password);
    }

    private static string Safe(string? value) => string.IsNullOrWhiteSpace(value) ? "-" : value;
}
