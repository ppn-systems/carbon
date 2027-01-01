// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Abstractions.World.Sinks;
using Carbon.Hosting.Networking;
using Carbon.Hosting.Networking.Sinks.Combat;
using Carbon.Hosting.Networking.Sinks.Commands;
using Carbon.Hosting.Networking.Sinks.Economy;
using Carbon.Hosting.Networking.Sinks.Environment;
using Carbon.Hosting.Networking.Sinks.Replication;
using Carbon.Hosting.Networking.Sinks.Social;
using Microsoft.Extensions.Logging;

namespace Carbon.Hosting.Composition.Steps;

/// <summary>Builds the way out to the players, before there is a world to use it.</summary>
internal static class WireStep
{
    /// <summary>Creates the registry, the sender and the sinks.</summary>
    public static HostWire Create(ILoggerFactory loggers)
    {
        SessionTransportRegistry transports = new();
        StreamSender sender = new(transports, loggers.CreateLogger("Carbon.Host.Networking.StreamSender"));
        return new HostWire(transports, sender, CreateSinks(sender, loggers.CreateLogger("Carbon.Host.Networking.DatagramSender")));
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
        Fishing = new FishingOutboundSink(sender),
        Quests = new QuestOutboundSink(sender),
        Treasure = new TreasureOutboundSink(sender),
        Defences = new DefenceOutboundSink(sender),
        Rifts = new RiftOutboundSink(sender),
        Towers = new TowerOutboundSink(sender),
        Seasons = new SeasonOutboundSink(sender),
        Shrines = new ShrineOutboundSink(sender),
        Lightning = new LightningOutboundSink(sender),
        Commerce = new CommerceOutboundSink(sender),
        Furnaces = new FurnaceOutboundSink(sender),
        Chests = new ChestOutboundSink(sender),
        Trades = new PlayerTradeOutboundSink(sender),
        Duels = new DuelOutboundSink(sender),
        Pets = new PetOutboundSink(sender),
        GuildWars = new GuildWarOutboundSink(sender),
        WorldBoss = new WorldBossOutboundSink(sender),
        Chat = new ChatOutboundSink(sender),
        Commands = new CommandOutboundSink(sender),
        Environment = new WorldEnvironmentSink(sender),
        Codex = new CodexOutboundSink(sender),
    };
}
