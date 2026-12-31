// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Application.World.Core;
using Carbon.Application.World.Gear;
using Carbon.Application.World.Players;
using Carbon.Application.World.Players.Ports;
using Carbon.Application.World.Replication;
using Carbon.Application.World.StatusEffects;
using Carbon.Items.Catalog;
using Carbon.Items.Containers;
using Carbon.Maps.Streaming;
using Carbon.Simulation.World;

namespace Carbon.Application.World.Mounts;

/// <summary>
/// Mounts (ADR-105). Whether a player is riding is derived from the server's own selected hotbar slot, the ground under
/// them and their status effects, never from anything the client says. Called only under the world lock.
/// </summary>
internal sealed class MountService : IMountRiding
{
    private const float MountWearPeriodSeconds = 60f;

    private readonly WorldSimulation _simulation;
    private readonly ChunkWorld2D _chunkWorld;
    private readonly StatusEffectService _statusEffects;
    private readonly BagReplicator _replicator;
    private readonly WorldTables _tables;
    private readonly WorldTraits _traits;
    private readonly EquipmentWearService _wear;

    public MountService(
        WorldSimulation simulation,
        ChunkWorld2D chunkWorld,
        StatusEffectService statusEffects,
        BagReplicator replicator,
        WorldTables tables,
        WorldTraits traits,
        EquipmentWearService wear)
    {
        _simulation = simulation;
        _chunkWorld = chunkWorld;
        _statusEffects = statusEffects;
        _replicator = replicator;
        _tables = tables;
        _traits = traits;
        _wear = wear;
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
            MountRules.AllowsRiding(_chunkWorld, _traits.Kind, _traits.GeneratorKind, _simulation.Entities.GetTransform(state.Entity).Position)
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
}
