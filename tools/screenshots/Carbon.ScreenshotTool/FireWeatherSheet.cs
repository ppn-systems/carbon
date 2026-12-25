// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Globalization;
using System.Numerics;
using Silk.NET.OpenGL;
using Carbon.Contracts.Maps.S2C;
using Carbon.Desktop.Abstractions.World;
using Carbon.Desktop.Rendering.Atmospherics;
using Carbon.Desktop.Rendering.Capture;
using Carbon.Desktop.Rendering.World;
using Carbon.Desktop.Rendering.World.Structures;
using Carbon.Graphics.Batching;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;
using Carbon.Graphics.Batching.Sprites;
using Carbon.Graphics.Fonts.Rendering;
using Carbon.Graphics.Windowing.Abstractions;

namespace Carbon.ScreenshotTool;

/// <summary>
/// Fire and weather film page (<c>fire_weather.bmp</c> from <c>--showcase</c>): every flame at 0, 90 and 180 ms, smoke and
/// embers, the waystone ring, a splash on land and on water, snow, and a lightning strike, in three rows: usual, reduced
/// motion, Low.
/// </summary>
internal static class FireWeatherSheet
{
    private const float Zoom = 3f;
    private const float BoltZoom = 0.8f;
    private const float ArtPixel = 1.5f;
    private const float RowHeight = 236f;
    private const float FirstRow = 36f;
    private const float TileSize = 32f;

    private static readonly (string Label, bool ReduceMotion, bool Low)[] s_rows =
    [
        ("Usual", false, false),
        ("Reduce Motion", true, false),
        ("Low", false, true),
    ];

    private static readonly FlameShape[] s_shapes = [FlameShape.Campfire, FlameShape.Torch, FlameShape.Hearth, FlameShape.RiftTorch];
    private static readonly float[] s_flameTimes = [0f, 0.09f, 0.18f];
    private static readonly float[] s_ringAges = [0f, 0.8f, 1.6f];
    private static readonly float[] s_landAges = [0f, 0.066f, 0.133f, 0.2f];
    private static readonly float[] s_waterAges = [0f, 0.15f, 0.3f, 0.45f];
    private static readonly float[] s_strikeTimes = [0f, 0.04f, 0.08f, 0.16f, 0.26f];

    /// <summary>Renders the page and captures it to <paramref name="path"/>.</summary>
    public static void Render(IGameWindow window, GeometryBatch geom, SpriteBatch sprites, BitmapFont font, Matrix4x4 ortho, string path)
    {
        window.Device.SetClearColor(new Vector4(0.20f, 0.25f, 0.19f, 1.0f)); // night-grass, where fire and rain both read
        window.Device.Clear(ClearBufferMask.ColorBufferBit);

        geom.MinLineThickness = ArtPixel;
        geom.Begin(Matrix4x4.CreateScale(Zoom, Zoom, 1f) * ortho);
        for (int row = 0; row < s_rows.Length; row++)
        {
            (_, bool reduceMotion, bool low) = s_rows[row];
            float top = (FirstRow + (row * RowHeight)) / Zoom;
            DrawFlames(geom, top, reduceMotion, low);
            DrawGround(geom, top, reduceMotion, low);
        }

        geom.End();

        geom.Begin(Matrix4x4.CreateScale(BoltZoom, BoltZoom, 1f) * ortho);
        for (int row = 0; row < s_rows.Length; row++)
        {
            float ground = (FirstRow + (row * RowHeight) + 190f) / BoltZoom;
            LightningView warning = new(new Vector2(800f / BoltZoom, ground), LightningWarning.WarningSeconds * 0.4f);
            LightningRenderer.Draw(geom, in warning, TileSize);
            for (int i = 0; i < s_strikeTimes.Length; i++)
            {
                LightningView strike = new(new Vector2((900f + (i * 80f)) / BoltZoom, ground), -s_strikeTimes[i]);
                LightningRenderer.Draw(geom, in strike, TileSize);
            }
        }

        geom.End();
        geom.MinLineThickness = 0f;

        Label(sprites, font, ortho);
        ScreenshotCapture.Capture(window.Device.Gl, window.Width, window.Height, path);
    }

