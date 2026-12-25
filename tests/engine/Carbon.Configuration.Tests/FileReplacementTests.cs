// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Carbon.Configuration.Files;
using FluentAssertions;
using Xunit;

namespace Carbon.Configuration.Tests;

public sealed class FileReplacementTests : IDisposable
{
    private readonly string _dir = Path.Combine(Path.GetTempPath(), $"carbon-replacement-{Guid.NewGuid():N}");

    private string Target => Path.Combine(_dir, "made", "file.ini");

    public FileReplacementTests() => _ = Directory.CreateDirectory(_dir);

    public void Dispose() => Directory.Delete(_dir, recursive: true);

    [Fact]
    public void Commit_PutsTheContentInTheTargetAndLeavesNothingBesideIt()
    {
        this.Replace([1]);
        this.Replace([2, 3]);

        File.ReadAllBytes(this.Target).Should().Equal([2, 3]);
        Directory.GetFiles(Path.GetDirectoryName(this.Target)!).Should().ContainSingle();
    }

    [Fact]
    public void Dispose_WithoutCommit_KeepsTheOldFileAndDeletesTheFileBesideIt()
    {
        this.Replace([1]);

        using (FileReplacement replacement = FileReplacement.Open(this.Target))
        {
            replacement.Stream.Write([2, 3]);
        }

        File.ReadAllBytes(this.Target).Should().Equal([1]);
        Directory.GetFiles(Path.GetDirectoryName(this.Target)!).Should().ContainSingle();
    }

    [Fact]
    public void Commit_OntoAFolderThatHoldsSomething_ThrowsAndLeavesNoFileBesideIt()
    {
        _ = Directory.CreateDirectory(this.Target);
        File.WriteAllText(Path.Combine(this.Target, "kept"), "old");

        FluentActions.Invoking(() => this.Replace([1])).Should().Throw<Exception>().Which
            .Should().Match(ex => ex is IOException || ex is UnauthorizedAccessException);

        File.ReadAllText(Path.Combine(this.Target, "kept")).Should().Be("old");
        Directory.GetFiles(Path.GetDirectoryName(this.Target)!).Should().BeEmpty();
    }

    [Fact]
    public void Writers_AtOnce_AllSucceedAndOneOfThemIsWholeInTheTarget()
    {
        byte[][] contents = [.. Enumerable.Range(1, 32).Select(i => Enumerable.Repeat((byte)i, 4096).ToArray())];

        _ = Parallel.ForEach(contents, this.Replace);

        byte[] written = File.ReadAllBytes(this.Target);
        written.Should().Equal(contents[written[0] - 1]);
        Directory.GetFiles(Path.GetDirectoryName(this.Target)!).Should().ContainSingle();
    }

    [Fact]
    public void Commit_OntoATargetThatIsOpenElsewhere_ReplacesItOrSaysItCannot()
    {
        this.Replace([1]);
        using FileStream held = new(this.Target, FileMode.Open, FileAccess.Read, FileShare.Read);
        Action replace = () => this.Replace([2]);

        if (OperatingSystem.IsWindows())
        {
            replace.Should().Throw<Exception>().Which.Should().Match(ex => ex is IOException || ex is UnauthorizedAccessException);
        }
        else
        {
            replace.Should().NotThrow();
        }

        held.ReadByte().Should().Be(1, "who holds the old file still reads it whole");
        Directory.GetFiles(Path.GetDirectoryName(this.Target)!).Should().ContainSingle();
    }

    [Fact]
    public void Commit_WithAMode_GivesTheFileExactlyThosePermissions()
    {
        if (OperatingSystem.IsWindows())
        {
            return;
        }

        const UnixFileMode mode = UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.GroupWrite;
        this.Replace([1]);
        File.SetUnixFileMode(this.Target, UnixFileMode.UserRead | UnixFileMode.OtherRead);

        using (FileReplacement replacement = FileReplacement.Open(this.Target, mode))
        {
            replacement.Commit();
        }

        File.GetUnixFileMode(this.Target).Should().Be(mode);
    }

    [Fact]
    public void Open_RemovesTheDayOldLeftoversOfItsTargetAndNothingElse()
    {
        string old = $"file.ini.{Guid.NewGuid():N}.tmp";
        string young = $"file.ini.{Guid.NewGuid():N}.tmp";
        string[] others = ["file.ini", $"file.ini.bak.{Guid.NewGuid():N}.tmp", $"other.ini.{Guid.NewGuid():N}.tmp", "file.ini.notes.tmp"];
        foreach (string name in others.Append(old).Append(young))
        {
            File.WriteAllText(Path.Combine(_dir, name), "x");
            this.Age(name, TimeSpan.FromDays(2));
        }

        // Back to an hour short of a day.
        this.Age(young, TimeSpan.FromHours(-25));

        using (FileReplacement.Open(Path.Combine(_dir, "file.ini")))
        {
        }

        Directory.GetFiles(_dir).Select(Path.GetFileName).Should().BeEquivalentTo(others.Append(young));
    }

    [Fact]
    public void RemoveLeftovers_DeletesOnlyTheFilesBesideThatTarget()
    {
        string[] left = [$"file.ini.{Guid.NewGuid():N}.tmp", $"file.ini.bak.{Guid.NewGuid():N}.tmp"];
        string[] kept = ["file.ini", "file.ini.bak", $"other.ini.{Guid.NewGuid():N}.tmp"];
        foreach (string name in left.Concat(kept))
        {
            File.WriteAllText(Path.Combine(_dir, name), "x");
        }

        FileReplacement.RemoveLeftovers(Path.Combine(_dir, "file.ini"));
        FileReplacement.RemoveLeftovers(Path.Combine(_dir, "never-made", "file.ini"));

        Directory.GetFiles(_dir).Select(Path.GetFileName).Should().BeEquivalentTo(kept);
    }

    // Counted from the file's own time, which the file system gave it.
    private void Age(string name, TimeSpan by)
    {
        string file = Path.Combine(_dir, name);
        File.SetLastWriteTimeUtc(file, File.GetLastWriteTimeUtc(file) - by);
    }

    private void Replace(byte[] content)
    {
        using FileReplacement replacement = FileReplacement.Open(this.Target);
        replacement.Stream.Write(content);
        replacement.Commit();
    }
}
