// SPDX-License-Identifier: Apache-2.0
// Copyright (C) 2026 ArchCracker contributors

using System.Runtime.InteropServices;
using ArchCracker.Desktop.Models;
using ArchCracker.Desktop.Native;
using ArchCracker.Desktop.Services;
using ArchCracker.Shared;

namespace ArchCracker.Desktop.Tests;

public sealed class AttackSpecFactoryTests
{
    [Fact]
    public unsafe void MaskSpecMarshalsArrayAndCustomSets()
    {
        var root = CreateTempDirectory();
        try
        {
            var archive = Path.Combine(root, "fixture.zip");
            File.WriteAllText(archive, "placeholder");
            using var spec = AttackSpecFactory.Create(new AttackConfig
            {
                Mode = AttackModeKind.Mask,
                ArchivePath = archive,
                Masks = new[] { "?d?d", "?l?l" },
                CustomCharsets = new[] { "?d", "?l", string.Empty, string.Empty },
                Threads = 4,
            });

            Assert.Equal(AcxAttackModeCode.Mask, spec.Spec.Mode);
            Assert.Equal(2u, spec.Spec.MaskCount);
            Assert.Equal("?d?d", Read(spec.Spec.Masks, 0));
            Assert.Equal("?l?l", Read(spec.Spec.Masks, 1));
            Assert.Equal("?d", Marshal.PtrToStringUTF8(spec.Spec.Custom0));
            Assert.Equal(4u, spec.Spec.Threads);
        }
        finally { Delete(root); }
    }

    [Fact]
    public void HybridSpecMarshalsRulesAndAdvancedFlags()
    {
        var root = CreateTempDirectory();
        try
        {
            var archive = Path.Combine(root, "fixture.zip");
            var dictionary = Path.Combine(root, "dict.txt");
            var checkpoint = Path.Combine(root, "job.acx-checkpoint");
            File.WriteAllText(archive, "placeholder");
            File.WriteAllText(dictionary, "ok\n");

            using var spec = AttackSpecFactory.Create(new AttackConfig
            {
                Mode = AttackModeKind.Hybrid,
                ArchivePath = archive,
                DictionaryPath = dictionary,
                Rules = new[] { "capitalize", "append:123" },
                PrefixMask = "?d",
                SuffixMask = "?l",
                CheckpointPath = checkpoint,
                Resume = true,
                Encoding = "gbk,cp437",
                Strict = true,
                RarNoFastReject = true,
            });

            Assert.Equal(AcxAttackModeCode.Hybrid, spec.Spec.Mode);
            Assert.Equal(2u, spec.Spec.RuleCount);
            Assert.Equal("capitalize", Read(spec.Spec.Rules, 0));
            Assert.Equal(1, spec.Spec.Resume);
            Assert.Equal(1, spec.Spec.Strict);
            Assert.Equal(1, spec.Spec.RarNoFastReject);
            Assert.Equal("gbk,cp437", Marshal.PtrToStringUTF8(spec.Spec.Encoding));
        }
        finally { Delete(root); }
    }

    [Fact]
    public void ValidationRejectsInvalidModeParameters()
    {
        var root = CreateTempDirectory();
        try
        {
            var archive = Path.Combine(root, "fixture.zip");
            File.WriteAllText(archive, "placeholder");

            Assert.Throws<ArgumentException>(() => AttackSpecFactory.Validate(new AttackConfig
            {
                ArchivePath = archive,
                Mode = AttackModeKind.Dictionary,
            }));
            Assert.Throws<ArgumentException>(() => AttackSpecFactory.Validate(new AttackConfig
            {
                ArchivePath = archive,
                Mode = AttackModeKind.Mask,
                Masks = new[] { "?b?b" },
            }));
            Assert.Throws<ArgumentException>(() => AttackSpecFactory.Validate(new AttackConfig
            {
                ArchivePath = archive,
                Mode = AttackModeKind.Brute,
                Charset = "?d",
                MinLen = 3,
                MaxLen = 2,
            }));
            Assert.Throws<ArgumentException>(() => AttackSpecFactory.Validate(new AttackConfig
            {
                ArchivePath = archive,
                Mode = AttackModeKind.Dictionary,
                DictionaryPath = archive,
                Encoding = "shift_jis",
            }));
        }
        finally { Delete(root); }
    }

    private static unsafe string? Read(IntPtr array, int index) =>
        Marshal.PtrToStringUTF8(Marshal.ReadIntPtr(array, index * IntPtr.Size));

    private static string CreateTempDirectory()
    {
        var preferred = Path.Combine(Path.GetTempPath(), $"acx-spec-{Guid.NewGuid():N}");
        try { Directory.CreateDirectory(preferred); return preferred; }
        catch (UnauthorizedAccessException)
        {
            var fallback = Path.Combine(AppContext.BaseDirectory, $"acx-spec-{Guid.NewGuid():N}");
            Directory.CreateDirectory(fallback);
            return fallback;
        }
    }

    private static void Delete(string root)
    {
        try { Directory.Delete(root, true); }
        catch (IOException) { }
    }
}
