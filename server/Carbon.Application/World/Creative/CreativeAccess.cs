// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Abstractions.Permissions;
using Carbon.Contracts.Common.Characters;
using Carbon.Contracts.Common.Sidecar;
using Carbon.Progression.Modes;

namespace Carbon.Application.World.Creative;

/// <summary>
/// The Creative Mode policy of one world (ADR-078): the singleplayer cheat lock, the world's mode and the roles, asked of
/// <see cref="CreativeModeRule"/>. Called under the world lock.
/// </summary>
internal sealed class CreativeAccess(
    bool singleplayerMode,
    GameMode worldMode,
    ISingleplayerCheatsOverride? cheats,
    IConnectionRoleTracker? roles)
{
    private GameMode _worldMode = worldMode;

    /// <summary>Gets whether the connection's player is a guest of a local world, who follows its mode.</summary>
    public bool IsGuest(ulong connectionId) => singleplayerMode && cheats?.IsOwner(connectionId) == false;

    /// <summary>Gets how a guest who flies or not stands in this world.</summary>
    public CreativeStanding OfGuest(bool wasFlying) => CreativeModeRule.OfGuest(_worldMode, wasFlying);

    /// <summary>Decides how an entering player stands.</summary>
    public CreativeStanding OnEntry(ulong connectionId, CharacterTraits saved)
    {
        if (this.IsGuest(connectionId))
        {
            return this.OfGuest((saved & CharacterTraits.CreativeFlying) != 0);
        }

        bool roleAllows = singleplayerMode || roles is null ||
            roles.ResolveConnectionRole(connectionId).HasPermission(CommandPermissions.GameMode);
        return CreativeModeRule.OnEntry(
            singleplayerMode, cheats?.IsSingleplayerAllowCheatsEnabled ?? false, _worldMode, roleAllows, saved);
    }

    /// <summary>Takes the world's mode and decides what the move of the lock does to its players.</summary>
    public CreativeChange OnChange(bool cheatsAllowed, GameMode worldMode, GameMode? requested)
    {
        _worldMode = worldMode;
        return CreativeModeRule.OnChange(cheatsAllowed, worldMode, requested);
    }
}
