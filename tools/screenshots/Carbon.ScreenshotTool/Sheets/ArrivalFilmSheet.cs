// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.IO;
using System.Numerics;
using System.Text.Json;
using Carbon.Desktop.Rendering.World.Actors.Badges;
using Carbon.Desktop.Rendering.World.Actors.Poses;
using Carbon.Desktop.VectorArt;
using Carbon.Desktop.VectorArt.Animation.Compiled;
using Carbon.Desktop.VectorArt.Animation.Poses.Arrivals;
using Carbon.Desktop.VectorArt.Rendering;
using Carbon.Graphics.Animation.Directions;
using Carbon.Graphics.Batching;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;
using Carbon.Graphics.Batching.Sprites;

namespace Carbon.ScreenshotTool.Sheets;

/// <summary>
/// Film pages of the arrivals (ADR-134): the four ways in eight moments with one species each, in colour and in solid
/// black, and every monster species half way through its own.
/// </summary>
internal sealed class ArrivalFilmSheet : IShowcaseSheet
{
    private const float Scale = 1.7f;
    private const float Top = 46f;

    private static readonly ColorRgba s_back = new(17, 23, 33, 255);
    private static readonly ColorRgba s_meadow = new(92, 128, 68, 255);
    private static readonly ColorRgba s_paper = new(214, 208, 196, 255);
    private static readonly ColorRgba s_ink = new(8, 8, 10, 255);

    // One species of each way, and a boss.
    private static readonly string[] s_shown = ["skeleton_archer", "frost_wolf", "wild_slime", "crimson_demon", "glacial_titan"];

    /// <summary>Writes <c>arrivals.bmp</c>, <c>arrivals_black.bmp</c> and <c>arrivals_species.bmp</c>.</summary>
    public void Draw(SheetSurface surface)
    {
        (string Id, ushort Archetype, bool Boss)[] species = Species();
        Moments(surface, species, black: false, "arrivals.bmp");
        Moments(surface, species, black: true, "arrivals_black.bmp");
        Everyone(surface, species, "arrivals_species.bmp");
    }

    private static void Moments(SheetSurface surface, (string Id, ushort Archetype, bool Boss)[] species, bool black, string file)
    {
        GeometryBatch geom = surface.Geometry;
        SpriteBatch sprites = surface.Sprites;
        VectorArtLibrary art = surface.Art;
        const int moments = 8;
        float width = (surface.Width - 20f) / moments;
        float height = (surface.Height - Top - 6f) / s_shown.Length;
        surface.Clear(s_back);
        geom.Begin(surface.Screen);
        for (int row = 0; row < s_shown.Length; row++)
        {
            (_, ushort archetype, bool boss) = Array.Find(species, entry => entry.Id == s_shown[row]);
            float duration = boss ? 2f : 0.6f;
            for (int col = 0; col < moments; col++)
            {
                RectangleF panel = new(10f + (col * width) + 1f, Top + (row * height) + 1f, width - 2f, height - 2f);
                geom.FillRectangle(panel, black ? s_paper : s_meadow);
                Vector2 foot = new(panel.X + (panel.Width * 0.5f), panel.Y + panel.Height - 22f);
                Figure(surface, (archetype, boss), duration * (col + 0.5f) / moments, foot, Scale, black);
            }
        }

        geom.End();
        sprites.Begin(DepthSortMode.Immediate, transformMatrix: surface.Screen);
        surface.Label(black ? "ARRIVALS - SOLID BLACK" : "ARRIVALS - RISE, LEAP, GATHER, BURN, AND A BOSS", new Vector2(14f, 8f), SheetColours.White,
            1.1f);
        for (int row = 0; row < s_shown.Length; row++)
        {
            float duration = s_shown[row] == "glacial_titan" ? 2f : 0.6f;
            for (int col = 0; col < moments; col++)
            {
                surface.Label(FormattableString.Invariant($"{duration * (col + 0.5f) / moments:0.00}s"), new Vector2(14f + (col * width),
                    Top + (row * height) + 4f), SheetColours.White, 0.75f);
            }

            surface.Label(s_shown[row], new Vector2(14f, Top + ((row + 1) * height) - 18f), SheetColours.White, 0.8f);
        }

        sprites.End();
        surface.Save(file);
    }

