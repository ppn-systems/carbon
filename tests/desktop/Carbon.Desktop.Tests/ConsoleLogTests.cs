// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Carbon.Desktop.Abstractions.Diagnostics;
using Carbon.Desktop.Diagnostics;
using Carbon.Testing;
using FluentAssertions;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>What the client prints is kept: it goes on to the old stream, into the file and into the ring.</summary>
public sealed class ConsoleLogTests : IDisposable
{
    private readonly string _folder = Path.Combine(Path.GetTempPath(), $"carbon-log-{Guid.NewGuid():N}");
    private readonly ManualClock _clock = new();

    public void Dispose()
    {
        if (Directory.Exists(_folder))
        {
            Directory.Delete(_folder, recursive: true);
        }
    }

    [Fact]
    public void Over_ALineWritten_ReachesTheOldStreamTheFileAndTheRing()
    {
        using StringWriter before = new() { NewLine = "\n" };
        using (ConsoleLog log = ConsoleLog.Open(_folder, _clock))
        {
            using TextWriter error = log.Over(before, isError: true);
            error.Write("[Auth] half ");
            error.WriteLine("and whole");

            LogLine[] kept = Latest(log.Ring, 5);
            kept.Should().ContainSingle().Which.Should().Be(new LogLine(_clock.Now, "[Auth] half and whole", true));
        }

        before.ToString().Should().Be("[Auth] half and whole\n");
        this.Read(LogFile.FileName).Should().Equal("2026-06-10 12:30:00.000 E [Auth] half and whole");
    }

    [Fact]
    public void Over_ManyThreads_TearsAndLosesNoLine()
    {
        using StringWriter before = new() { NewLine = "\n" };
        const int threads = 8;
        const int each = 200;
        using (ConsoleLog log = ConsoleLog.Open(_folder, _clock))
        {
            using TextWriter output = TextWriter.Synchronized(log.Over(before, isError: false));
            _ = Parallel.For(0, threads, t =>
            {
                for (int i = 0; i < each; i++)
                {
                    output.WriteLine($"thread {t} line {i} end");
                }
            });
        }

        string[] expected = [.. Enumerable.Range(0, threads).SelectMany(t => Enumerable.Range(0, each).Select(i => $"thread {t} line {i} end"))];
        before.ToString().Split('\n', StringSplitOptions.RemoveEmptyEntries).Should().BeEquivalentTo(expected);
        this.Read(LogFile.FileName).Select(line => line[26..]).Should().BeEquivalentTo(expected);
    }

    [Fact]
    public void Open_ASecondSession_KeepsTheFileOfTheOneBefore()
    {
        this.Session("first");
        this.Session("second");
        this.Session("third");

        this.Read(LogFile.FileName).Should().ContainSingle().Which.Should().EndWith("third");
        this.Read(LogFile.PreviousFileName).Should().ContainSingle().Which.Should().EndWith("second");
    }

    [Fact]
    public void Take_PastTheSize_SaysSoOnceAndStopsGrowing()
    {
        using (LogFile file = LogFile.Open(_folder, maxBytes: 200))
        {
            for (int i = 0; i < 20; i++)
            {
                file.Take(new LogLine(_clock.Now, "a line of some forty characters or so", false));
            }

            file.IsWriting.Should().BeFalse();
        }

        string[] lines = this.Read(LogFile.FileName);
        lines.Should().HaveCount(4);
        lines[^1].Should().Be("The log is full; what follows is not written here.");
        lines.Take(3).Should().OnlyContain(line => line.EndsWith("so", StringComparison.Ordinal));
    }

    [Fact]
    public void Open_AFolderThatCannotBeWritten_CostsTheFileAndNothingElse()
    {
        // A file where the folder should be: no user, root included, can make a folder there.
        File.WriteAllText(_folder, "in the way");
        try
        {
            using ConsoleLog log = ConsoleLog.Open(_folder, _clock);
            using StringWriter before = new();
            using TextWriter output = log.Over(before, isError: false);

            output.WriteLine("still here");

            before.ToString().Should().Contain("still here");
            Latest(log.Ring, 5).Should().ContainSingle().Which.Text.Should().Be("still here");
        }
        finally
        {
            File.Delete(_folder);
        }
    }

    [Fact]
    public void CopyLatest_MoreThanTheRingHolds_GivesTheLastTwoHundred()
    {
        LogRing ring = new();
        for (int i = 0; i < 250; i++)
        {
            ring.Take(new LogLine(_clock.Now, $"line {i}", false));
        }

        LogLine[] all = Latest(ring, 500);
        all.Should().HaveCount(LogRing.Capacity);
        all[0].Text.Should().Be("line 50");
        all[^1].Text.Should().Be("line 249");
        Latest(ring, 2).Select(l => l.Text).Should().Equal("line 248", "line 249");
        ring.Revision.Should().Be(250);
    }

    private static LogLine[] Latest(LogRing ring, int count)
    {
        LogLine[] into = new LogLine[count];
        return into[..ring.CopyLatest(into)];
    }

    private void Session(string line)
    {
        using LogFile file = LogFile.Open(_folder);
        file.Take(new LogLine(_clock.Now, line, false));
    }

    private string[] Read(string name) => File.ReadAllLines(Path.Combine(_folder, name));
}
