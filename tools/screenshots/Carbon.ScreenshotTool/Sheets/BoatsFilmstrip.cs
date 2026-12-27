// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.IO;
using System.Numerics;
using System.Text.Json.Nodes;
using Carbon.Maps.Streaming;
using Carbon.Maps.Hydrology;
using Carbon.Maps.Generators;
using Carbon.Maps.Data;
using Carbon.Maps.Biomes;
using Carbon.Desktop.Rendering.Atmospherics;
using Carbon.Desktop.Rendering.Feedback;
using Carbon.Desktop.Rendering.World.Actors;
using Carbon.Desktop.Rendering.World.Boats;
using Carbon.Desktop.VectorArt;
using Carbon.Desktop.VectorArt.Animation;
using Carbon.Desktop.VectorArt.Compilation;
using Carbon.Desktop.VectorArt.Rendering;
using Carbon.Graphics.Animation.Directions;
using Carbon.Graphics.Batching;
using Carbon.Graphics.Batching.Geometry;
using Carbon.Graphics.Batching.Sprites;

namespace Carbon.ScreenshotTool.Sheets;

/// <summary>
/// Film pages of the boats (<c>boats_*.bmp</c> from <c>--showcase</c>): each boat in its four facings at rest, through
/// four moments of a stroke or three fillings of the sail, boarding, in solid black and on Low. The pictures come from
/// the choreography and the presenter the world uses.
/// </summary>
internal sealed class BoatsFilmstrip : IShowcaseSheet
{
    private const float Zoom = 2f;
    private const float ArtPixel = 1.5f;
    private const float Column = 137f;
    private const float Row = 172f;
    private const float FirstX = 66f;
    private const float FirstY = 172f;
    private const ulong Sailor = 7UL;
    private const int SeaMargin = 8;
    private const int SeaReach = 64;

    private static readonly (uint Item, string File)[] s_boats = [(403U, "boats_wood"), (404U, "boats_sail")];

    private static readonly (string Label, Direction8 Direction)[] s_rows =
        [("east", Direction8.East), ("west", Direction8.West), ("south", Direction8.South), ("north", Direction8.North)];

    private static readonly string[] s_columns = ["rest", "A", "B", "C", "D", "boarding", "low", "black", "black rest"];

    private static readonly ChunkWorld2D s_sea = Sea();

    public void Draw(SheetSurface surface)
    {
        GeometryBatch geom = surface.Geometry;
        SpriteBatch sprites = surface.Sprites;
        VectorArtLibrary art = surface.Art;
        string artRoot = VectorArtValidator.TryFindArtRootDirectory()!;
        if (art.DefaultCharacterRig is not { } hero)
        {
            return;
        }

        string black = SilhouetteOverlay(artRoot);
        VectorArtLibrary shadows = VectorArtLibrary.LoadFromDirectory(artRoot, [black]);
        foreach ((uint item, string file) in s_boats)
        {
            if (!art.TryGetRide(item, out CompiledRideArt? boat) || !shadows.TryGetRide(item, out CompiledRideArt? silhouette))
            {
                continue;
            }

            surface.Clear(SheetColours.Water);
            geom.MinLineThickness = ArtPixel;
            geom.Begin(Matrix4x4.CreateScale(Zoom, Zoom, 1f) * surface.Screen);
            for (int row = 0; row < s_rows.Length; row++)
            {
                Direction8 direction = s_rows[row].Direction;
                Draw(geom, new Model(art, hero, boat), direction, FootAt(0, row), new Shot(0f, false, 0f, true));
                for (int i = 0; i < 4; i++)
                {
                    // Four moments of a stroke, or slack, half, full and full again of the sail.
                    float amount = boat.Drive == RideDrive.Oars ? new[] { 0.05f, 0.3f, 0.6f, 0.85f }[i] : new[] { 0f, 0.5f, 1f, 1f }[i];
                    Draw(geom, new Model(art, hero, boat), direction, FootAt(1 + i, row), new Shot(amount, true, 0f, true));
                }

                Draw(geom, new Model(art, hero, boat), direction, FootAt(5, row), new Shot(0f, false, 0.08f, true));
                geom.MinLineThickness = 0f;
                Draw(geom, new Model(art, hero, boat), direction, FootAt(6, row), new Shot(0.3f, true, 0f, false));
                geom.MinLineThickness = ArtPixel;
                Draw(geom, new Model(shadows, null, silhouette), direction, FootAt(7, row), new Shot(0.3f, true, 0f, true));
                Draw(geom, new Model(shadows, null, silhouette), direction, FootAt(8, row), new Shot(0f, false, 0f, true));
            }

            geom.End();
            geom.MinLineThickness = 0f;

            sprites.Begin(DepthSortMode.Immediate, transformMatrix: surface.Screen);
            surface.Label($"{boat.Title.ToUpperInvariant()}: EAST, WEST, SOUTH, NORTH", new Vector2(12f, 8f), SheetColours.White, 0.9f);
            for (int col = 0; col < s_columns.Length; col++)
            {
                surface.Label(s_columns[col], new Vector2(FirstX + (col * Column) - 26f, 30f), SheetColours.White, 0.65f);
            }

            sprites.End();
            surface.Save(file + ".bmp");
        }

        Directory.Delete(black, recursive: true);
    }

