// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Threading;
using System.Threading.Tasks;
using Carbon.Abstractions.Permissions;
using Carbon.Abstractions.World.Admin;
using Nalix.Rbac.Roles;

namespace Carbon.Application.Commands.Moderation;

/// <summary>Takes from a signed-in player what their role no longer carries: god mode, creative mode and flight (ADR-137).</summary>
internal sealed class LostPrivileges(IConnectionRoleTracker roleTracker, IWorldAdminService world)
{
    public async Task EndAsync(ulong actorConnectionId, ulong connectionId, CancellationToken ct)
    {
        CompiledRole role = roleTracker.ResolveConnectionRole(connectionId);
        bool godMode = !role.HasGrant(CommandPermissions.God);
        bool creative = !role.HasGrant(CommandPermissions.GameMode);
        if (godMode || creative)
        {
            _ = await world.SubmitAdminActionAsync(
                new WorldAdminRequest(
                    WorldAdminActionKind.RevokePrivileges,
                    actorConnectionId,
                    TargetConnectionId: connectionId,
                    IntArg0: godMode ? 1L : 0L,
                    IntArg1: creative ? 1L : 0L),
                ct: ct).ConfigureAwait(false);
        }
    }
}
