// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Globalization;
using System.Numerics;
using Carbon.App.Rendering.Feedback;
using Carbon.App.Rendering.Feedback.NumbersAndImpacts;
using Carbon.App.Rendering.World.Props;
using Carbon.App.Rendering.World.Terrain;
using Carbon.App.VectorArt.Rendering;
using Carbon.Graphics.Animation.Directions;
using Carbon.Graphics.Batching;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;
using Carbon.Graphics.Batching.Sprites;
using Carbon.Maps.Caverns;
using Carbon.Maps.Caverns.Kinds;
using Carbon.Maps.Data;
using Carbon.Maps.Generators;
using Carbon.Maps.Landmarks;
using Carbon.Maps.Streaming;

namespace Carbon.ScreenshotTool.Sheets;

/// <summary>
/// The great rock (ADR-228 D1) on the floor of each kind of mine (<c>great_rock.bmp</c> from <c>--showcase</c>), beside the
/// hero and a boulder, whole, cracked and gone; and <c>great_rock_break.bmp</c>, its breaking from the last blow on.
/// </summary>
internal sealed class GreatRockSheet : IShowcaseSheet
{
    private const float TileSize = 32f;
    private const float Zoom = 2f;
    private const int RowHeight = 140;
    private const float RockRadius = 21f;
    private const float FrameDt = 1f / 120f;
    private const int SearchCells = 40;

    private static readonly float[] s_wear = [1f, 0.75f, 0.45f, 0.15f];
    private static readonly float[] s_ages = [0f, 0.06f, 0.14f, 0.24f, 0.36f, 0.52f, 0.72f, 1.0f];
    private static readonly Vector2[] s_sides = [Vector2.Zero, new(-22f, -2f), new(22f, 2f)];
    private static readonly string[] s_columns = ["HERO", "BOULDER", "WHOLE", "WORN", "CRACKED", "SPLITTING", "GONE"];

    public void Draw(SheetSurface surface)
    {
        ChunkWorld2D caves = new(new CavernWorldGenerator(1337UL, 0.0008f, TileSize), tileSize: TileSize);
        using ChunkTerrainRenderer terrain = new(surface.Device, surface.Art);
        MineKind[] kinds = Enum.GetValues<MineKind>();
        this.DrawStates(surface, terrain, caves, kinds);
        this.DrawBreaking(surface, terrain, caves, kinds);
    }

    private void DrawStates(SheetSurface surface, ChunkTerrainRenderer terrain, ChunkWorld2D caves, MineKind[] kinds)
    {
        surface.Clear(new Vector4(0f, 0f, 0f, 1f));
        HeroFigures figures = new(surface);
        GeometryBatch geom = surface.Geometry;
        geom.MinLineThickness = HeroFigures.ArtPixel;
        for (int row = 0; row < kinds.Length; row++)
        {
            RectangleF view = Strip(surface, terrain, caves, kinds[row], row, out Matrix4x4 projection);
            geom.Begin(projection);
            float step = view.Width / s_columns.Length;
            float ground = view.Y + (view.Height * 0.68f);
            for (int col = 0; col < s_columns.Length; col++)
            {
                Vector2 at = new(view.X + ((col + 0.5f) * step), ground);
                switch (col)
                {
                    case 0:
                        figures.Draw(figures.Look(0, 0, 1), at + new Vector2(0f, 14f), Direction8.South, default);
                        break;
                    case 1:
                        MapProp boulder = Prop(MapPropKind.Boulder, at, 16f);
                        VectorPropRenderer.DrawGround(geom, in boulder, surface.Art);
                        break;
                    case 6:
                        MapProp gone = Gone(at);
                        GreatRockPainter.DrawRemnant(geom, in gone, surface.Art, kinds[row]);
                        break;
                    default:
                        MapProp rock = Worn(at, s_wear[col - 2]);
                        GreatRockPainter.Draw(geom, in rock, surface.Art, kinds[row]);
                        break;
                }
            }

            geom.End();
        }

        geom.MinLineThickness = 0f;
        Labels(surface, kinds, s_columns);
        surface.Save("great_rock.bmp");
    }

    private void DrawBreaking(SheetSurface surface, ChunkTerrainRenderer terrain, ChunkWorld2D caves, MineKind[] kinds)
    {
        surface.Clear(new Vector4(0f, 0f, 0f, 1f));
        GeometryBatch geom = surface.Geometry;
        geom.MinLineThickness = HeroFigures.ArtPixel;
        PropChipColors colors = new(surface.Art);
        for (int row = 0; row < kinds.Length; row++)
        {
            RectangleF view = Strip(surface, terrain, caves, kinds[row], row, out Matrix4x4 projection);
            geom.Begin(projection);
            float step = view.Width / s_ages.Length;
            for (int col = 0; col < s_ages.Length; col++)
            {
                Breaking(geom, surface, colors, kinds[row], new Vector2(view.X + ((col + 0.5f) * step), view.Y + (view.Height * 0.68f)), s_ages[col]);
            }

            geom.End();
        }

        geom.MinLineThickness = 0f;
        string[] ages = new string[s_ages.Length];
        for (int col = 0; col < ages.Length; col++)
        {
            ages[col] = string.Create(CultureInfo.InvariantCulture, $"{s_ages[col] * 1000f:0} MS");
        }

        Labels(surface, kinds, ages);
        surface.Save("great_rock_break.bmp");
    }

