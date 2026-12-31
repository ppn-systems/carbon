// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Globalization;
using Carbon.Abstractions.World.Admin;
using Carbon.Application.World.Players;
using Carbon.Application.World.StatusEffects;
using Carbon.Combat.Statuses;
using Carbon.Combat.Statuses.Config;
using Carbon.Contracts.Common;
using Carbon.Simulation.ECS;

namespace Carbon.Application.World.Admin.Acts;

/// <summary>An operator gives and clears status effects. Call under the world lock.</summary>
internal sealed class AdminStatusEffects(AdminTargets targets, StatusEffectService statusEffects, BoutExits bouts) : IAdminAct
{
    public ReadOnlySpan<WorldAdminActionKind> Kinds => [WorldAdminActionKind.ApplyStatusEffect, WorldAdminActionKind.ClearStatusEffects];

    public WorldAdminOutcome RunLocked(WorldAdminRequest request) =>
        request.Kind == WorldAdminActionKind.ApplyStatusEffect ? this.ApplyStatusEffectLocked(request)
        : this.ClearStatusEffectsLocked(request);

    // The dead and an unknown effect are refused before a bout is ended.
    private WorldAdminOutcome ApplyStatusEffectLocked(WorldAdminRequest req)
    {
        PlayerState? target = targets.ResolveTargetPlayerLocked(req.TargetConnectionId, req.ActorConnectionId);
        if (target is null || target.IsDead)
        {
            return WorldAdminOutcome.Failed(OpStatus.NotFound);
        }

        if (AdminTargets.RefuseWarFighter(target) is { } refused)
        {
            return refused;
        }

        if (!statusEffects.Catalog.TryGetByKey(req.StringArg0.Trim(), out StatusEffectDefinition def))
        {
            return WorldAdminOutcome.Failed(OpStatus.Invalid, req.StringArg0);
        }

        bouts.LeaveBout(target);

        float duration = req.FloatArg0 > 0f ? Math.Clamp(req.FloatArg0, 1f, 3600f) : 30f;
        byte level = (byte)Math.Clamp(req.IntArg0 <= 0L ? 1L : req.IntArg0, 1L, 10L);
        _ = statusEffects.Apply(target.Entity, def, Entity.Null, StatusSource.None, 0, duration, level: level);
        target.StatusSyncedVersion = uint.MaxValue;
        target.IsPersistenceDirty = true;
        return new WorldAdminOutcome(
            OpStatus.Ok,
            target.SourceCharacter.Name,
            def.Key,
            duration.ToString("0", CultureInfo.InvariantCulture),
            level.ToString(CultureInfo.InvariantCulture));
    }

    private WorldAdminOutcome ClearStatusEffectsLocked(WorldAdminRequest req)
    {
        if (!targets.TryFindOutOfWarLocked(req, out PlayerState? target, out WorldAdminOutcome refusal))
        {
            return refusal;
        }

        bouts.LeaveBout(target);
        statusEffects.Clear(target.Entity);
        target.StatusSyncedVersion = uint.MaxValue;
        target.IsPersistenceDirty = true;
        return new WorldAdminOutcome(OpStatus.Ok, target.SourceCharacter.Name);
    }
}
