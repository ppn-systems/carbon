// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Abstractions.World;
using Carbon.Application.Chat;
using Carbon.Application.Permissions;
using Carbon.Application.World;
using Carbon.Application.World.Entropy;
using Carbon.Application.World.Hosting;
using Carbon.Infrastructure.Config;

namespace Carbon.Host.Composition;

/// <summary>The worlds, and what they were born with that the services around them share.</summary>
internal sealed record HostWorlds
{
    public required WorldDirectory Directory { get; init; }

    public required SharedWorldState Shared { get; init; }

    public required Lifecycle.OwnerEnd OwnerEnd { get; init; }

    public required ShutdownDoors Doors { get; init; }

    public required ChatProfanityMask NameMask { get; init; }

    public required RoleCommandAuthorization Authorization { get; init; }

    public required ConnectionRoleTracker Roles { get; init; }

    public required HostWire Wire { get; init; }

    /// <summary>Gets what gameplay rolls are keyed with (ADR-026).</summary>
    public required GameplayEntropy Entropy { get; init; }

    /// <summary>Gets the config whose reloads reach the worlds.</summary>
    public required GameConfigStore Config { get; init; }
}
