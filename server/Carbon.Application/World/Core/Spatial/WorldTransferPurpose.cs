// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Application.World.Core.Spatial;

/// <summary>Why a player moves between worlds; it decides what the journey is allowed to do.</summary>
internal enum WorldTransferPurpose
{
    /// <summary>A cave or another exit the player stands at, answered by a reply.</summary>
    Portal,

    /// <summary>A waystone the player stands at, after its preparation (ADR-187).</summary>
    Waystone,

    /// <summary>A balloon the player stands at, after its preparation (ADR-187).</summary>
    Balloon,

    /// <summary>A recall to safety the server announces: the scroll, or the sanctuary after a death.</summary>
    Recall,

    /// <summary>An operator's command.</summary>
    Operator,

    /// <summary>The guild war: the only way onto the battlefield and off it (ADR-097).</summary>
    War,

    /// <summary>The Tower Keeper, or the way back from the tower (ADR-095).</summary>
    Tower,

    /// <summary>The Rift Keeper's offer, or the way back from a rift (ADR-106).</summary>
    Rift,
}
