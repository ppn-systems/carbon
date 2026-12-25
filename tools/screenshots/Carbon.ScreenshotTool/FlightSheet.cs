// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Globalization;
using System.IO;
using System.Numerics;
using Carbon.Contracts.Maps;
using Carbon.Desktop.Rendering.Capture;
using Carbon.Desktop.Rendering.Cells;
using Carbon.Desktop.Rendering.World.Flight;
using Carbon.Desktop.Rendering.World.Sky;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;
using Carbon.Graphics.Windowing.Abstractions;
using Silk.NET.OpenGL;

namespace Carbon.ScreenshotTool;

/// <summary>
/// The airship's film pages from <c>--showcase</c>: the balloon moored and in flight, with and without its burner and in
/// solid black (<c>balloon.bmp</c>); the cloud bank as it parts (<c>flight_bank_*.bmp</c>); and flights at hours and in
/// weather a scripted session cannot reach (<c>flight_&lt;name&gt;_*.bmp</c>). No player is aboard here: the hero comes
/// from the world, so <c>capture.sh</c> shows them.
/// </summary>
internal static class FlightSheet
{
    private const float Zoom = 3f;
    private const float Step = 0.2f;

    private static readonly (string Name, float Hour, float Night, float Rain, bool Ascending)[] s_films =
    [
        ("night_up", 23f, 1f, 0f, true),
        ("night_down", 23f, 1f, 0f, false),
        ("dusk_down", 18.6f, 0.3f, 0f, false),
        ("rain_up", 11f, 0f, 0.8f, true),
    ];

    private static readonly (string Name, float Seconds)[] s_bank = [("000", 0f), ("060", 0.06f), ("120", 0.12f), ("250", 0.25f)];

    /// <summary>Renders every page into <paramref name="outputDir"/>.</summary>
    public static void Render(IGameWindow window, GeometryBatch geom, Matrix4x4 ortho, string outputDir)
    {
        DrawBalloons(window, geom, ortho);
        ScreenshotCapture.Capture(window.Device.Gl, window.Width, window.Height, Path.Combine(outputDir, "balloon.bmp"));

        using FlightStage stage = new(window.Device, new FlightPassenger());
        FlightScene scene = new();
        foreach ((string name, float seconds) in s_bank)
        {
            Frame(window, stage, scene, seconds, 11f, 0f, 0f, ascending: true);
            ScreenshotCapture.Capture(window.Device.Gl, window.Width, window.Height, Path.Combine(outputDir, $"flight_bank_{name}.bmp"));
        }

        foreach ((string name, float hour, float night, float rain, bool ascending) in s_films)
        {
            stage.ReleasePictures();
            for (int i = 0; i * Step < FlightTimeline.Duration; i++)
            {
                Frame(window, stage, scene, i * Step, hour, night, rain, ascending);
                string file = string.Create(CultureInfo.InvariantCulture, $"flight_{name}_{i:00}.bmp");
                ScreenshotCapture.Capture(window.Device.Gl, window.Width, window.Height, Path.Combine(outputDir, file));
            }
        }
    }

    // Still pictures come one a frame, so an early moment is drawn until the whole film is there.
    private static void Frame(IGameWindow window, FlightStage stage, FlightScene scene, float elapsed, float hour, float night, float rain, bool ascending)
    {
        FlightSettings settings = new(ReduceMotion: false, ReduceFlashes: false, Low: false);
        FlightMoment moment = FlightTimeline.At(FlightTimeline.Duration - elapsed, ascending, in settings);
        FlightView view = new(CellGrid.For(window.Width, window.Height), SkyPalette.For(hour, night, rain), MoonPhase.WaxingGibbous, LampRule.Lit(night));
        for (int pass = 0; pass < 8; pass++)
        {
            window.Device.Clear(ClearBufferMask.ColorBufferBit);
            stage.BeginFrame(in view, window.Width, window.Height);
            scene.Compose(stage, in view, in moment, ascending, in settings, elapsed);
            stage.EndFrame();
        }
    }

    // Upper row: moored and flying, with and without the burner. Lower row: the same four as solid black shapes.
    private static void DrawBalloons(IGameWindow window, GeometryBatch geom, Matrix4x4 ortho)
    {
        window.Device.SetClearColor(new Vector4(0.45f, 0.66f, 0.82f, 1f));
        window.Device.Clear(ClearBufferMask.ColorBufferBit);
        geom.Begin(ortho);
        GeometryCellCanvas canvas = new(geom) { CellSize = Zoom };
        Silhouette black = new(canvas);
        for (int row = 0; row < 2; row++)
        {
            for (int i = 0; i < 4; i++)
            {
                bool moored = i < 2;
                bool burning = i % 2 == 1;
                Vector2 ground = new(160f + (i * 320f), 330f + (row * 360f));
                canvas.Origin = ground;
                ICellCanvas paint = row == 0 ? canvas : black;
                int foot = moored ? -5 : 0;
                BalloonPose pose = new(0, burning, 0, false);
                if (moored)
                {
                    if (row == 0)
                    {
                        BalloonMooring.PaintShadow(paint, 0);
                    }

                    BalloonMooring.PaintRear(paint, foot);
                }

                BalloonPainter.PaintBack(paint, 0, foot, in pose);
                if (row == 0)
                {
                    BurnerFlame.Draw(geom, ground + (new Vector2(0.5f, foot + BalloonShape.BurnerRow) * Zoom), Zoom, 0f, burning, still: false);
                }

                BalloonPainter.PaintFront(paint, 0, foot, in pose);
                if (moored)
                {
                    BalloonMooring.PaintFront(paint, foot);
                }
            }
        }

        geom.End();
    }

    private sealed class Silhouette(ICellCanvas inner) : ICellCanvas
    {
        public void Fill(int x, int y, int width, int height, ColorRgba color)
        {
            if (color.A > 0)
            {
                inner.Fill(x, y, width, height, new ColorRgba(0, 0, 0, 255));
            }
        }
    }
}
