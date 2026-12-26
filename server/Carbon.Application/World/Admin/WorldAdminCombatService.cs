// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Abstractions.World.Admin;
using Carbon.Application.World.Players;
using Carbon.Contracts.Common;
using Carbon.Application.World.Creative;

namespace Carbon.Application.World.Admin;

/// <summary>
/// Tick-locked combat, creature spawning, vitals, and status-effect admin handler for <see cref="AuthoritativeWorld"/> (ADR-065).
/// </summary>
internal sealed class WorldAdminCombatService
{
    private readonly AdminTargets _targets;
    private readonly BoutExits _bouts;
    private readonly CreativeModes _gameModes;

    public WorldAdminCombatService(
        AdminTargets targets,
        BoutExits bouts,
        CreativeModes gameModes)
    {
        _targets = targets;
        _bouts = bouts;
        _gameModes = gameModes;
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
