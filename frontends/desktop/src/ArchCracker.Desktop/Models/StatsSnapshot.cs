// SPDX-License-Identifier: Apache-2.0
// Copyright (C) 2026 ArchCracker contributors

using ArchCracker.Desktop.Native;

namespace ArchCracker.Desktop.Models;

public sealed record StatsSnapshot(
    ulong ElapsedMs,
    ulong Tried,
    ulong CompletedThrough,
    ulong Total,
    ulong EncodingAttempts,
    ulong EncodingCandidates,
    ulong EncodingVariantsSkipped,
    ulong FastRejected,
    ulong ZipVerifier,
    ulong SevenZFirstBlock,
    ulong Rar5CheckValue,
    ulong FullAttempted,
    ulong ExternalAttempts,
    ulong ExternalConfirmed)
{
    public static StatsSnapshot From(in AcxStatsInfo info) => new(
        info.ElapsedMs,
        info.Tried,
        info.CompletedThrough,
        info.Total,
        info.EncodingAttempts,
        info.EncodingCandidates,
        info.EncodingVariantsSkipped,
        info.FastRejected,
        info.ZipVerifier,
        info.SevenZFirstBlock,
        info.Rar5CheckValue,
        info.FullAttempted,
        info.ExternalAttempts,
        info.ExternalConfirmed);

    public bool HasInvariants =>
        FastRejected == ZipVerifier + SevenZFirstBlock + Rar5CheckValue
        && EncodingAttempts == FastRejected + FullAttempted
        && ExternalAttempts <= FullAttempted
        && ExternalConfirmed <= ExternalAttempts
        && CompletedThrough <= Tried
        && Tried <= Total;
}
