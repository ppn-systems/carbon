// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;
using Carbon.Testing;
using FluentAssertions;
using Xunit;

namespace Carbon.Desktop.Tests.RecordedRun;

/// <summary>
/// The streamed zone of a hero on a scripted link: which chunks are asked for and when, and what news of props and
/// pieces do, held against a recording (prompt 345). A change of the recording is a change of what is asked or seen.
/// </summary>
[Collection("GameText")]
public sealed class ZoneRecordedRunTests : IAsyncDisposable
{
    private readonly ZoneRun _run = new();

    public ValueTask DisposeAsync() => _run.DisposeAsync();

    [Fact]
    public async Task TheRecordedZone_AsksAndShowsWhatItDid()
    {
        await _run.EnterAsync().ConfigureAwait(true);
        await this.MoreThanFourAtOnceAsync().ConfigureAwait(true);
        await this.NewsOfAnotherPlayerAsync().ConfigureAwait(true);
        await this.NewsOfAChunkNotLoadedAsync().ConfigureAwait(true);
        await this.AnswersAfterTheWorldWasLeftAsync().ConfigureAwait(true);
        await this.AReturnIntoTheSameZoneAsync().ConfigureAwait(true);

        string recording = Path.Combine(
            RepositoryPaths.Root, "tests", "desktop", "Carbon.Desktop.Tests", "RecordedRun", "ZoneRecording.txt");
        string seen = _run.ToString();
        string recorded = File.Exists(recording) ? (await File.ReadAllTextAsync(recording).ConfigureAwait(true)).ReplaceLineEndings("\n") : string.Empty;
        if (seen != recorded)
        {
            string actual = Path.Combine(Path.GetTempPath(), "carbon-zone-run.actual.txt");
            await File.WriteAllTextAsync(actual, seen).ConfigureAwait(true);
            string[] then = recorded.Split('\n');
            string[] now = seen.Split('\n');
            int line = 0;
            while (line < then.Length && line < now.Length && then[line] == now[line])
            {
                line++;
            }

            seen.Should().Be(recorded, $"line {line + 1} is the first that differs; what was seen is in {actual}");
        }
    }

    private async Task MoreThanFourAtOnceAsync()
    {
        _run.Frame();
        await _run.FirstAskedAsync("a ring around the hero, four at a time").ConfigureAwait(true);
        await _run.AnswerEverythingAsync(revision: 7U).ConfigureAwait(true);
        _run.Seen("the ring is answered");
    }

    private async Task NewsOfAnotherPlayerAsync()
    {
        (int treeX, int treeY) = _run.Tree();
        _run.Watch(treeX, treeY);
        _run.Prop(treeX, treeY, 5f);
        _run.Frame();
        await _run.AskedAsync("another player strikes a tree", 0).ConfigureAwait(true);
        _run.Seen("the tree struck");

        _run.Watch(40, 5);
        _run.Piece(40, 5, built: true);
        _run.Frame();
        await _run.AskedAsync("another player builds a wall", 1).ConfigureAwait(true);
        await _run.AnswerAsync(revision: 8U).ConfigureAwait(true);
        _run.Seen("the wall and its chunk");
        _run.Piece(40, 5, built: true, damaged: true);
        _run.Frame();
        await _run.AskedAsync("the wall is struck", 0).ConfigureAwait(true);
        _run.Seen("a struck wall");

        (int bareX, int bareY) = _run.BareGround();
        _run.Watch(bareX, bareY);
        _run.Prop(bareX, bareY, 10f);
        _run.Frame();
        await _run.AskedAsync("news of a prop the client does not have", 1).ConfigureAwait(true);
        await _run.AnswerAsync(revision: 9U).ConfigureAwait(true);
        _run.Seen("its chunk answered");
    }

    private async Task NewsOfAChunkNotLoadedAsync()
    {
        _run.Watch(3200, 3200);
        _run.Piece(3200, 3200, built: true);
        _run.Prop(3201, 3200, 5f);
        _run.Frame();
        await _run.AskedAsync("a piece and a prop in a chunk not loaded", 0).ConfigureAwait(true);
        _run.Seen("news from far off");
    }

    private async Task AnswersAfterTheWorldWasLeftAsync()
    {
        _run.Travel("meadow");
        _run.Frame();
        List<Contracts.Maps.Chunks.C2S.MapChunkRequest> first = await _run.FirstAskedAsync("a journey asks its ring").ConfigureAwait(true);
        _run.Travel("orchard");
        _run.Frame();
        await _run.AskedAsync("left again before an answer", 0).ConfigureAwait(true);
        foreach (Contracts.Maps.Chunks.C2S.MapChunkRequest late in first)
        {
            await _run.ReplyAsync(late, revision: 20U, wall: true).ConfigureAwait(true);
        }

        await _run.FirstAskedAsync("the new world's ring, once the old answers are in").ConfigureAwait(true);
        foreach (Contracts.Maps.Chunks.C2S.MapChunkRequest late in first)
        {
            _run.Watch((late.ChunkX * 32) + 1, (late.ChunkY * 32) + 1);
        }

        await _run.AnswerEverythingAsync(revision: 30U).ConfigureAwait(true);
        _run.Seen("nothing of the world left behind");
    }

    private async Task AReturnIntoTheSameZoneAsync()
    {
        object ground = _run.Ground;
        await _run.ReturnAsync("orchard").ConfigureAwait(true);
        _run.Frame();
        await _run.FirstAskedAsync("a return into the same zone").ConfigureAwait(true);
        _run.Line($"the same ground {ReferenceEquals(ground, _run.Ground)}");
        await _run.AnswerEverythingAsync(revision: 40U).ConfigureAwait(true);
        _run.Seen("the ring is answered again");
    }
}
