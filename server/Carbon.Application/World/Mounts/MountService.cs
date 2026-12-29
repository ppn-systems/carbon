// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Application.World.Core;
using Carbon.Application.World.Players;
using Carbon.Application.World.Replication;
using Carbon.Application.World.StatusEffects;
using Carbon.Combat.Statuses;
using Carbon.Contracts.Common.Worlds;
using Carbon.Contracts.Social.Notices;
using Carbon.Items.Catalog;
using Carbon.Items.Containers;
using Carbon.Maps.Streaming;
using Carbon.Simulation.World;
using Carbon.Application.World.WorldChat;
using Carbon.Application.World.Actions;

namespace Carbon.Application.World.Mounts;

/// <summary>
/// Mounts (ADR-105). Whether a player is riding is derived from the server's own selected hotbar slot, the ground under
/// them and their status effects, never from anything the client says. Called only under the world lock.
/// </summary>
internal sealed class MountService : IMountRiding
{
    private const float MountWearPeriodSeconds = 60f;
    private const float DuelUnsaddledSeconds = 3600f;

    private readonly WorldSimulation _simulation;
    private readonly ChunkWorld2D _chunkWorld;
    private readonly StatusEffectService _statusEffects;
    private readonly BagReplicator _replicator;
    private readonly WorldTables _tables;
    private readonly WorldKind _worldKind;
    private readonly string _generatorKind;
    private readonly EquipmentWearService _wear;
    private readonly WorldChatService _notices;

    public MountService(
        WorldSimulation simulation,
        ChunkWorld2D chunkWorld,
        StatusEffectService statusEffects,
        BagReplicator replicator,
        WorldTables tables,
        WorldKind worldKind,
        string generatorKind,
        EquipmentWearService wear,
        WorldChatService notices)
    {
        _simulation = simulation;
        _chunkWorld = chunkWorld;
        _statusEffects = statusEffects;
        _replicator = replicator;
        _tables = tables;
        _worldKind = worldKind;
        _generatorKind = generatorKind;
        _wear = wear;
        _notices = notices;
    }

    // The speed of the mount being ridden; 0 on foot.
    public float MountSpeedLocked(PlayerState state)
    {
        if (state.IsDead || state.IsCreativeFlying || state.Bout is not null || !_simulation.Entities.HasTransform(state.Entity))
        {
            return 0f;
        }

        float speed = MountRules.SpeedOf(_tables.ItemRules, state.Inventory, state.Session.SelectedHotbarSlot);
        return speed > 0f &&
            !_statusEffects.HasActiveKey(state.Entity, MountRules.UnsaddledEffectKey) &&
            MountRules.AllowsRiding(_chunkWorld, _worldKind, _generatorKind, _simulation.Entities.GetTransform(state.Entity).Position)
                ? speed
                : 0f;
    }

    public bool IsRidingLocked(PlayerState state) => this.MountSpeedLocked(state) > 0f;

    // One tick under way: every full minute in the saddle wears the mount.
    public void StepMountWearLocked(PlayerState state, float dt)
    {
        state.MountMovingSeconds += dt;
        if (state.MountMovingSeconds < MountWearPeriodSeconds)
        {
            return;
        }

        state.MountMovingSeconds -= MountWearPeriodSeconds;
        ItemSlot held = state.Inventory.GetSlot(state.Session.SelectedHotbarSlot);
        if (_wear.WearActiveTool(state, in held, MountRules.WearPerMinute, out _))
        {
            _replicator.StageSlot(state, state.Session.SelectedHotbarSlot);
        }
    }

    // ADR-105 D5: no riding in a duel. The status shows everyone the fighter is on foot; the duel's end restores the
    // effects held before it, which removes it.
    public void UnsaddleForDuelLocked(PlayerState state)
    {
        if (MountRules.CarriesMount(_tables.ItemRules, state.Inventory))
        {
            _ = _statusEffects.Apply(state.Entity, MountRules.UnsaddledEffectKey, StatusSource.HeavyHit, durationSeconds: DuelUnsaddledSeconds);
        }
    }

    // ADR-105 D4: a hit that lands throws the rider. It also marks a player on foot who carries a mount, so nobody gets
    // on in the middle of a fight.
    public void UnsaddleOnHitLocked(PlayerState victim)
    {
        if (!MountRules.CarriesMount(_tables.ItemRules, victim.Inventory))
        {
            return;
        }

        bool thrown = this.IsRidingLocked(victim);
        _ = _statusEffects.Apply(victim.Entity, MountRules.UnsaddledEffectKey, StatusSource.HeavyHit);
        if (thrown)
        {
            _notices.QueueSystemNoticeLocked(victim.Session.ConnectionId, SystemNoticeKind.Unsaddled, []);
        }
    }
}
