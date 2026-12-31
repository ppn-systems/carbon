// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;

namespace Carbon.Application.World.Players.Ports;

/// <summary>What fills the ground around a player.</summary>
internal interface IGroundPopulation
{
    /// <summary>Populates the surroundings of the position.</summary>
    void PopulateAround(Vector2 worldPos);
}
