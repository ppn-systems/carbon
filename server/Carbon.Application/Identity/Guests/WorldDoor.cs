// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Concurrent;
using Carbon.Abstractions.Identity;
using Carbon.Primitives.Net;

namespace Carbon.Application.Identity.Guests;

/// <summary>
/// The door of a server (ADR-203). A public server has none; the door of a local world starts shut and keeps out, until it
/// is opened again, every address that was sent away.
/// </summary>
/// <param name="localWorld">Whether this server is a local world.</param>
/// <param name="ownerName">The name of the owner's account of a local world.</param>
public sealed class WorldDoor(bool localWorld, string ownerName = WorldDoor.LocalOwnerName) : IWorldDoor
{
    /// <summary>What the only account of a local world is called.</summary>
    public const string LocalOwnerName = "local";

    private readonly ConcurrentDictionary<string, byte> _barred = new(StringComparer.Ordinal);
    private volatile bool _open;

    /// <summary>Gets the door of a public server.</summary>
    public static WorldDoor Public() => new(localWorld: false);

    /// <inheritdoc/>
    public bool IsLocalWorld => localWorld;

    /// <inheritdoc/>
    public bool IsOpen => _open;

    /// <inheritdoc/>
    public bool AdmitsGuests => !localWorld || _open;

    /// <inheritdoc/>
    public bool IsOwnerName(string? username) =>
        localWorld && username is not null && username.AsSpan().Trim().Equals(ownerName, StringComparison.OrdinalIgnoreCase);

    /// <inheritdoc/>
    public bool IsOwnMachine(string? address) => AddressOriginRule.Of(address) == AddressOrigin.ThisMachine;

    /// <inheritdoc/>
    public bool Admits(string? address)
    {
        if (!localWorld)
        {
            return true;
        }

        AddressOrigin origin = AddressOriginRule.Of(address);
        if (origin == AddressOrigin.ThisMachine)
        {
            return true;
        }

        return _open
            && origin is not (AddressOrigin.Unreadable or AddressOrigin.Elsewhere)
            && !_barred.ContainsKey(address!);
    }

    /// <summary>Lets the near networks in, those sent away before among them.</summary>
    public void Open()
    {
        _barred.Clear();
        _open = localWorld;
    }

    /// <summary>Shuts the door to everyone but the machine itself.</summary>
    public void Shut() => _open = false;

    /// <summary>Keeps <paramref name="address"/> out until the door is opened anew; the machine itself is never kept out.</summary>
    public void Bar(string? address)
    {
        if (address is not null && !this.IsOwnMachine(address))
        {
            _ = _barred.TryAdd(address, 0);
        }
    }
}
