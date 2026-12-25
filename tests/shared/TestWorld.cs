// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Abstractions.Persistence;
using Carbon.Abstractions.World.Sinks;
using Carbon.Application.World;
using Carbon.Maps.Worlds;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;

namespace Carbon.Testing;

/// <summary>Worlds built from <see cref="AuthoritativeWorldDependencies"/> with what a test needs filled in.</summary>
internal static class TestWorld
{
    /// <summary>The ticks in a second of every world a test builds.</summary>
    public const int TickRate = 30;

    /// <summary>The time one tick of such a world takes.</summary>
    public static readonly TimeSpan TickStep = TimeSpan.FromTicks(TimeSpan.TicksPerSecond / TickRate);

    /// <summary>
    /// The overworld of the shipped catalog at 30 Hz, with stores that keep nothing and no log. A test changes what it
    /// cares about with a <c>with</c> expression.
    /// </summary>
    public static AuthoritativeWorldDependencies Dependencies(IWorldOutboundSink outbound) => new()
    {
        WorldSeed = 1337UL,
        TileSize = 32f,
        Frequency = 0.0008f,
        TickRate = TickRate,
        ChunkDeltaStore = Substitute.For<IChunkDeltaStore>(),
        CharacterStore = Substitute.For<ICharacterStore>(),
        OutboundSink = outbound,
        Logger = NullLogger.Instance,
        Time = new ManualClock(),
    };

    /// <summary>The same for one world of a catalog.</summary>
    public static AuthoritativeWorldDependencies Dependencies(WorldTemplate template, IWorldOutboundSink outbound) =>
        Dependencies(outbound) with
        {
            WorldId = template.WorldId,
            WorldKind = template.WorldKind,
            GeneratorKind = template.GeneratorKind,
            WorldSeed = template.WorldSeed,
            TileSize = template.TileSize,
            Frequency = template.Frequency,
        };

    /// <summary>One world.</summary>
    public static AuthoritativeWorld Create(
        IWorldOutboundSink outbound, Func<AuthoritativeWorldDependencies, AuthoritativeWorldDependencies> configure) =>
        new(configure(Dependencies(outbound)));

    /// <summary>Every world of the shipped catalog.</summary>
    public static WorldDirectory CreateDirectory(
        IWorldOutboundSink outbound, Func<AuthoritativeWorldDependencies, AuthoritativeWorldDependencies> configure) =>
        new(WorldTemplateCatalog.LoadEmbedded(), template => configure(Dependencies(template, outbound)));
}
