// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;

namespace Carbon.Creatures.Spawning;

/// <summary>Where the world's boss lairs are (ADR-032 D15): at most one per lair cell, fixed by world data.</summary>
public interface ILairSource
{
    /// <summary>Gets the width of a lair cell in world units.</summary>
    float CellSize { get; }

    /// <summary>Gets the width of a terrain chunk in world units (a fight in the boss's chunk keeps it in the world).</summary>
    float ChunkSize { get; }

    /// <summary>
    /// Finds the lair of a cell, if it has one. Called when a scan first reaches the cell and again before each rise, so a
    /// source whose ground can be built on answers with the place that is free now.
    /// </summary>
    /// <param name="cellX">Lair cell X.</param>
    /// <param name="cellY">Lair cell Y.</param>
    /// <param name="anchor">The lair's anchor in world units.</param>
    /// <returns><see langword="true"/> when the cell holds a lair.</returns>
    bool TryGetLair(int cellX, int cellY, out Vector2 anchor);

    /// <summary>
    /// Tells the source that a scan may soon reach a cell, so that it can work out in the background what
    /// <see cref="TryGetLair"/> will need. Changes no answer. Called at every scan while a player is that near.
    /// </summary>
    /// <param name="cellX">Lair cell X.</param>
    /// <param name="cellY">Lair cell Y.</param>
    void Prepare(int cellX, int cellY);

    /// <summary>
    /// Whether <see cref="TryGetLair"/> can answer for a cell without searching. A scan leaves a cell that is not known yet
    /// to a later one, having asked for it with <see cref="Prepare"/>.
    /// </summary>
    /// <param name="cellX">Lair cell X.</param>
    /// <param name="cellY">Lair cell Y.</param>
    bool IsKnown(int cellX, int cellY) => true;
}
