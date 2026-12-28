// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Abstractions.Identity;

/// <summary>
/// Who may sign in to this server from where (ADR-064, ADR-203). A public server admits everyone; a local world admits its
/// own machine and, while its owner holds it open, the networks near it.
/// </summary>
public interface IWorldDoor
{
    /// <summary>Gets a value indicating whether this server is somebody's local world.</summary>
    bool IsLocalWorld { get; }

    /// <summary>Gets a value indicating whether the owner of a local world lets friends in now.</summary>
    bool IsOpen { get; }

    /// <summary>Gets a value indicating whether anyone but the owner may come in: always, unless a local world is shut.</summary>
    bool AdmitsGuests { get; }

    /// <summary>Gets whether <paramref name="username"/> names the owner's account of a local world, however it is cased.</summary>
    bool IsOwnerName(string? username);

    /// <summary>Gets whether <paramref name="address"/> is the machine this server runs on.</summary>
    bool IsOwnMachine(string? address);

    /// <summary>Gets whether anything may be asked about an account from <paramref name="address"/>.</summary>
    bool Admits(string? address);
}
