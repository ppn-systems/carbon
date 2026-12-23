// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Desktop.Abstractions.World.Pets;

/// <summary>Read-only query port for the player's pets (ADR-104).</summary>
public interface IWorldPetView
{
    /// <summary>Gets the latest pushed stable.</summary>
    PetView Pets => PetView.Empty;
}
