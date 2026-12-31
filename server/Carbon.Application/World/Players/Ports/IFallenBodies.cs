// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;

namespace Carbon.Application.World.Players.Ports;

/// <summary>The body of a fallen player in the world. Call under the world lock.</summary>
internal interface IFallenBodies
{
    /// <summary>Lays the victim down where they fell.</summary>
    void LayDownLocked(PlayerState victim);

    /// <summary>Takes the body up and stands the player at the position.</summary>
    void LetGoLocked(PlayerState victim, Vector2 position);
}
