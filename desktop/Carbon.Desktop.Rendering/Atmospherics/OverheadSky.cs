// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;

namespace Carbon.Desktop.Rendering.Atmospherics;

/// <summary>What flies and falls over the world: birds, rain or snow, the thunderstorm's flash and the wild things of the air.</summary>
/// <param name="wilds">The wild things, at the places the ground found.</param>
internal sealed class OverheadSky(Wilds wilds)
{
    private readonly SnowField _snow = new();

    /// <summary>Gets the flocks of the land and their shadows.</summary>
    public LandBirdPainter Birds { get; } = new();

    /// <summary>Gets the falling rain.</summary>
    public RainField Rain { get; } = new();

    /// <summary>Draws over the view; where no flock flies (a town in the sky, a cave, under water) it asks for no <paramref name="birds"/>.</summary>
    public void Draw(GeometryBatch batch, in SkyFrame sky, float minX, float minY, float maxX, float maxY, bool birds = true)
    {
        if (birds)
        {
            this.Birds.Draw(batch, in sky, new RectangleF(minX, minY, maxX - minX, maxY - minY));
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
