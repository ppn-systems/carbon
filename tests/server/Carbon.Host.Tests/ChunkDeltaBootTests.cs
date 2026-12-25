// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Abstractions.Persistence;
using Carbon.Application.World;
using Carbon.Maps.Generators;
using Carbon.Maps.Props;
using Carbon.Maps.Streaming;
using Carbon.Testing;
using FluentAssertions;
using Microsoft.Extensions.Logging;
using NSubstitute;
using Xunit;

namespace Carbon.Host.Tests;

/// <summary>
/// Booting never fails on a stored chunk delta (ADR-119). A row that cannot be read is dropped with a warning, and rows
/// of another generator version are skipped with one warning for them all; those chunks come back from the seed.
/// </summary>
public sealed class ChunkDeltaBootTests
{
    private const ulong Seed = 1337UL;

    [Fact]
    public async Task InitializeFromStoreAsync_UnreadableRows_AreDroppedAndBootCompletes()
    {
        byte[] current = Row(chunkX: 3);
        byte[] retired = Row(chunkX: 1);
        retired[0] = 2;
        byte[] corrupt = Row(chunkX: 2)[..20];
        IChunkDeltaStore repo = Substitute.For<IChunkDeltaStore>();
        repo.LoadAllAsync(Arg.Any<CancellationToken>()).Returns(
        [
            Persisted(1, retired),
            Persisted(2, corrupt),
            Persisted(3, current),
        ]);
        CapturingLogger logger = new();
        AuthoritativeWorld world = new(
            Seed,
            32f,
            0.0008f,
            30,
            repo,
            Substitute.For<ICharacterStore>(),
            new AuthoritativeWorldMultiplayerTests.RecordingOutboundSink(),
            entropy: TestGameplayEntropy.Create(Seed),
            logger: logger, time: new ManualClock());

        Func<Task> boot = () => world.InitializeFromStoreAsync();

        await boot.Should().NotThrowAsync("an unreadable row is dropped, never fatal");
        logger.Warnings.Should().HaveCount(2);
        logger.Warnings[0].Should().Contain("chunk (1, 0)").And.Contain("format 2 is not supported");
        logger.Warnings[1].Should().Contain("chunk (2, 0)");
    }

    [Fact]
    public async Task InitializeFromStoreAsync_RowsOfAnotherGeneratorVersion_AreSkippedWithOneWarning()
    {
        byte[][] rows = [Row(chunkX: 1), Row(chunkX: 2)];
        foreach (byte[] row in rows)
        {
            row[1] = ProceduralWorldGenerator.GeneratorVersion - 1;
            row[2] = 0;
        }

        IChunkDeltaStore repo = Substitute.For<IChunkDeltaStore>();
        repo.LoadAllAsync(Arg.Any<CancellationToken>()).Returns([Persisted(1, rows[0]), Persisted(2, rows[1])]);
        CapturingLogger logger = new();
        AuthoritativeWorld world = new(
            Seed,
            32f,
            0.0008f,
            30,
            repo,
            Substitute.For<ICharacterStore>(),
            new AuthoritativeWorldMultiplayerTests.RecordingOutboundSink(),
            entropy: TestGameplayEntropy.Create(Seed),
            logger: logger, time: new ManualClock());

        await world.InitializeFromStoreAsync();

        logger.Warnings.Should().ContainSingle().Which.Should().Contain("Skipped 2 stored chunk deltas");
    }

    private static byte[] Row(int chunkX)
    {
        ChunkDelta delta = new(chunkX, 0);
        delta.SetPropState(1, 1, PropDestructibility.Create(50f) with { CurrentDurability = 0f, IsDestroyed = true }, respawnAtTick: 0UL);
        return delta.Serialize(currentTick: 0UL);
    }

    private static ChunkDeltaRecord Persisted(int chunkX, byte[] payload) =>
        new(chunkX, 0, 1U, 0, payload, DateTimeOffset.UnixEpoch);

    private sealed class CapturingLogger : ILogger
    {
        public List<string> Warnings { get; } = [];

        public IDisposable? BeginScope<TState>(TState state)
            where TState : notnull => null;

        public bool IsEnabled(LogLevel logLevel) => true;

        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter)
        {
            if (logLevel == LogLevel.Warning)
            {
                this.Warnings.Add(formatter(state, exception));
            }
        }
    }
}
