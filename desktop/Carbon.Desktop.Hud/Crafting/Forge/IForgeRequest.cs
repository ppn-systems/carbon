// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.Abstractions.World.Crafting;

namespace Carbon.Desktop.Hud.Crafting.Forge;

/// <summary>What a press on the forge window asks the server for.</summary>
internal interface IForgeRequest
{
    /// <summary>Sends the request, and says whether it went out.</summary>
    bool TrySend(IForgeSession forge);
}
