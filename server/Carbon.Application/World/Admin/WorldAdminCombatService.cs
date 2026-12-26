// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Application.World.Death;
using Carbon.Simulation.World;
using Carbon.Application.World.StatusEffects;
using System;
using System.Globalization;
using Carbon.Abstractions.World.Admin;
using Carbon.Application.World.Hosting;
using Carbon.Application.World.Players;
using Carbon.Application.World.Water;
using Carbon.Combat.Statuses;
using Carbon.Combat.Statuses.Config;
using Carbon.Contracts.Common;
using Carbon.Simulation.ECS;
using Carbon.Simulation.ECS.Components;
using Carbon.Simulation.Networking;
using Carbon.Survival.Components;
using Carbon.Application.World.Creative;

namespace Carbon.Application.World.Admin;

/// <summary>
/// Tick-locked combat, creature spawning, vitals, and status-effect admin handler for <see cref="AuthoritativeWorld"/> (ADR-065).
/// </summary>
internal sealed class WorldAdminCombatService
{
    private readonly WorldSimulation _simulation;
    private readonly StatusEffectService _statusEffects;
    private readonly AdminTargets _targets;
    private readonly BoutExits _bouts;
    private readonly PlayerRevival _revival;
    private readonly ICharacterChanges _characters;
    private readonly CreativeModes _gameModes;

    public WorldAdminCombatService(
        WorldSimulation simulation,
        StatusEffectService statusEffects,
        AdminTargets targets,
        BoutExits bouts,
        PlayerRevival revival,
        ICharacterChanges characters,
        CreativeModes gameModes)
    {
        _simulation = simulation;
        _statusEffects = statusEffects;
        _targets = targets;
        _bouts = bouts;
        _revival = revival;
        _characters = characters;
        _gameModes = gameModes;
    }

    public WorldAdminOutcome HealPlayerLocked(WorldAdminRequest req)
    {
        if (!_targets.TryFindOutOfWarLocked(req, out PlayerState? target, out WorldAdminOutcome refusal))
        {
            return refusal;
        }

        _bouts.LeaveBout(target);
        if (target.IsDead)
        {
            _revival.Revive(target, teleportToSanctuary: false);
        }
        else
        {
            _simulation.Entities.SetHealth(target.Entity, new HealthComponent(target.Stats.MaxHealth, target.Stats.MaxHealth));
            _simulation.MarkDirty(target.Entity, EntityDirtyMask.Health);
            target.RefillVitals();
            OxygenService.RefillBreath(target);
            target.IsStatsDirty = true;
            _characters.MarkDirty(target, inventoryChanged: false);
        }

        return new WorldAdminOutcome(OpStatus.Ok, target.SourceCharacter.Name);
    }

    public WorldAdminOutcome FeedPlayerLocked(WorldAdminRequest req)
    {
        if (!_targets.TryFindOutOfWarLocked(req, out PlayerState? target, out WorldAdminOutcome refusal))
        {
            return refusal;
        }

        if (_simulation.Entities.HasComponent<NeedsComponent>(target.Entity))
        {
            ref NeedsComponent needs = ref _simulation.Entities.GetComponent<NeedsComponent>(target.Entity);
            needs.Food = needs.FoodMax;
            needs.Rest = needs.RestMax;
            needs.Malnutrition = 0f;
            needs.StarvationTimer = 0f;
            needs.Hunger = HungerState.Fed;
            needs.Fatigue = RestState.Rested;
        }

        target.IsStatsDirty = true;
        _characters.MarkDirty(target, inventoryChanged: false);
        return new WorldAdminOutcome(OpStatus.Ok, target.SourceCharacter.Name);
    }

    public WorldAdminOutcome ApplyStatusEffectLocked(WorldAdminRequest req)
    {
        PlayerState? target = _targets.ResolveTargetPlayerLocked(req.TargetConnectionId, req.ActorConnectionId);
        if (target is null || target.IsDead)
        {
            return WorldAdminOutcome.Failed(OpStatus.NotFound);
        }

        if (AdminTargets.RefuseWarFighter(target) is { } refused)
        {
            return refused;
        }

        if (!_statusEffects.Catalog.TryGetByKey(req.StringArg0.Trim(), out StatusEffectDefinition def))
        {
            return WorldAdminOutcome.Failed(OpStatus.Invalid, req.StringArg0);
        }

        _bouts.LeaveBout(target);

        float duration = req.FloatArg0 > 0f ? Math.Clamp(req.FloatArg0, 1f, 3600f) : 30f;
        byte level = (byte)Math.Clamp(req.IntArg0 <= 0L ? 1L : req.IntArg0, 1L, 10L);
        _ = _statusEffects.Apply(target.Entity, def, Entity.Null, StatusSource.None, 0, duration, level: level);
        target.StatusSyncedVersion = uint.MaxValue;
        target.IsPersistenceDirty = true;
        return new WorldAdminOutcome(
            OpStatus.Ok,
            target.SourceCharacter.Name,
            def.Key,
            duration.ToString("0", CultureInfo.InvariantCulture),
            level.ToString(CultureInfo.InvariantCulture));
    }

    public WorldAdminOutcome ClearStatusEffectsLocked(WorldAdminRequest req)
    {
        if (!_targets.TryFindOutOfWarLocked(req, out PlayerState? target, out WorldAdminOutcome refusal))
        {
            return refusal;
        }

        _bouts.LeaveBout(target);
        _statusEffects.Clear(target.Entity);
        target.StatusSyncedVersion = uint.MaxValue;
        target.IsPersistenceDirty = true;
        return new WorldAdminOutcome(OpStatus.Ok, target.SourceCharacter.Name);
    }

    public WorldAdminOutcome ToggleGodModeLocked(WorldAdminRequest req)
    {
        if (!_targets.TryFindOutOfWarLocked(req, out PlayerState? target, out WorldAdminOutcome refusal))
        {
            return refusal;
        }

        _bouts.LeaveBout(target);
        target.IsGodMode = req.IntArg0 < 0L ? !target.IsGodMode : req.BoolArg;
        return new WorldAdminOutcome(OpStatus.Ok, target.SourceCharacter.Name, Flag: target.IsGodMode);
    }

    // Taking a privilege back is refused to nobody and ends no duel: it is what the player may no longer have (ADR-137).
    public WorldAdminOutcome RevokePrivilegesLocked(WorldAdminRequest req)
    {
        PlayerState? target = _targets.ResolveTargetPlayerLocked(req.TargetConnectionId, req.ActorConnectionId);
        if (target is null)
        {
            return WorldAdminOutcome.Failed(OpStatus.NotFound);
        }

        if (req.IntArg0 != 0L)
        {
            target.IsGodMode = false;
        }

        if (req.IntArg1 != 0L && target.IsCreative)
        {
            _gameModes.SetCreativeLocked(target, false);
        }

        return new WorldAdminOutcome(OpStatus.Ok, target.SourceCharacter.Name);
    }

    public WorldAdminOutcome SetGameModeLocked(WorldAdminRequest req)
    {
        if (!_targets.TryFindOutOfWarLocked(req, out PlayerState? target, out WorldAdminOutcome refusal))
        {
            return refusal;
        }

        _bouts.LeaveBout(target);
        bool creative = req.IntArg0 != 0L || req.BoolArg;
        _gameModes.SetCreativeLocked(target, creative);
        return new WorldAdminOutcome(OpStatus.Ok, target.SourceCharacter.Name, Flag: creative);
    }
}
