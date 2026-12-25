// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Abstractions.Permissions;
using Carbon.Contracts.Common;
using Carbon.Progression.Modes;

namespace Carbon.Application.World.Creative;

/// <summary>
/// The Creative Mode policy of one world (ADR-078): the singleplayer cheat lock, the world's mode and the roles, asked of
/// <see cref="CreativeModeRule"/>. Called under the world lock.
/// </summary>
internal sealed class CreativeAccess
{
    private bool _singleplayerMode;
    private GameMode _worldMode = GameMode.Survival;
    private ISingleplayerCheatsOverride? _cheats;
    private IConnectionRoleTracker? _roles;

    /// <summary>Binds the collaborators of the policy.</summary>
    public void Configure(bool singleplayerMode, GameMode worldMode, ISingleplayerCheatsOverride? cheats, IConnectionRoleTracker? roles)
    {
        _singleplayerMode = singleplayerMode;
        _worldMode = worldMode;
        _cheats = cheats;
        _roles = roles;
    }

    /// <summary>Decides how an entering player stands.</summary>
    public CreativeStanding OnEntry(ulong connectionId, CharacterTraits saved)
    {
        bool roleAllows = _singleplayerMode || _roles is null ||
            _roles.ResolveConnectionRole(connectionId).HasPermission(CommandPermissions.GameMode);
        return CreativeModeRule.OnEntry(
            _singleplayerMode, _cheats?.IsSingleplayerAllowCheatsEnabled ?? false, _worldMode, roleAllows, saved);
    }

    /// <summary>Takes the world's mode and decides what the move of the lock does to its players.</summary>
    public CreativeChange OnChange(bool cheatsAllowed, GameMode worldMode, GameMode? requested)
    {
        _worldMode = worldMode;
        return CreativeModeRule.OnChange(cheatsAllowed, worldMode, requested);
    }
}
