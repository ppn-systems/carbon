// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Abstractions.World.Admin;
using Carbon.Application.World.Creative;
using Carbon.Application.World.Players;
using Carbon.Contracts.Common;

namespace Carbon.Application.World.Admin;

/// <summary>An operator gives and takes back god mode and the game mode. Call under the world lock.</summary>
internal sealed class AdminPrivileges(AdminTargets targets, BoutExits bouts, CreativeModes gameModes)
{
    public WorldAdminOutcome ToggleGodModeLocked(WorldAdminRequest req)
    {
        if (!targets.TryFindOutOfWarLocked(req, out PlayerState? target, out WorldAdminOutcome refusal))
        {
            return refusal;
        }

        bouts.LeaveBout(target);
        target.IsGodMode = req.IntArg0 < 0L ? !target.IsGodMode : req.BoolArg;
        return new WorldAdminOutcome(OpStatus.Ok, target.SourceCharacter.Name, Flag: target.IsGodMode);
    }

    public WorldAdminOutcome SetGameModeLocked(WorldAdminRequest req)
    {
        if (!targets.TryFindOutOfWarLocked(req, out PlayerState? target, out WorldAdminOutcome refusal))
        {
            return refusal;
        }

        bouts.LeaveBout(target);
        bool creative = req.IntArg0 != 0L || req.BoolArg;
        gameModes.SetCreativeLocked(target, creative);
        return new WorldAdminOutcome(OpStatus.Ok, target.SourceCharacter.Name, Flag: creative);
    }

    // Taking a privilege back is refused to nobody and ends no duel: it is what the player may no longer have (ADR-137).
    public WorldAdminOutcome RevokePrivilegesLocked(WorldAdminRequest req)
    {
        PlayerState? target = targets.ResolveTargetPlayerLocked(req.TargetConnectionId, req.ActorConnectionId);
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
            gameModes.SetCreativeLocked(target, false);
        }

        return new WorldAdminOutcome(OpStatus.Ok, target.SourceCharacter.Name);
    }
}
