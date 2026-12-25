// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Globalization;
using System.IO;
using System.Numerics;
using Carbon.Contracts.Identity;
using Carbon.Contracts.Maps;
using Carbon.Desktop.Diagnostics;
using Carbon.Desktop.Rendering.Capture;
using Carbon.Desktop.Rendering.Cells;
using Carbon.Desktop.Rendering.World.Flight;
using Carbon.Desktop.Rendering.World.Sky;
using Carbon.Desktop.VectorArt;
using Carbon.Desktop.VectorArt.Animation;
using Carbon.Desktop.VectorArt.Characters;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;
using Carbon.Graphics.OpenGL.Abstractions;
using Carbon.Graphics.Windowing.Abstractions;
using Carbon.Progression.Races;
using Silk.NET.OpenGL;

namespace Carbon.ScreenshotTool;

/// <summary>
/// The airship's film pages from <c>--showcase</c>: the balloon moored and in flight, with and without its burner and in
/// solid black (<c>balloon.bmp</c>); the cloud bank as it parts (<c>flight_bank_*.bmp</c>); and flights at hours and in
/// weather a scripted session cannot reach (<c>flight_&lt;name&gt;_*.bmp</c>). The hero aboard is one in iron;
/// <c>capture.sh</c> shows the player's own. The figures of each film are written to the console.
/// </summary>
internal static class FlightSheet
{
    private const float Zoom = 3f;
    private const float Step = 0.15f;

    private static readonly (string Name, float Hour, float Night, float Rain, bool Ascending)[] s_films =
    [
        ("day_up", 10f, 0f, 0f, true),
        ("day_down", 15f, 0f, 0f, false),
        ("night_up", 23f, 1f, 0f, true),
        ("night_down", 23f, 1f, 0f, false),
        ("dusk_down", 18.6f, 0.3f, 0f, false),
        ("rain_up", 11f, 0f, 0.8f, true),
    ];

    private static readonly (string Name, float Seconds)[] s_bank = [("000", 0f), ("060", 0.06f), ("120", 0.12f), ("250", 0.25f)];

    // The frames of one film at the step the measurement runs it, and how many films a window of figures holds.
    private const int StatsFrames = 43;
    private const int StatsFilms = 8;
    private const float StatsStep = 0.05f;

    /// <summary>Renders every page into <paramref name="outputDir"/>.</summary>
    public static void Render(IGameWindow window, GeometryBatch geom, VectorArtLibrary art, Matrix4x4 ortho, string outputDir)
    {
        DrawBalloons(window, geom, ortho);
        ScreenshotCapture.Capture(window.Device.Gl, window.Width, window.Height, Path.Combine(outputDir, "balloon.bmp"));

        FlightPassenger passenger = Aboard(art);
        using FlightStage stage = new(window.Device, passenger);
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

        foreach ((string name, float hour, float night, float rain, bool ascending) in s_films)
        {
            stage.ReleasePictures();
            Measure(window, stage, scene, name, hour, night, rain, ascending);
        }
    }

    // An iron-clad hero of the shipped races, so the figure in the basket is judged and counted as in the game.
    private static FlightPassenger Aboard(VectorArtLibrary art)
    {
        RaceCatalog races = RaceCatalog.LoadShippedDefaults();
        FlightPassenger passenger = new();
        CharacterLook look = races.DefaultLook();
        if (CharacterLookResolver.TryResolve(art, races, look, out CompiledVectorRig? rig, out CharacterPalette palette) && rig is not null)
        {
            passenger.Board(art, rig, palette, new VisualEquipmentLoadout(17, 18, 19, 20));
        }

        return passenger;
    }

    // The CPU time, draw calls and vertices of film frames (docs/performance.md): the stills are painted first, then whole
    // films run in a loop, the GPU finishing outside the measured part.
    private static void Measure(IGameWindow window, FlightStage stage, FlightScene scene, string name, float hour, float night, float rain, bool ascending)
    {
        Frame(window, stage, scene, 0f, hour, night, rain, ascending);
        for (int i = 0; i < 2 * StatsFrames; i++)
        {
            Film(window, stage, scene, i % StatsFrames * StatsStep, hour, night, rain, ascending);
        }

        IGraphicsDevice device = window.Device;
        FrameStatsSampler stats = new(() => device.DrawCallCount, () => device.VertexCount, Console.Out, StatsFrames * StatsFilms);
        string label = "flight_" + name;
        for (int i = 0; i < StatsFrames * StatsFilms; i++)
        {
            stats.BeginFrame();
            Film(window, stage, scene, i % StatsFrames * StatsStep, hour, night, rain, ascending);
            stats.EndFrame(label);
            device.Gl.Finish();
        }
    }

    private static void Film(IGameWindow window, FlightStage stage, FlightScene scene, float elapsed, float hour, float night, float rain, bool ascending)
    {
        FlightSettings settings = new(ReduceMotion: false, ReduceFlashes: false, Low: false);
        FlightMoment moment = FlightTimeline.At(FlightTimeline.Duration - elapsed, ascending, in settings);
        FlightView view = new(CellGrid.For(window.Width, window.Height), new FlightLight(SkyPalette.For(hour, night, rain), hour, MoonPhase.WaxingGibbous, LampRule.Lit(night)));
        stage.BeginFrame(in view, window.Width, window.Height);
        scene.Compose(stage, in view, in moment, ascending, in settings, elapsed);
        stage.EndFrame();
    }

    // Still pictures come one a frame, so an early moment is drawn until the whole film is there.
    private static void Frame(IGameWindow window, FlightStage stage, FlightScene scene, float elapsed, float hour, float night, float rain, bool ascending)
    {
        for (int pass = 0; pass < 8; pass++)
        {
            window.Device.Clear(ClearBufferMask.ColorBufferBit);
            Film(window, stage, scene, elapsed, hour, night, rain, ascending);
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
