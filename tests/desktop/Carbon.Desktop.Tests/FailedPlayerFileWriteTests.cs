// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.IO;
using Carbon.Desktop.Abstractions.Configuration;
using Carbon.Desktop.Abstractions.Singleplayer;
using Carbon.Desktop.Hud.Minimap;
using FluentAssertions;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>
/// A write of one of the player's files that fails says so, leaves what was there and leaves no file beside it. A
/// folder that holds something stands where the file goes: no file can be moved onto it, on any system.
/// </summary>
public sealed class FailedPlayerFileWriteTests : IDisposable
{
    private readonly string _dir = Path.Combine(Path.GetTempPath(), $"carbon-failed-write-{Guid.NewGuid():N}");

    public void Dispose() => Directory.Delete(_dir, recursive: true);

    [Fact]
    public void PlayerIniFile_WriteThatFails_LeavesWhatWasThereAndNoFileBesideIt()
    {
        string target = Occupy(Path.Combine(_dir, "account.ini"));
        PlayerIniFile file = new(target);

        Action write = () => file.Overwrite(["[meta]"]);

        write.Should().Throw<Exception>().Which
            .Should().Match(ex => ex is IOException || ex is UnauthorizedAccessException);
        this.AssertUntouched(target);
    }

    [Fact]
    public void WorldMetadata_WriteThatFails_ThrowsAndLeavesNoFileBesideIt()
    {
        HookedClock clock = new();
        FileLocalWorldStore store = new(_dir, clock);
        LocalWorldEntry world = store.Create("Realm", 7UL);
        string target = Path.Combine(world.WorldDirectory, "world.ini");

        // Between the read and the write of an update.
        clock.Next = () =>
        {
            File.Delete(target);
            _ = Occupy(target);
        };
        Action write = () => store.TouchLastPlayed(world.Id);

        write.Should().Throw<Exception>().Which
            .Should().Match(ex => ex is IOException || ex is UnauthorizedAccessException);
        this.AssertUntouched(target);
    }

    [Fact]
    public void Map_WriteThatFails_AnswersFalseAndLeavesNoFileBesideIt()
    {
        string target = Occupy(Path.Combine(_dir, "realm.cmap"));
        ExploredMapSnapshot snapshot = new();
        snapshot.Take(new ExploredMapData(), 7UL);

        snapshot.Write(target).Should().BeFalse();

        this.AssertUntouched(target);
    }

    private static string Occupy(string target)
    {
        _ = Directory.CreateDirectory(target);
        File.WriteAllText(Path.Combine(target, "kept"), "old");
        return target;
    }

    private void AssertUntouched(string target)
    {
        File.ReadAllText(Path.Combine(target, "kept")).Should().Be("old");
        Directory.GetFiles(_dir, "*.tmp", SearchOption.AllDirectories).Should().BeEmpty();
    }

    private sealed class HookedClock : TimeProvider
    {
        public Action? Next { get; set; }

        public override DateTimeOffset GetUtcNow()
        {
            Action? hook = this.Next;
            this.Next = null;
            hook?.Invoke();
            return DateTimeOffset.UnixEpoch;
        }
    }
}
