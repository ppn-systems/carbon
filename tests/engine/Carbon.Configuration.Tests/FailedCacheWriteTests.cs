// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.IO;
using Carbon.Configuration.Caching;
using Carbon.Configuration.Modding;
using Carbon.Configuration.Modding.Assets;
using FluentAssertions;
using Xunit;

namespace Carbon.Configuration.Tests;

/// <summary>
/// A write that fails says so, leaves what was there and leaves no file beside it. A folder that holds something
/// stands where the file goes: no file can be moved onto it, on any system.
/// </summary>
public sealed class FailedCacheWriteTests : IDisposable
{
    private readonly string _dir = Path.Combine(Path.GetTempPath(), $"carbon-failed-write-{Guid.NewGuid():N}");

    public void Dispose() => Directory.Delete(_dir, recursive: true);

    [Fact]
    public void ConfigCache_WriteThatFails_LeavesWhatWasThereAndNoFileBesideIt()
    {
        string target = this.Occupy("items.json");
        FileConfigCacheStore store = new(_dir);

        void write() => store.Write("items", [1, 2]);

        this.AssertRefused(write, target);
    }

    [Fact]
    public void ModAssetBlob_WriteThatFails_LeavesWhatWasThereAndNoFileBesideIt()
    {
        byte[] bytes = [1, 2, 3];
        ulong hash = ConfigContentHash.Compute(bytes);
        string target = this.Occupy(Path.Combine("blobs", $"{hash:x16}.bin"));
        ModAssetBlobCache cache = new(_dir);

        void write() => cache.SaveVerified(hash, bytes);

        this.AssertRefused(write, target);
    }

    [Fact]
    public void ModToggles_WriteThatFails_LeavesWhatWasThereAndNoFileBesideIt()
    {
        string target = this.Occupy("mods.json");

        void write() => ModToggleStore.Save(_dir, new ModToggleDocument { DisabledMods = ["a"] });

        this.AssertRefused(write, target);
    }

    private string Occupy(string name)
    {
        string target = Path.Combine(_dir, name);
        _ = Directory.CreateDirectory(target);
        File.WriteAllText(Path.Combine(target, "kept"), "old");
        return target;
    }

    private void AssertRefused(Action write, string target)
    {
        write.Should().Throw<Exception>().Which
            .Should().Match(ex => ex is IOException || ex is UnauthorizedAccessException);
        File.ReadAllText(Path.Combine(target, "kept")).Should().Be("old");
        Directory.GetFiles(_dir, "*.tmp", SearchOption.AllDirectories).Should().BeEmpty();
    }
}