    private static void Everyone(SheetSurface surface, (string Id, ushort Archetype, bool Boss)[] species, string file)
    {
        GeometryBatch geom = surface.Geometry;
        SpriteBatch sprites = surface.Sprites;
        VectorArtLibrary art = surface.Art;
        const int columns = 9;
        int rows = (species.Length + columns - 1) / columns;
        float width = (surface.Width - 20f) / columns;
        float height = (surface.Height - Top - 6f) / rows;
        surface.Clear(s_back);
        geom.Begin(surface.Screen);
        for (int i = 0; i < species.Length; i++)
        {
            (_, ushort archetype, bool boss) = species[i];
            RectangleF panel = new(10f + (i % columns * width) + 1f, Top + (i / columns * height) + 1f, width - 2f, height - 2f);
            geom.FillRectangle(panel, s_meadow);
            Vector2 foot = new(panel.X + (panel.Width * 0.5f), panel.Y + panel.Height - 26f);
            Figure(surface, (archetype, boss), boss ? 1.05f : 0.33f, foot, boss ? 0.95f : 1.25f, false);
        }

        geom.End();
        sprites.Begin(DepthSortMode.Immediate, transformMatrix: surface.Screen);
        surface.Label("EVERY SPECIES, HALF WAY", new Vector2(14f, 8f), SheetColours.White, 1.1f);
        for (int i = 0; i < species.Length; i++)
        {
            string way = art.TryGetMonster(species[i].Archetype, out CompiledVectorRig? rig) ? $"{rig.Arrival}" : "?";
            Vector2 at = new(14f + (i % columns * width), Top + (((i / columns) + 1) * height) - 18f);
            surface.Label($"{species[i].Id} · {way}", at, SheetColours.White, 0.6f);
        }

        sprites.End();
        surface.Save(file);
    }

    private static void Figure(
        SheetSurface surface, (ushort Archetype, bool Boss) monster, float seconds, Vector2 foot, float scale, bool black)
    {
        GeometryBatch geom = surface.Geometry;
        VectorArtLibrary art = surface.Art;
        (ushort archetype, bool boss) = monster;
        if (!art.TryGetMonster(archetype, out CompiledVectorRig? rig) || rig.Arrival is not ArrivalKind way)
        {
            return;
        }

        float height = rig.WorldHeight * scale * (boss ? 1.1f : 1f);
        ArrivalSubject subject = new(
            seconds,
            boss ? 2f : 0.6f,
            boss,
            height * 0.28f,
            height,
            new Vector2(0.8f, -0.6f),
            rig.Flies,
            ImpactColour(rig, glint: false),
            ImpactColour(rig, glint: true),
            new ArrivalGround(s_meadow, IsWater: false),
            archetype);
        ArrivalStyle style = new(ReduceMotion: false, ReduceFlashes: false, Low: false);
        Span<ArrivalCell> buffer = stackalloc ArrivalCell[SpectacleCells.Budget];
        ArrivalCells cells = new(buffer);
        ArrivalPerformance.Cells(way, in subject, in style, ref cells);
        ArrivalFrame frame = ArrivalPerformance.Pose(way, in subject, in style);

        int all = geom.BeginVeil(12000);
        Squares(geom, buffer[..cells.Count], foot, ArrivalLayer.Ground);
        Squares(geom, buffer[..cells.Count], foot, ArrivalLayer.Behind);
        int veil = geom.BeginVeil();
        VectorRigRenderer.DrawEntityRig(
            geom,
            rig,
            foot + frame.Offset + new Vector2(0f, (frame.Sink * height) - frame.Lift),
            Direction8.South,
            "idle",
            0.3f,
            isNormalized: false,
            targetHeightOverride: height,
            opacity: frame.Opacity,
            extraStretch: frame.Scale);
        ArrivalVeil.End(geom, veil, in frame, foot.Y, height);
        Squares(geom, buffer[..cells.Count], foot, ArrivalLayer.Front);
        if (black)
        {
            geom.EndVeil(all, float.NegativeInfinity, float.PositiveInfinity, s_ink, 1f);
        }
    }

    private static ColorRgba ImpactColour(CompiledVectorRig rig, bool glint) => glint
        ? Carbon.Desktop.Rendering.Feedback.NumbersAndImpacts.ImpactMaterialColors.Glint(rig.ImpactMaterial)
        : Carbon.Desktop.Rendering.Feedback.NumbersAndImpacts.ImpactMaterialColors.Body(rig.ImpactMaterial);

    private static void Squares(GeometryBatch geom, ReadOnlySpan<ArrivalCell> cells, Vector2 foot, ArrivalLayer layer)
    {
        foreach (ref readonly ArrivalCell cell in cells)
        {
            if (cell.Layer == layer)
            {
                Vector2 centre = foot + cell.Offset;
                geom.FillRectangle(new RectangleF(centre.X - (cell.Width * 0.5f), centre.Y - (cell.Height * 0.5f), cell.Width, cell.Height),
                    cell.Colour);
            }
        }
    }

    private static (string Id, ushort Archetype, bool Boss)[] Species()
    {
        DirectoryInfo? root = new(AppContext.BaseDirectory);
        while (root is not null && !File.Exists(Path.Combine(root.FullName, "resources", "config", "monsters.json")))
        {
            root = root.Parent;
        }

        using JsonDocument document = JsonDocument.Parse(File.ReadAllText(Path.Combine(root!.FullName, "resources", "config", "monsters.json")));
        JsonElement monsters = document.RootElement.GetProperty("monsters");
        (string, ushort, bool)[] species = new (string, ushort, bool)[monsters.GetArrayLength()];
        int i = 0;
        foreach (JsonElement monster in monsters.EnumerateArray())
        {
            bool boss = monster.GetRawText().Contains("\"Boss\"", StringComparison.OrdinalIgnoreCase);
            species[i++] = (monster.GetProperty("id").GetString()!, monster.GetProperty("archetypeId").GetUInt16(), boss);
        }

        return species;
    }
}