    private static void DrawFlames(GeometryBatch geom, float top, bool reduceMotion, bool low)
    {
        bool still = reduceMotion || low;
        float foot = top + 30f;
        float x = 10f;
        foreach (FlameShape shape in s_shapes)
        {
            foreach (float time in s_flameTimes)
            {
                PixelFlame.Draw(geom, shape, new Vector2(x, foot), ArtPixel, PixelFlame.PictureAt(time, 0f, still), lean: false, low: false);
                x += 14f;
            }

            x += 6f;
        }

        // A campfire with its smoke and embers, then the ring of a waystone.
        for (int i = 0; i < 3; i++)
        {
            Vector2 at = new(16f + (i * 26f), top + 56f);
            PixelFlame.Draw(geom, FlameShape.Campfire, at, ArtPixel, PixelFlame.PictureAt(i * 0.3f, 0f, still), lean: !still && i == 2, low: false);
            if (!still)
            {
                PixelFlame.DrawSmoke(geom, at - new Vector2(0f, 14f), ArtPixel, i * 0.5f, 0f);
                PixelFlame.DrawEmbers(geom, at - new Vector2(0f, 12f), ArtPixel, i * 0.3f, 0f);
            }
        }

        for (int i = 0; i < s_ringAges.Length; i++)
        {
            WaystoneEffectRenderer.DrawRing(geom, new Vector2(115f + (i * 46f), top + 50f), ArtPixel, s_ringAges[i], 0f, still);
        }

        // Burning low in the rain.
        PixelFlame.Draw(geom, FlameShape.Campfire, new Vector2(245f, top + 56f), ArtPixel, 0, lean: false, low: true);
    }

    private static void DrawGround(GeometryBatch geom, float top, bool reduceMotion, bool low)
    {
        if (!low)
        {
            for (int i = 0; i < s_landAges.Length; i++)
            {
                if (s_landAges[i] < RainSplashes.LandSeconds)
                {
                    RainSplashes.DrawDrop(geom, new Vector2(12f + (i * 14f), top + 70f), s_landAges[i] / RainSplashes.LandSeconds, ArtPixel);
                }
            }

            for (int i = 0; i < s_waterAges.Length; i++)
            {
                RainSplashes.DrawRing(geom, new Vector2(84f + (i * 22f), top + 70f), s_waterAges[i] / RainSplashes.TurnSeconds, ArtPixel);
            }
        }

        RectangleF sky = new(172f, top + 62f, 38f, 14f);
        new SnowField().Draw(geom, in sky, 0.08f, 1f, reduceMotion, low ? SnowField.LowFlakes : SnowField.Flakes);
        RainField rain = new();
        rain.Advance(1f, 1.6f, reduceMotion);
        RectangleF shower = new(216f, top + 62f, 24f, 14f);
        rain.Draw(geom, in shower, 0.06f, 1f, bands: false, low ? RainField.LowStreaks : RainField.Streaks);
    }

    private static void Label(SpriteBatch sprites, BitmapFont font, Matrix4x4 ortho)
    {
        sprites.Begin(DepthSortMode.Immediate, transformMatrix: ortho);
        ColorRgba black = new(0, 0, 0, 255);
        ColorRgba white = new(241, 245, 249, 255);
        sprites.DrawOutlinedString(font, "FLAMES (0 / 90 / 180 MS), SMOKE, RING, SPLASHES, SNOW, RAIN", new Vector2(12f, 8f), white, black, 1, 0.8f);
        sprites.DrawOutlinedString(font, "LIGHTNING: WARNING, 0, 40, 80, 160, 260 MS", new Vector2(690f, 8f), white, black, 1, 0.8f);
        for (int row = 0; row < s_rows.Length; row++)
        {
            string text = string.Create(CultureInfo.InvariantCulture, $"{s_rows[row].Label}");
            sprites.DrawOutlinedString(font, text, new Vector2(12f, FirstRow + (row * RowHeight)), white, black, 1, 0.8f);
        }

        sprites.End();
    }
}
