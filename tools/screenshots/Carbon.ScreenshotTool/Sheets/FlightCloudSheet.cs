// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Globalization;
using System.Numerics;
using Carbon.App.Rendering.Common;
using Carbon.App.Rendering.World.Actors;
using Carbon.App.Rendering.World.Actors.Clouds;
using Carbon.App.VectorArt.Animation;
using Carbon.App.VectorArt.Characters;
using Carbon.App.VectorArt.Compiled.Rigs;
using Carbon.App.VectorArt.Rendering;
using Carbon.Contracts.Identity.Characters;
using Carbon.Graphics.Animation.Directions;
using Carbon.Graphics.Batching;
using Carbon.Graphics.Batching.Common;
using Carbon.Progression.Races;
using Carbon.Simulation.ECS.Components;

namespace Carbon.ScreenshotTool.Sheets;

/// <summary>
/// <c>flight_cloud_*.bmp</c>: the cloud of a flyer through <see cref="FlightClouds"/> and its painter, still and in the eight
/// directions over grass, snow, night and water for every body of every race, and how it gathers, comes apart and is drawn
/// with motion reduced and on Low; and a film each of the take-off, the hover, the flight, the turn and the stop, and the
/// landing (<c>flight_cloud_film_*.bmp</c>).
/// </summary>
internal sealed class FlightCloudSheet : IShowcaseSheet
{
    private const float Zoom = 3f;
    private const float Frame = 1f / 60f;
    private const float Height = CreativeColliders.FlightVisualHeight;
    private const float RowHeight = 176f;
    private const float Top = 24f;
    private const float FilmZoom = 2f;
    private const float Sprint = FlightCloudLook.FullStretchAt * CreativeColliders.FlightSprintMultiplier / CreativeColliders.FlightSpeedMultiplier;
    private const float Cruise = FlightCloudLook.FullStretchAt;
    private const float Settled = 1f;

    private static readonly (string Name, Vector2 Way)[] s_ways =
    [
        ("still", Vector2.Zero),
        ("N", new(0f, -1f)),
        ("NE", new(0.707f, -0.707f)),
        ("E", new(1f, 0f)),
        ("SE", new(0.707f, 0.707f)),
        ("S", new(0f, 1f)),
        ("SW", new(-0.707f, 0.707f)),
        ("W", new(-1f, 0f)),
        ("NW", new(-0.707f, -0.707f)),
    ];

    private static readonly (string Name, ColorRgba Ground, ColorRgba Mark, ColorRgba Veil)[] s_grounds =
    [
        ("grass", new(94, 148, 78), new(78, 128, 66), default),
        ("snow", new(228, 236, 246), new(206, 218, 236), default),
        ("night", new(94, 148, 78), new(78, 128, 66), new(8, 12, 38, 150)),
        ("water", new(52, 116, 176), new(110, 170, 216), default),
    ];

    public void Draw(SheetSurface surface)
    {
        RaceCatalog races = RaceCatalog.LoadShippedDefaults();
        int page = 0;
        foreach (RaceDefinition race in races.Races)
        {
            foreach (BodyTypeDefinition body in race.Bodies)
            {
                CharacterLook look = new(race.Id, body.Id, [1, 1, 0, 0]);
                this.Ways(surface, races, look, page++);
            }
        }

        CharacterLook first = new(races.Races[0].Id, races.Races[0].Bodies[0].Id, [1, 1, 0, 0]);
        this.Moments(surface, races, first);
        this.Films(surface, races, first);
    }

    private void Films(SheetSurface surface, RaceCatalog races, CharacterLook look)
    {
        Vector2 east = Vector2.UnitX;
        Reel[] still = [new("grass", 1UL, 0), new("snow", 2UL, 1), new("night", 3UL, 2, CloudLight.Night), new("dusk", 4UL, 0, CloudLight.Dusk)];
        this.Film(surface, races, look, "TAKE-OFF", "takeoff", still, [0.03f, 0.1f, 0.17f, 0.24f, 0.32f, 0.42f, 0.52f, 0.65f, 0.9f], static (_, t) => (true, Vector2.Zero));
        this.Film(surface, races, look, "HOVER", "hover", still, [1f, 1.35f, 1.7f, 2.05f, 2.4f, 2.75f, 3.1f, 3.45f, 3.8f], static (_, t) => (true, Vector2.Zero));
        Reel[] flights = [new("cruise", 1UL, 0), new("sprint", 1UL, 0), new("sprint, snow", 2UL, 1), new("north-east", 3UL, 3)];
        this.Film(
            surface, races, look, "FLIGHT", "flight", flights, [0.06f, 0.14f, 0.22f, 0.32f, 0.44f, 0.6f, 0.8f, 1.05f, 1.35f],
            (row, t) => (true, t < Settled ? Vector2.Zero : row switch { 0 => east * Cruise, 3 => new Vector2(0.707f, -0.707f) * Cruise, _ => east * Sprint }),
            from: Settled);
        Reel[] turns = [new("turn", 1UL, 0), new("turn, snow", 2UL, 1), new("stop", 1UL, 0), new("stop, snow", 2UL, 1)];
        this.Film(
            surface, races, look, "TURN AND STOP", "turn", turns, [0f, 0.07f, 0.14f, 0.21f, 0.3f, 0.4f, 0.52f, 0.66f, 0.9f],
            (row, t) => (true, t < Settled ? east * Sprint : row < 2 ? -east * Sprint : Vector2.Zero), from: Settled);
        this.Film(
            surface, races, look, "LANDING", "landing", still, [0.02f, 0.07f, 0.11f, 0.16f, 0.22f, 0.28f, 0.35f, 0.42f, 0.48f],
            static (_, t) => (t < Settled, Vector2.Zero), from: Settled);
    }

