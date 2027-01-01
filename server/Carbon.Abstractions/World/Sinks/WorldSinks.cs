// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Abstractions.Chat;
using Carbon.Abstractions.Commands;
using Carbon.Abstractions.World.Sinks.Combat;
using Carbon.Abstractions.World.Sinks.Economy;
using Carbon.Abstractions.World.Sinks.Environment;

namespace Carbon.Abstractions.World.Sinks;

/// <summary>The outbound sinks a world sends through. A service takes the one it calls, never the record.</summary>
public sealed record WorldSinks
{
    /// <summary>Gets the sink of: spawns, despawns, movement and worn gear.</summary>
    public required IEntityReplicationSink Entities { get; init; }

    /// <summary>Gets the sink of: changes of the map.</summary>
    public required IWorldMutationSink Mutations { get; init; }

    /// <summary>Gets the sink of: hits, casts and attack phases.</summary>
    public required ICombatEventSink Combat { get; init; }

    /// <summary>Gets the sink of: status effects.</summary>
    public required IStatusEffectSink Statuses { get; init; }

    /// <summary>Gets the sink of: what one player's own state shows.</summary>
    public required IPlayerStateSink Players { get; init; }

    /// <summary>Gets the sink of: fishing casts.</summary>
    public required IFishingSink Fishing { get; init; }

    /// <summary>Gets the sink of: the quest chain.</summary>
    public required IQuestSink Quests { get; init; }

    /// <summary>Gets the sink of: treasure hunts.</summary>
    public required ITreasureSink Treasure { get; init; }

    /// <summary>Gets the sink of: base defence.</summary>
    public required IDefenceSink Defences { get; init; }

    /// <summary>Gets the sink of: rifts.</summary>
    public required IRiftSink Rifts { get; init; }

    /// <summary>Gets the sink of: the tower.</summary>
    public required ITowerSink Towers { get; init; }

    /// <summary>Gets the sink of: seasons.</summary>
    public required ISeasonSink Seasons { get; init; }

    /// <summary>Gets the sink of: shrines.</summary>
    public required IShrineSink Shrines { get; init; }

    /// <summary>Gets the sink of: lightning warnings.</summary>
    public required ILightningSink Lightning { get; init; }

    /// <summary>Gets the sink of: wallets, traders and forge news.</summary>
    public required ICommerceSink Commerce { get; init; }

    /// <summary>Gets the sink of: furnace windows.</summary>
    public required IFurnaceSink Furnaces { get; init; }

    /// <summary>Gets the sink of: chest windows and storage.</summary>
    public required IChestSink Chests { get; init; }

    /// <summary>Gets the sink of: trades between players.</summary>
    public required IPlayerTradeSink Trades { get; init; }

    /// <summary>Gets the sink of: duels.</summary>
    public required IDuelSink Duels { get; init; }

    /// <summary>Gets the sink of: pets.</summary>
    public required IPetSink Pets { get; init; }

    /// <summary>Gets the sink of: guild wars.</summary>
    public required IGuildWarSink GuildWars { get; init; }

    /// <summary>Gets the sink of: the world boss.</summary>
    public required IWorldBossSink WorldBoss { get; init; }

    /// <summary>Gets the sink of: chat and notices.</summary>
    public required IChatSink Chat { get; init; }

    /// <summary>Gets the sink of: command trees and feedback.</summary>
    public required ICommandSink Commands { get; init; }

    /// <summary>Gets the sink of: the sky and zone transfers.</summary>
    public required IWorldEnvironmentSink Environment { get; init; }

    /// <summary>Gets the sink of: the codex.</summary>
    public required ICodexSink Codex { get; init; }
}
