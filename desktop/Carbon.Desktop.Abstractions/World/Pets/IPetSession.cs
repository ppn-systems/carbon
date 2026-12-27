// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Contracts.Entities.Pets;

namespace Carbon.Desktop.Abstractions.World.Pets;

/// <summary>The character's pets.</summary>
public interface IPetSession
{
    /// <summary>Gets the pets as the server last described them.</summary>
    PetView View { get; }

    /// <summary>Asks the server for something of a pet.</summary>
    /// <param name="action">What.</param>
    /// <param name="slot">Which pet.</param>
    /// <param name="bagSlot">The bag slot used, when the action takes one.</param>
    /// <returns><see langword="false"/> when the request could not be sent.</returns>
    bool TrySend(PetAction action, byte slot, byte bagSlot);
}