    private static Vector2 FootAt(int col, int row) =>
        new((FirstX + (col * Column)) / Zoom, (FirstY + (row * Row)) / Zoom);

    // Plays the choreography up to the moment, then draws it, exactly as the world would.
    private static void Draw(GeometryBatch geom, in Model model, Direction8 direction, Vector2 foot, in Shot shot)
    {
        (VectorArtLibrary art, CompiledVectorRig? hero, CompiledRideArt boat) = model;
        (float amount, bool underway, float boarding, bool detailed) = shot;
        BoatChoreography choreography = new();
        ImpactFeelOptions feel = new();
        Vector2 heading = direction.ToVector();
        float speed = underway ? 100f : 0f;

        BoatScene Frame(CompiledRideArt? aboard, float time)
        {
            BoatSailor sailor = new(Sailor, aboard, foot, direction, heading * speed);
            return choreography.Prepare(in sailor, feel, detailed, time);
        }

        BoatScene scene;
        if (boarding > 0f)
        {
            _ = Frame(null, 10f);
            _ = Frame(boat, 10.01f);
            scene = Frame(boat, 10.01f + boarding);
        }
        else
        {
            // Under way long enough to have settled, then on until the stroke or the gust is the one wanted.
            float now = 10f;
            scene = Frame(boat, now);
            float travelled = 0f;
            for (int i = 0; i < 4000; i++)
            {
                now += 0.01f;
                travelled += speed * 0.01f;
                scene = Frame(boat, now);
                if (i < 150)
                {
                    continue;
                }

                if (!underway)
                {
                    break;
                }

                bool there = boat.Drive == RideDrive.Oars
                    ? MathF.Abs(BoatStroke.Phase(travelled) - amount) < 0.02f
                    : SailFill.Of(amount > 0f ? 1f : 0f, new WindField(now, 0f).Gust(foot)) == amount;
                if (there || (boat.Drive == RideDrive.Sail && amount == 0f))
                {
                    break;
                }
            }
        }

        ActorFeedbackRenderer.DrawContactShadow(geom, foot, boat.ShadowRadius);
        BoatWakePainter.Draw(geom, choreography.Wake, s_sea, scene.Time, scene.Still);
        BoatPresenter.DrawBehind(geom, in scene, s_sea);
        if (hero is not null)
        {
            string clip = scene.SailorClip ?? "idle";
            float time = scene.SailorFollowsStroke ? scene.Stroke : 0.2f;
            VectorRigRenderer.DrawEntityRig(geom, hero, scene.SailorFoot, direction, clip, time, isNormalized: scene.SailorFollowsStroke, art: art);
        }

        BoatPresenter.DrawFront(geom, in scene, s_sea);
    }

    // Open water under the whole sheet, which is what a waterline and a wake are drawn on.
    private static ChunkWorld2D Sea()
    {
        ChunkWorld2D world = new(new ProceduralWorldGenerator(1337UL), 32f);
        MapTile water = new(BiomeKind.ShallowWater, WaterDepth.ToElevation(0.03f), 0.5f, 0.5f, false, 0);
        for (int y = -SeaMargin; y <= SeaReach; y++)
        {
            for (int x = -SeaMargin; x <= SeaReach; x++)
            {
                world.Chunks.GetOrCreate(Chunk2D.ToChunkCoord(x), Chunk2D.ToChunkCoord(y))
                    .SetTile(Chunk2D.ToLocalCoord(x), Chunk2D.ToLocalCoord(y), in water);
            }
        }

        return world;
    }

    // The same boats with every colour black, loaded the way a mod would replace them.
    private static string SilhouetteOverlay(string artRoot)
    {
        string root = Directory.CreateTempSubdirectory("carbon-boat-shadows").FullName;
        string source = Path.Combine(artRoot, "boats");
        string target = Directory.CreateDirectory(Path.Combine(root, "boats")).FullName;
        foreach (string file in Directory.GetFiles(source, "*.cvg.json"))
        {
            JsonNode node = JsonNode.Parse(File.ReadAllText(file))!;
            if (node["shapes"] is JsonArray shapes)
            {
                foreach (JsonNode? shape in shapes)
                {
                    shape!["color"] = "#000000";
                    if (shape["outlineColor"] is not null)
                    {
                        shape["outlineColor"] = "#000000";
                    }
                }
            }

            File.WriteAllText(Path.Combine(target, Path.GetFileName(file)), node.ToJsonString());
        }

        return root;
    }

    private readonly record struct Model(VectorArtLibrary Art, CompiledVectorRig? Hero, CompiledRideArt Boat);

    private readonly record struct Shot(float Amount, bool Underway, float Boarding, bool Detailed);
}
