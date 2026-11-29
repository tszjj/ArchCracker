// SPDX-License-Identifier: Apache-2.0
// Copyright (C) 2026 ArchCracker contributors

using ArchCracker.Shared;

namespace ArchCracker.Desktop.Models;

public sealed record JobReportSnapshot(
    JobOutcomeKind Outcome,
    ErrorCategory ErrorCategory,
    AcxStatusKind LastStatus,
    StatsSnapshot Stats,
    string ArchiveName,
    string AttackSummary,
    string CheckpointStatus,
    string EncodingSummary);
