// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Abstractions.World.Lifecycle;
using Carbon.Application.Identity.Guests;
using Carbon.Application.Permissions;
using Carbon.Application.World;
using Carbon.Application.World.Core.Text;
using Carbon.Application.World.Entropy;
using Carbon.Application.World.Hosting;
using Carbon.Host.Configuration;

namespace Carbon.Host.Composition;

/// <summary>The worlds, and what they were born with that the services around them share.</summary>
internal sealed record HostWorlds
{
    public required WorldDirectory Directory { get; init; }

    public required SharedWorldState Shared { get; init; }

    public required Lifecycle.Singleplayer.OwnerLifeEndTracker OwnerEnd { get; init; }

    public required ShutdownDoors Doors { get; init; }

    /// <summary>Gets who may sign in from where (ADR-203).</summary>
    public required WorldDoor Door { get; init; }

    /// <summary>Gets the places of a local world's guests.</summary>
    public required GuestSeats Seats { get; init; }

    public required ChatProfanityMask NameMask { get; init; }

    public required RoleCommandAuthorization Authorization { get; init; }

    public required ConnectionRoleTracker Roles { get; init; }

    public required HostWire Wire { get; init; }

    /// <summary>Gets what gameplay rolls are keyed with (ADR-026).</summary>
    public required GameplayEntropy Entropy { get; init; }

    /// <summary>Gets the config whose reloads reach the worlds.</summary>
    public required GameConfigStore Config { get; init; }
}
