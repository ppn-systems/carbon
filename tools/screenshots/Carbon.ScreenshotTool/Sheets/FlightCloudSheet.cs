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
/// with motion reduced and on Low.
/// </summary>
internal sealed class FlightCloudSheet : IShowcaseSheet
{
    private const float Zoom = 3f;
    private const float Frame = 1f / 60f;
    private const float Height = CreativeColliders.FlightVisualHeight;
    private const float RowHeight = 176f;
    private const float Top = 24f;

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

        this.Moments(surface, races, new CharacterLook(races.Races[0].Id, races.Races[0].Bodies[0].Id, [1, 1, 0, 0]));
    }

    private void Ways(SheetSurface surface, RaceCatalog races, CharacterLook look, int page)
    {
        this.Begin(surface);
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
                Cell(surface, races, look, row, col, width, ground, way, in scene);
            }
        }

        this.End(surface, $"THE CLOUD OF A FLYER, BODY {look.BodyType}", static c => s_ways[c].Name, s_ways.Length, $"flight_cloud_body{page}.bmp");
    }

    private void Moments(SheetSurface surface, RaceCatalog races, CharacterLook look)
    {
        this.Begin(surface);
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

                Cell(surface, races, look, row, col, width, ground, way, in scene);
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

    private void Begin(SheetSurface surface)
    {
        surface.Clear(SheetColours.Page);
        surface.Geometry.MinLineThickness = HeroFigures.ArtPixel;
        surface.Geometry.Begin(Matrix4x4.CreateScale(Zoom, Zoom, 1f) * surface.Screen);
    }

    private static void Cell(
        SheetSurface surface, RaceCatalog races, CharacterLook look, int row, int col, float width, Vector2 ground,
        Vector2 way, in CloudScene scene)
    {
        (_, ColorRgba back, ColorRgba mark, ColorRgba veil) = s_grounds[row];
        RectangleF cell = new(((col * width) + 1f) / Zoom, (Top + (row * RowHeight) + 1f) / Zoom, (width - 2f) / Zoom, (RowHeight - 2f) / Zoom);
        surface.Geometry.FillRectangle(cell, back);
        for (int i = 0; i < 14; i++)
        {
            Vector2 at = new(cell.X + 3f + (i * 17 % (int)(cell.Width - 8f)), cell.Y + 4f + (i * 29 % (int)(cell.Height - 8f)));
            surface.Geometry.FillRectangle(new RectangleF(at.X, at.Y, 3f, 1.5f), mark);
        }

        ActorFeedbackRenderer.DrawActorShadow(
            surface.Geometry, default, ground, FlightCloudLook.ShadowRadius, FlightCloudLook.ShadowHeight, Height);
        FlightCloudPainter painter = new();
        painter.DrawBehind(surface.Geometry, in scene);
        if (CharacterLookResolver.TryResolve(surface.Art, races, look, out CompiledVectorRig? rig, out CharacterPalette palette) && rig is not null)
        {
            Direction8 dir = way == Vector2.Zero ? Direction8.South : DirectionExtensions.FromVector(way, Direction8.South);
            VectorRigRenderer.DrawEntityRig(
                surface.Geometry, rig, scene.Shows ? scene.Soles : ground - new Vector2(0f, Height), dir, "idle", 0.3f, isNormalized: false,
                palette: palette, art: surface.Art,
                layers: new RigPoseLayers { LeanRadians = way.X * FlightCloudLook.LeanRadians });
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
}
