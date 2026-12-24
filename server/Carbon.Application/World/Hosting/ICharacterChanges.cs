// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Application.World.Players;

namespace Carbon.Application.World.Hosting;

/// <summary>Records that a character changed, so it is saved and the views built on it refresh. Call under the world lock.</summary>
internal interface ICharacterChanges
{
    void MarkDirty(PlayerState state, bool inventoryChanged = true);

    /// <summary>The bag and a chunk row changed against each other, so they are saved together.</summary>
    void MarkExchanged(PlayerState state);
}
