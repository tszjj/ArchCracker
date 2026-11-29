// SPDX-License-Identifier: Apache-2.0
// Copyright (C) 2026 ArchCracker contributors

using ArchCracker.Shared;

namespace ArchCracker.Desktop.Models;

/// <summary>
/// Safe diagnostic metadata. The structured fields never store candidate
/// bytes, password material, full paths, environment variables, or command
/// lines. <see cref="LogTail"/> holds already-redacted UI log entries.
/// </summary>
public sealed record DiagnosticSnapshot(
    string Product,
    string Version,
    uint AbiVersion,
    string LibraryIntegrity,
    bool SidecarConfigured,
    AcxStatusKind LastStatus,
    ErrorCategory ErrorCategory,
    string ArchiveFormat,
    string AttackMode,
    ulong Tried,
    ulong Total,
    string CheckpointStatus,
    IReadOnlyList<string> LogTail);
