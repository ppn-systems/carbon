// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Contracts.Entities;
using Carbon.Desktop.Abstractions.World.Pets;

namespace Carbon.Desktop.Networking.Session;

public sealed partial class MultiplayerSession
{
    /// <inheritdoc/>
    public PetView Pets => _pets.Current;

    /// <inheritdoc/>
    public bool TrySendPetCommand(PetAction action, byte slot, byte bagSlot) => _pets.TrySend(action, slot, bagSlot);
}