    // Each column is flown anew up to its moment, so that the figure ends in the middle of its cell.
    private void Film(
        SheetSurface surface, RaceCatalog races, CharacterLook look, string title, string file, Reel[] reels, float[] moments,
        Func<int, float, (bool Flying, Vector2 Velocity)> script, float from = 0f)
    {
        this.Begin(surface, FilmZoom);
        float width = surface.Width / (float)moments.Length;
        for (int row = 0; row < reels.Length; row++)
        {
            Reel reel = reels[row];
            for (int col = 0; col < moments.Length; col++)
            {
                int frames = (int)MathF.Round((from + moments[col]) / Frame) + 1;
                Vector2 ground = new((col + 0.5f) * width / FilmZoom, (Top + (row * RowHeight) + 128f) / FilmZoom);
                Vector2 at = ground - new Vector2(0f, Height);
                for (int i = 1; i < frames; i++)
                {
                    at -= script(row, i * Frame).Velocity * Frame;
                }

                FlightClouds clouds = new();
                CloudScene scene = default;
                (bool Flying, Vector2 Velocity) now = default;
                for (int i = 0; i < frames; i++)
                {
                    now = script(row, i * Frame);
                    at += i == 0 ? Vector2.Zero : now.Velocity * Frame;
                    Vector2 soles = now.Flying ? at : at + new Vector2(0f, Height);
                    scene = clouds.Step(reel.Key, now.Flying, soles, now.Velocity, i * Frame, ImpactFeelOptions.Default, plain: false, reel.Light);
                }

                float knees = clouds.Knees(reel.Key, (frames - 1) * Frame, reduceMotion: false);
                Vector2 way = now.Velocity == Vector2.Zero ? Vector2.Zero : Vector2.Normalize(now.Velocity);
                Cell(surface, races, look, new Place(row, col, width, FilmZoom, reel.Ground), ground, way, in scene, now.Flying, knees);
            }
        }

        this.End(surface, $"{title}: {string.Join(", ", Array.ConvertAll(reels, static r => r.Name))}",
            c => string.Create(CultureInfo.InvariantCulture, $"{moments[c]:0.00} s"), moments.Length, $"flight_cloud_film_{file}.bmp");
    }

    private void Ways(SheetSurface surface, RaceCatalog races, CharacterLook look, int page)
    {
        this.Begin(surface, Zoom);
        float width = surface.Width / (float)s_ways.Length;
        for (int row = 0; row < s_grounds.Length; row++)
        {
            for (int col = 0; col < s_ways.Length; col++)
            {
                FlightClouds clouds = new();
                Vector2 way = s_ways[col].Way;
                Vector2 velocity = way * FlightCloudLook.FullStretchAt;
                Vector2 ground = new((col + 0.5f) * width / Zoom, (Top + (row * RowHeight) + 150f) / Zoom);
                Vector2 soles = ground - new Vector2(0f, Height);
                CloudScene scene = Flown(clouds, soles, velocity, frames: 60);
                Cell(surface, races, look, new Place(row, col, width, Zoom, row), ground, way, in scene, flying: true, knees: 0f);
            }
        }

        this.End(surface, $"THE CLOUD OF A FLYER, BODY {look.BodyType}", static c => s_ways[c].Name, s_ways.Length, $"flight_cloud_body{page}.bmp");
    }

    private void Moments(SheetSurface surface, RaceCatalog races, CharacterLook look)
    {
        this.Begin(surface, Zoom);
        float width = surface.Width / (float)s_ways.Length;
        string[] names = ["0.05 s", "0.12 s", "0.2 s", "0.35 s", "end 0.05 s", "end 0.12 s", "end 0.2 s", "still motion", "Low"];
        float[] gathering = [0.05f, 0.12f, 0.2f, 0.35f];
        float[] parting = [0.05f, 0.12f, 0.2f];
        for (int row = 0; row < s_grounds.Length; row++)
        {
            for (int col = 0; col < names.Length; col++)
            {
                FlightClouds clouds = new();
                Vector2 ground = new((col + 0.5f) * width / Zoom, (Top + (row * RowHeight) + 150f) / Zoom);
                Vector2 soles = ground - new Vector2(0f, Height);
                Vector2 way = col >= 7 ? Vector2.UnitX : Vector2.Zero;
                Vector2 velocity = way * FlightCloudLook.FullStretchAt;
                ImpactFeelOptions feel = new(ReduceMotion: col == 7);
                CloudScene scene = default;
                if (col < 4)
                {
                    scene = Flown(clouds, soles, velocity, (int)MathF.Round(gathering[col] / Frame) + 1);
                }
                else if (col < 7)
                {
                    _ = Flown(clouds, soles, velocity, 60);
                    int frames = (int)MathF.Round(parting[col - 4] / Frame);
                    for (int i = 1; i <= frames; i++)
                    {
                        scene = clouds.Step(1UL, false, soles, velocity, (60 + i) * Frame, feel, plain: false);
                    }
                }
                else
                {
                    for (int i = 0; i < 60; i++)
                    {
                        scene = clouds.Step(1UL, true, soles - (velocity * ((59 - i) * Frame)), velocity, i * Frame, feel, plain: col == 8);
                    }
                }

                Cell(surface, races, look, new Place(row, col, width, Zoom, row), ground, way, in scene, flying: true, knees: 0f);
            }
        }

        this.End(surface, "GATHERING, COMING APART, REDUCE MOTION, LOW", c => names[c], names.Length, "flight_cloud_moments.bmp");
    }

