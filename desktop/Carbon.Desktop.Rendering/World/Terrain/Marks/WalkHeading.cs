// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;

namespace Carbon.Desktop.Rendering.World.Terrain.Marks;

/// <summary>Which way the view travels, read from where its middle was. A jump of more than a chunk is no walk.</summary>
internal sealed class WalkHeading
{
    private const float LongestStep = 1f;

    private Vector2 _last;
    private bool _seen;

    /// <summary>Gets the unit direction of travel, or zero when the view has not moved since it arrived.</summary>
    public Vector2 Direction { get; private set; }

    /// <summary>Takes the middle of the view in chunk units; a view that stands keeps the last direction.</summary>
    public void Observe(Vector2 centre)
    {
        Vector2 step = centre - _last;
        float length = step.Length();
        if (!_seen || length > LongestStep)
        {
            this.Direction = Vector2.Zero;
        }
        else if (length > 0f)
        {
            this.Direction = step / length;
        }

        _last = centre;
        _seen = true;
    }

    /// <summary>Forgets the way walked (a new world).</summary>
    public void Reset()
    {
        _seen = false;
        this.Direction = Vector2.Zero;
    }
}
