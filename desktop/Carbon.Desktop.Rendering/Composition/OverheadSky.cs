// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.Rendering.Atmospherics;
using Carbon.Desktop.Rendering.Atmospherics.Particles;
using Carbon.Desktop.Rendering.Atmospherics.Weather;
using Carbon.Desktop.Rendering.Camera;
using Carbon.Desktop.Rendering.World.Structures.Lighting;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;

namespace Carbon.Desktop.Rendering.Composition;

/// <summary>What flies and falls over the world: birds, rain or snow, the thunderstorm's flash and the wild things of the air.</summary>
/// <param name="wilds">The wild things, at the places the ground found.</param>
/// <param name="outposts">The held places the ground found.</param>
internal sealed class OverheadSky(Wilds wilds, OutpostAmbience outposts)
{
    private readonly SnowField _snow = new();

    /// <summary>Gets the flocks of the land and their shadows.</summary>
    public LandBirdPainter Birds { get; } = new();

    /// <summary>Gets the falling rain.</summary>
    public RainField Rain { get; } = new();

    /// <summary>Draws over the view; where no flock flies (a town in the sky, a cave, under water) it asks for no <paramref name="birds"/>.</summary>
    public void Draw(GeometryBatch batch, in SkyFrame sky, in ViewBounds view, bool birds = true)
    {
        outposts.DrawAbove(batch);
        if (birds)
        {
            this.Birds.Draw(batch, in sky, view.Rect);
        }

        if (sky.Rain > 0.02f)
        {
            RectangleF seen = view.Rect;
            float snow = sky.SnowShare;
            this.Rain.Draw(
                batch, in seen, sky.Rain * (1f - snow), sky.Wind, sky.Rich && !sky.ReduceMotion, sky.Rich ? RainField.Streaks : RainField.LowStreaks);
            _snow.Draw(batch, in seen, sky.Rain * snow, sky.Time, sky.ReduceMotion, sky.Rich ? SnowField.Flakes : SnowField.LowFlakes);
        }

        if (sky.FlashAlpha > 2)
        {
            batch.FillRectangle(
                new RectangleF(view.MinX - 64f, view.MinY - 64f, view.MaxX - view.MinX + 128f, view.MaxY - view.MinY + 128f),
                new ColorRgba(210, 228, 255, sky.FlashAlpha));
        }

        wilds.DrawAbove(batch, in sky);
    }
}
