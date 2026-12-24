// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Application.World.Players;

namespace Carbon.Application.World.Hosting;

/// <summary>Switches a player between survival and creative mode. Call under the world lock.</summary>
internal interface IGameModes
{
    void SetCreative(PlayerState state, bool creative);
}
