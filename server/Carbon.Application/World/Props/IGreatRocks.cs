// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Application.World.Players;

namespace Carbon.Application.World.Props;

/// <summary>What a great rock holds besides its stone (ADR-228 D2).</summary>
internal interface IGreatRocks
{
    /// <summary>The great rock on a tile broke; <paramref name="breaker"/> is <see langword="null"/> when they are gone.</summary>
    void Opened(PlayerState? breaker, int tileX, int tileY);
}
