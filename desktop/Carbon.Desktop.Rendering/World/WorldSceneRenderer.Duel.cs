// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Graphics.Batching.Common;

namespace Carbon.Desktop.Rendering.World;

public sealed partial class WorldSceneRenderer
{
    private const int DuelPosts = 24;

    private static readonly ColorRgba s_duelLine = new(250, 204, 21, 230);
    private static readonly ColorRgba s_duelShade = new(40, 20, 0, 160);
    private static readonly ColorRgba s_duelPost = new(239, 68, 68, 255);

    /// <summary>Gets or sets the ring of the duel to draw on the ground (ADR-084): centre and radius in world units.</summary>
    public (Vector2 Center, float Radius)? DuelRing { get; set; }

    // A dark rim under a gold line, with posts that turn slowly so the edge reads over any ground.
    private void DrawDuelRing()
    {
        if (this.DuelRing is not { } ring)
        {
            return;
        }

        _geometryBatch.DrawCircle(ring.Center, ring.Radius, s_duelShade, 96, 6f);
        _geometryBatch.DrawCircle(ring.Center, ring.Radius, s_duelLine, 96, 2f);
        for (int i = 0; i < DuelPosts; i++)
        {
            float angle = (i * MathF.Tau / DuelPosts) + (_animTime * 0.08f);
            Vector2 at = ring.Center + (new Vector2(MathF.Cos(angle), MathF.Sin(angle)) * ring.Radius);
            _geometryBatch.FillRectangle(new RectangleF(at.X - 3f, at.Y - 3f, 6f, 6f), s_duelPost);
        }
    }
}
