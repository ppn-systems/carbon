// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;

namespace Carbon.Desktop.Rendering.Atmospherics;

/// <summary>What flies and falls over the world: birds, rain or snow, the thunderstorm's flash and the wild things of the air.</summary>
/// <param name="wilds">The wild things, at the places the ground found.</param>
internal sealed class OverheadSky(Wilds wilds)
{
    private readonly SnowField _snow = new();

    /// <summary>Gets the falling rain.</summary>
    public RainField Rain { get; } = new();

    /// <summary>Draws over the view; a town in the sky has flocks of its own, so it asks for no <paramref name="birds"/>.</summary>
    public void Draw(GeometryBatch batch, in SkyFrame sky, float minX, float minY, float maxX, float maxY, bool birds = true)
    {
        if (birds)
        {
            AmbientLife.DrawSky(batch, sky.Time, new Vector2(minX, minY), new Vector2(maxX, maxY), AmbientLife.DayActivity(sky.Night, sky.Rain));
        }

        if (sky.Rain > 0.02f)
        {
            RectangleF view = new(minX, minY, maxX - minX, maxY - minY);
            float snow = sky.SnowShare;
            this.Rain.Draw(
                batch, in view, sky.Rain * (1f - snow), sky.Time, sky.Rich && !sky.ReduceMotion, sky.Rich ? RainField.Streaks : RainField.LowStreaks);
            _snow.Draw(batch, in view, sky.Rain * snow, sky.Time, sky.ReduceMotion, sky.Rich ? SnowField.Flakes : SnowField.LowFlakes);
        }

        if (sky.FlashAlpha > 2)
        {
            batch.FillRectangle(
                new RectangleF(minX - 64f, minY - 64f, maxX - minX + 128f, maxY - minY + 128f),
                new ColorRgba(210, 228, 255, sky.FlashAlpha));
        }

        wilds.DrawAbove(batch, in sky);
    }
}
