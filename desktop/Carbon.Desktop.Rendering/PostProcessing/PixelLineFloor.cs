// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;

namespace Carbon.Desktop.Rendering.PostProcessing;

/// <summary>
/// The minimum world-space stroke width for the world pass in pixel-art mode (ADR-051). Strokes thinner than one
/// low-resolution pixel would drop out of the low-res target, so the vector renderers clamp to this floor. Outside the
/// world pass, or with pixel art off, the floor is inactive and <see cref="Clamp"/> returns widths unchanged.
/// </summary>
public static class PixelLineFloor
{
    [ThreadStatic]
    private static float s_floor;

    /// <summary>Gets whether a pixel-art floor is active for the current thread.</summary>
    public static bool IsActive => s_floor > 0f;

    /// <summary>Activates the floor until the returned scope is disposed. Nesting restores the outer floor.</summary>
    /// <param name="minWorldWidth">The minimum stroke width in world units (<see cref="PixelArtPolicy.MinLineWorldWidth"/>), or zero to stay inactive.</param>
    /// <returns>A scope that restores the previous floor when disposed.</returns>
    public static Scope Enter(float minWorldWidth)
    {
        Scope scope = new(s_floor);
        s_floor = minWorldWidth > 0f ? minWorldWidth : 0f;
        return scope;
    }

    /// <summary>Raises <paramref name="width"/> to the active floor. Returns it unchanged when no floor is active.</summary>
    /// <param name="width">A stroke width in world units.</param>
    /// <returns>The clamped width.</returns>
    public static float Clamp(float width) => s_floor > 0f ? MathF.Max(width, s_floor) : width;

    /// <summary>Restores the previous floor on disposal.</summary>
    public readonly struct Scope : IDisposable
    {
        private readonly float _previous;

        internal Scope(float previous) => _previous = previous;

        /// <inheritdoc/>
        public void Dispose() => s_floor = _previous;
    }
}
