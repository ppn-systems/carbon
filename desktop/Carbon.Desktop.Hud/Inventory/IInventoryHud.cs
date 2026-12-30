// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.Abstractions.Configuration.Profiles;

namespace Carbon.Desktop.Hud.Inventory;

/// <summary>What the inventory window reads of the HUD.</summary>
/// <remarks>
/// No move was right: the state that answers holds what every feature shows, so it cannot stand below any of them.
/// </remarks>
internal interface IInventoryHud
{
    /// <summary>Gets the character's pins and favourites.</summary>
    CharacterMarks Marks { get; }

    /// <summary>Gets whether the character plays in creative mode.</summary>
    bool IsCreativeMode { get; }

    /// <summary>Gets whether the pointer's button is held.</summary>
    bool PointerDown { get; }
}
