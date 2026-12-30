// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;

namespace Carbon.Desktop.Rendering.World.Terrain.Roofs.Geometry;

/// <summary>
/// Moves the shown opacity of each roof to the wanted one in <see cref="Seconds"/>. A house is named by its bounds: its
/// place in the list changes with every scan.
/// </summary>
internal sealed class RoofFade
{
    /// <summary>UI: how long a roof takes to lift, fade or settle.</summary>
    internal const float Seconds = 0.18f;

    private readonly Dictionary<TileBounds, Move> _moves = new(128);

    private readonly record struct Move(float From, float To, float Elapsed)
    {
        public float Shown
        {
            get
            {
                float t = Math.Clamp(this.Elapsed / Seconds, 0f, 1f);
                return this.From + ((this.To - this.From) * t * t * (3f - (2f * t)));
            }
        }
    }

    /// <summary>Takes one frame toward <paramref name="wanted"/>. A house seen for the first time is shown as wanted.</summary>
    /// <param name="house">The bounds of the house.</param>
    /// <param name="wanted">The opacity its place asks for.</param>
    /// <param name="dt">Frame time in seconds.</param>
    /// <param name="jump">No motion (<c>reduce_motion</c>).</param>
    public void Advance(TileBounds house, float wanted, float dt, bool jump)
    {
        if (jump || !_moves.TryGetValue(house, out Move move))
        {
            _moves[house] = new Move(wanted, wanted, Seconds);
            return;
        }

        if (move.To != wanted)
        {
            move = new Move(move.Shown, wanted, 0f);
        }

        _moves[house] = move with { Elapsed = MathF.Min(Seconds, move.Elapsed + MathF.Max(0f, dt)) };
    }

    /// <summary>Gets the opacity a house is shown with; a house not seen yet is opaque.</summary>
    public float ShownOf(TileBounds house) => _moves.TryGetValue(house, out Move move) ? move.Shown : 1f;
}