    private static CloudScene Flown(FlightClouds clouds, Vector2 soles, Vector2 velocity, int frames)
    {
        CloudScene scene = default;
        for (int i = 0; i < frames; i++)
        {
            Vector2 at = soles - (velocity * ((frames - 1 - i) * Frame));
            scene = clouds.Step(1UL, true, at, velocity, i * Frame, ImpactFeelOptions.Default, plain: false);
        }

        return scene;
    }

    private void Begin(SheetSurface surface, float zoom)
    {
        surface.Clear(SheetColours.Page);
        surface.Geometry.MinLineThickness = HeroFigures.ArtPixel;
        surface.Geometry.Begin(Matrix4x4.CreateScale(zoom, zoom, 1f) * surface.Screen);
    }

    private static void Cell(
        SheetSurface surface, RaceCatalog races, CharacterLook look, in Place place, Vector2 ground, Vector2 way,
        in CloudScene scene, bool flying, float knees)
    {
        (_, ColorRgba back, ColorRgba mark, ColorRgba veil) = s_grounds[place.Ground];
        float zoom = place.Zoom;
        RectangleF cell = new(
            ((place.Column * place.Width) + 1f) / zoom, (Top + (place.Row * RowHeight) + 1f) / zoom,
            (place.Width - 2f) / zoom, (RowHeight - 2f) / zoom);
        surface.Geometry.FillRectangle(cell, back);
        for (int i = 0; i < 14; i++)
        {
            Vector2 at = new(cell.X + 3f + (i * 17 % (int)(cell.Width - 8f)), cell.Y + 4f + (i * 29 % (int)(cell.Height - 8f)));
            surface.Geometry.FillRectangle(new RectangleF(at.X, at.Y, 3f, 1.5f), mark);
        }

        float height = flying ? Height : 0f;
        ActorFeedbackRenderer.DrawActorShadow(
            surface.Geometry, default, ground, flying ? FlightCloudLook.ShadowRadius : 10f, flying ? FlightCloudLook.ShadowHeight : 0f, height);
        FlightCloudPainter painter = new();
        painter.DrawBehind(surface.Geometry, in scene);
        if (CharacterLookResolver.TryResolve(surface.Art, races, look, out CompiledVectorRig? rig, out CharacterPalette palette) && rig is not null)
        {
            Direction8 dir = way == Vector2.Zero ? Direction8.South : DirectionExtensions.FromVector(way, Direction8.South);
            VectorRigRenderer.DrawEntityRig(
                surface.Geometry, rig, scene.Shows ? scene.Soles : ground - new Vector2(0f, height), dir, "idle", 0.3f, isNormalized: false,
                palette: palette, art: surface.Art,
                layers: new RigPoseLayers { LeanRadians = way.X * FlightCloudLook.LeanRadians, SinkPixels = knees });
        }

        painter.DrawFront(surface.Geometry, in scene);
        if (veil.A > 0)
        {
            surface.Geometry.FillRectangle(cell, veil);
        }
    }

    private void End(SheetSurface surface, string title, Func<int, string> column, int columns, string file)
    {
        surface.Geometry.End();
        surface.Geometry.MinLineThickness = 0f;
        surface.Sprites.Begin(DepthSortMode.Immediate, transformMatrix: surface.Screen);
        surface.Label(string.Create(CultureInfo.InvariantCulture, $"{title}"), new Vector2(8f, 4f), SheetColours.Gold, 0.7f);
        float width = surface.Width / (float)columns;
        for (int col = 0; col < columns; col++)
        {
            surface.CentredLabel(column(col), (col + 0.5f) * width, Top + 4f, SheetColours.Gold, 0.7f);
        }

        surface.Sprites.End();
        surface.Save(file);
    }

    // Where a cell of a page stands, and the ground it shows.
    private readonly record struct Place(int Row, int Column, float Width, float Zoom, int Ground);

    // One row of a film: the figure it follows, the ground and the light.
    private readonly record struct Reel(string Name, ulong Key, int Ground, CloudLight Light = CloudLight.Day);
}
