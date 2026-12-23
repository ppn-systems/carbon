// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;
using System.Numerics;
using Carbon.Application.World.Actors;
using Carbon.Application.World.Players;
using Carbon.Application.World.Replication;
using Carbon.Application.World.StatusEffects;
using Carbon.Contracts.Common;
using Carbon.Creatures;
using Carbon.Creatures.Definitions;
using Carbon.Items.Catalog;
using Carbon.Items.Containers;
using Carbon.Maps.Streaming;
using Carbon.Simulation.World;
using Carbon.Progression.Config;

namespace Carbon.Application.World.Admin;

/// <summary>
/// Internal locked-tick host contract exposing only the world services needed by <c>WorldAdmin*</c> handlers (ISP / DDD).
/// All members execute on the authoritative world simulation thread while the world lock is held.
/// </summary>
internal interface IWorldAdminContext
{
    string WorldId { get; }

    float TileSize { get; }

    ulong CurrentTick { get; }

    ushort TickRate { get; }

    uint MonsterLayer { get; }

    uint PlayerLayer { get; }

    WorldSimulation Simulation { get; }

    ChunkWorld2D ChunkWorld { get; }

    PlayerRegistry Players { get; }

    Dictionary<ulong, NpcActorProfile> ActorsByNetworkId { get; }

    MonsterCatalog CreatureCatalog { get; }

    CreatureSystems Creatures { get; }

    StatusEffectService StatusEffects { get; }

    OutboundTickBuffer Outbound { get; }

    WorldEnvironmentState Environment { get; }

    ItemRules ItemRules { get; }

    ProgressionConfig Progression { get; }

    PlayerState? ResolveTargetPlayerLocked(ulong targetConnId, ulong actorConnId);

    void StageLevelChangeLocked(PlayerState state);

    void TeleportPlayerLocked(PlayerState target, Vector2 destWorldPos);

    void SpawnGroundLootLocked(Vector2 pos, in ItemSlot slot);

    void MarkCharacterDirtyLocked(PlayerState state, bool inventoryChanged);

    void RecomputeDerivedStatsLocked(PlayerState state);

    void EnqueueStatsSyncLocked(PlayerState state, bool leveledUp);

    void EnqueueEquipmentBroadcastLocked(PlayerState state, Vector2 pos);

    void QueueCombatHitLocked(Vector2 pos, ulong attackerNetId, ulong victimNetId, float damage, float remainingHp, bool isCrit, bool isKill);

    /// <summary>Calls off the player's duel, restoring both fighters, before a command changes them (ADR-084).</summary>
    void CancelDuelLocked(PlayerState state);

    void KillPlayerLocked(PlayerState victim, ulong killerNetId, Vector2 pos, DeathCause cause);

    void RespawnLocked(PlayerState target, bool teleportToSanctuary);

    void SetPlayerCreativeModeLocked(PlayerState target, bool creative);

    void GrantPowerAndPotentialLocked(PlayerState target, ulong amount);
}
