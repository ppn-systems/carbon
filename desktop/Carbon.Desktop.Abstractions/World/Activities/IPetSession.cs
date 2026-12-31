// Copyright (c) 2026 PPN Systems. All rights reserved.


namespace Carbon.Desktop.Abstractions.World.Activities;

/// <summary>The character's pets.</summary>
public interface IPetSession
{
    /// <summary>Gets the pets as the server last described them.</summary>
    PetView View { get; }

    /// <summary>Makes the pet of a stable slot follow.</summary>
    bool TrySummon(byte slot);

    /// <summary>Puts the following pet away.</summary>
    bool TryDismiss();

    /// <summary>Feeds the pet of a stable slot the food in a bag slot.</summary>
    bool TryFeed(byte slot, byte bagSlot);

    /// <summary>Releases the pet of a stable slot.</summary>
    bool TryRelease(byte slot);
}
