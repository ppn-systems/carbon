// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Abstractions.World.Sinks;
using Carbon.Runtime.Composition.Parts;
using Carbon.Runtime.Networking;
using Carbon.Runtime.Networking.Sinks.Combat;
using Carbon.Runtime.Networking.Sinks.Commands;
using Carbon.Runtime.Networking.Sinks.Economy;
using Carbon.Runtime.Networking.Sinks.Environment;
using Carbon.Runtime.Networking.Sinks.Replication;
using Carbon.Runtime.Networking.Sinks.Social;
using Microsoft.Extensions.Logging;

namespace Carbon.Runtime.Composition.Steps;

/// <summary>Builds the way out to the players, before there is a world to use it.</summary>
internal static class WireStep
{
    /// <summary>Creates the registry, the sender and the sinks.</summary>
    public static ServerWire Create(ILoggerFactory loggers)
    {
        SessionTransportRegistry transports = new();
        StreamSender sender = new(transports, loggers.CreateLogger("Carbon.Host.Networking.StreamSender"));
        return new ServerWire(transports, sender, CreateSinks(sender, loggers.CreateLogger("Carbon.Host.Networking.DatagramSender")));
    }

    /// <summary>The sinks a world sends through, over the live connections of <paramref name="sender"/>.</summary>
    /// <param name="sender">The live connections.</param>
    /// <param name="datagramLogger">Datagram send failures.</param>
    public static WorldSinks CreateSinks(StreamSender sender, ILogger datagramLogger) => new()
    {
        Entities = new EntityReplicationSink(sender, new DatagramSender(datagramLogger, TimeProvider.System)),
        Mutations = new WorldMutationSink(sender),
        Combat = new CombatEventSink(sender),
        Statuses = new StatusEffectSink(sender),
        Players = new PlayerStateSink(sender),
        Fishing = new FishingSink(sender),
        Quests = new QuestSink(sender),
        Treasure = new TreasureSink(sender),
        Defences = new DefenceSink(sender),
        Rifts = new RiftSink(sender),
        Towers = new TowerSink(sender),
        Seasons = new SeasonSink(sender),
        Shrines = new ShrineSink(sender),
        Lightning = new LightningSink(sender),
        Commerce = new CommerceSink(sender),
        Furnaces = new FurnaceSink(sender),
        Chests = new ChestSink(sender),
        Trades = new PlayerTradeSink(sender),
        Duels = new DuelSink(sender),
        Pets = new PetSink(sender),
        GuildWars = new GuildWarSink(sender),
        WorldBoss = new WorldBossSink(sender),
        Chat = new ChatSink(sender),
        Commands = new CommandSink(sender),
        Environment = new WorldEnvironmentSink(sender),
        Codex = new CodexSink(sender),
    };
}