    // One frame of the fall the world plays for a rock: the rubble under it, the rock while it still stands, the debris.
    private static void Breaking(GeometryBatch geom, SheetSurface surface, PropChipColors colors, MineKind mine, Vector2 at, float age)
    {
        MapProp gone = Gone(at);
        if (age >= PropFallPose.EndSeconds(PropFallKind.Rock))
        {
            GreatRockPainter.DrawRemnant(geom, in gone, surface.Art, mine);
        }

        PropFallPose pose = PropFallPose.Sample(PropFallKind.Rock, age, reduceMotion: false);
        if (pose.Opacity > 0f)
        {
            MapProp rock = Worn(at, 0.01f);
            GreatRockPainter.Draw(geom, in rock, surface.Art, mine, scaleY: pose.ScaleY, alpha: (byte)(255f * pose.Opacity));
        }

        colors.UseMine(mine);
        DebrisParticleEmitter debris = new();
        Vector2 foot = at + new Vector2(0f, RockRadius * 0.5f);
        foreach (Vector2 side in s_sides)
        {
            debris.SpawnRubble(MapPropKind.GreatRock, foot + side, PropFallPose.EndSeconds(PropFallKind.Rock), colors);
        }
        for (float time = 0f; time < age; time += FrameDt)
        {
            debris.Update(FrameDt);
        }

        debris.Draw(geom);
    }

    private static MapProp Prop(MapPropKind kind, Vector2 at, float radius)
    {
        PropSite site = new((0, 0), at);
        return MapProp.Create(kind, in site, radius, isSolid: true, default);
    }

    private static MapProp Worn(Vector2 at, float share)
    {
        MapProp rock = Prop(MapPropKind.GreatRock, at, RockRadius);
        PropDestructibility whole = rock.Destructibility;
        return rock with { Destructibility = whole with { CurrentDurability = whole.MaxDurability * share } };
    }

    private static MapProp Gone(Vector2 at)
    {
        MapProp rock = Prop(MapPropKind.GreatRock, at, RockRadius);
        return rock with { Destructibility = rock.Destructibility with { CurrentDurability = 0f, IsDestroyed = true } };
    }

    // Bakes the floor of one kind of mine into one strip of the page and gives the world rectangle it shows.
    private static RectangleF Strip(SheetSurface surface, ChunkTerrainRenderer terrain, ChunkWorld2D caves, MineKind kind, int row, out Matrix4x4 projection)
    {
        Vector2 size = new Vector2(surface.Width, RowHeight - 2) / Zoom;
        Vector2 centre = FloorOf(caves, kind);
        RectangleF view = new(centre.X - (size.X * 0.5f), centre.Y - (size.Y * 0.5f), size.X, size.Y);
        surface.Device.SetViewport(0, surface.Height - ((row + 1) * RowHeight), (uint)surface.Width, RowHeight - 2);
        UndergroundSheet.Render(terrain, caves, in view);
        projection = Matrix4x4.CreateOrthographicOffCenter(view.X, view.X + view.Width, view.Y + view.Height, view.Y, -1f, 1f);
        return view;
    }

    // The middle of the first open stretch of floor, ten tiles by three, in a mine of this kind.
    private static Vector2 FloorOf(ChunkWorld2D caves, MineKind kind)
    {
        for (int cellY = -SearchCells; cellY < SearchCells; cellY++)
        {
            for (int cellX = -SearchCells; cellX < SearchCells; cellX++)
            {
                CaveEntranceSite site = caves.Generator.Caves!.GetCell(cellX, cellY);
                if (!site.Exists || MineCatalog.Shipped.KindOf(site.SurfaceBiome) != kind)
                {
                    continue;
                }

                for (int y = cellY * CaveEntranceResolver.CellSize; y < (cellY + 1) * CaveEntranceResolver.CellSize; y += 3)
                {
                    for (int x = cellX * CaveEntranceResolver.CellSize; x < (cellX + 1) * CaveEntranceResolver.CellSize; x += 3)
                    {
                        if (IsOpen(caves, x, y))
                        {
                            return new Vector2(x + 5f, y + 1.5f) * TileSize;
                        }
                    }
                }
            }
        }

        throw new InvalidOperationException($"No open floor in a {kind} mine near the origin.");
    }

    private static bool IsOpen(ChunkWorld2D caves, int left, int top)
    {
        for (int y = top; y < top + 3; y++)
        {
            for (int x = left; x < left + 10; x++)
            {
                if (caves.Generator.SampleTile(x, y).IsSolid)
                {
                    return false;
                }
            }
        }

        return true;
    }

    private static void Labels(SheetSurface surface, MineKind[] kinds, string[] columns)
    {
        surface.Device.SetViewport(0, 0, (uint)surface.Width, (uint)surface.Height);
        SpriteBatch sprites = surface.Sprites;
        sprites.Begin(DepthSortMode.Immediate, transformMatrix: surface.Screen);
        for (int row = 0; row < kinds.Length; row++)
        {
            surface.Label($"{kinds[row]} MINE".ToUpperInvariant(), new Vector2(6f, (row * RowHeight) + 3f), SheetColours.Gold, 0.65f);
        }

        float width = (float)surface.Width / columns.Length;
        for (int col = 0; col < columns.Length; col++)
        {
            surface.Label(columns[col], new Vector2(((col + 0.5f) * width) - 24f, (kinds.Length * RowHeight) + 4f), SheetColours.White, 0.65f);
        }

        sprites.End();
    }
}
