// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.IO;
using System.Numerics;
using System.Text.Json.Nodes;
using Carbon.Contracts.Entities.Presence;
using Carbon.Desktop.Rendering.Common;
using Carbon.Desktop.Rendering.World.Actors.Motion;
using Carbon.Desktop.Rendering.World.Actors.Mounts;
using Carbon.Desktop.VectorArt;
using Carbon.Desktop.VectorArt.Animation.Compiled;
using Carbon.Desktop.VectorArt.Compilation;
using Carbon.Desktop.VectorArt.Compiled;
using Carbon.Desktop.VectorArt.Rendering;
using Carbon.Graphics.Animation.Directions;
using Carbon.Graphics.Batching;
using Carbon.Graphics.Batching.Geometry;
using Carbon.Graphics.Batching.Sprites;

namespace Carbon.ScreenshotTool.Sheets;

/// <summary>
/// Film pages of the mounts (<c>mounts_*.bmp</c> from <c>--showcase</c>): each animal from the side, the front and behind,
/// standing, walking, through eight moments of the gallop, mounting and thrown, in solid black and with reduced motion.
/// The pictures come from the presenter the world uses.
/// </summary>
internal sealed class MountsFilmstrip : IShowcaseSheet
{
    private const float Zoom = 2f;
    private const float ArtPixel = 1.5f;
    private const float Column = 100f;
    private const float Row = 142f;
    private const float FirstX = 58f;
    private const float FirstY = 140f;
    private const ulong Rider = 7UL;

    private enum Pose
    {
        Stand,
        Walk,
        Gallop,
        Graze,
        Mount,
        Thrown,
    }

    private static readonly (uint Item, string File, float Stride)[] s_mounts =
    [
        (440U, "mounts_horse", 140f),
        (441U, "mounts_wolf", 150f),
        (442U, "mounts_stag", 160f),
    ];

    private static readonly (string Label, Pose Pose, float At, bool Reduced)[] s_columns =
    [
        ("stand", Pose.Stand, 0.4f, false),
        ("walk", Pose.Walk, 0.3f, false),
        ("run .00", Pose.Gallop, 0.00f, false),
        ("run .12", Pose.Gallop, 0.12f, false),
        ("run .24", Pose.Gallop, 0.24f, false),
        ("run .36", Pose.Gallop, 0.36f, false),
        ("run .48", Pose.Gallop, 0.48f, false),
        ("run .60", Pose.Gallop, 0.60f, false),
        ("run .72", Pose.Gallop, 0.72f, false),
        ("run .86", Pose.Gallop, 0.86f, false),
        ("mount", Pose.Mount, 0.1f, false),
        ("thrown", Pose.Thrown, 0.15f, false),
    ];

    private static readonly (string Label, Direction8 Direction)[] s_rows =
        [("side", Direction8.East), ("front", Direction8.South), ("back", Direction8.North)];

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
        foreach ((uint item, string file, float stride) in s_mounts)
        {
            if (!art.TryGetRide(item, out CompiledRideArt? mount) || !shadows.TryGetRide(item, out CompiledRideArt? silhouette))
            {
                continue;
            }

            surface.Clear(new Vector4(0.30f, 0.45f, 0.24f, 1.0f));
            geom.MinLineThickness = ArtPixel;
            geom.Begin(Matrix4x4.CreateScale(Zoom, Zoom, 1f) * surface.Screen);
            for (int row = 0; row < s_rows.Length; row++)
            {
                for (int col = 0; col < s_columns.Length; col++)
                {
                    (_, Pose pose, float at, _) = s_columns[col];
                    Draw(geom, new Model(art, hero, mount, stride), new Shot(pose, at, false), s_rows[row].Direction, FootAt(col, row));
                }
            }

            // The fourth row: solid black standing and at the gallop, then a standing animal and a mounting with reduced motion.
            for (int side = 0; side < s_rows.Length; side++)
            {
                Draw(geom, new Model(shadows, null, silhouette, stride), new Shot(Pose.Stand, 0f, false), s_rows[side].Direction, FootAt(side, 3));
                Draw(geom, new Model(shadows, null, silhouette, stride), new Shot(Pose.Gallop, 0.7f, false), s_rows[side].Direction, FootAt(3 + side,
                    3));
            }

            Draw(geom, new Model(art, hero, mount, stride), new Shot(Pose.Graze, 0f, false), Direction8.East, FootAt(6, 3));
            Draw(geom, new Model(art, hero, mount, stride), new Shot(Pose.Graze, 0f, false), Direction8.South, FootAt(7, 3));
            Draw(geom, new Model(art, hero, mount, stride), new Shot(Pose.Stand, 0f, true), Direction8.East, FootAt(8, 3));
            Draw(geom, new Model(art, hero, mount, stride), new Shot(Pose.Mount, 0.07f, true), Direction8.East, FootAt(9, 3));
            Draw(geom, new Model(art, hero, mount, stride), new Shot(Pose.Thrown, 0.35f, false), Direction8.East, FootAt(10, 3));
            Draw(geom, new Model(art, hero, mount, stride), new Shot(Pose.Thrown, 0.55f, false), Direction8.East, FootAt(11, 3));
            geom.End();
            geom.MinLineThickness = 0f;

            sprites.Begin(DepthSortMode.Immediate, transformMatrix: surface.Screen);
            surface.Label($"{mount.Title.ToUpperInvariant()}: SIDE, FRONT, BACK; BLACK, GRAZING, REDUCE MOTION, THROWN", new Vector2(12f, 8f),
                SheetColours.White, 0.9f);
            for (int col = 0; col < s_columns.Length; col++)
            {
                surface.Label(s_columns[col].Label, new Vector2(FirstX + (col * Column) - 26f, 30f), SheetColours.White, 0.65f);
            }

            sprites.End();
            surface.Save(file + ".bmp");
        }

        Directory.Delete(black, recursive: true);
    }

    private static Vector2 FootAt(int col, int row) =>
        new((FirstX + (col * Column)) / Zoom, (FirstY + (row * Row)) / Zoom);

    // Plays the presenter up to the moment, then draws it, exactly as the world would.
    private static void Draw(GeometryBatch geom, in Model model, in Shot shot, Direction8 direction, Vector2 foot)
    {
        (VectorArtLibrary art, CompiledVectorRig? hero, CompiledRideArt mount, float stride) = model;
        (Pose pose, float at, bool reduced) = shot;
        FigureAnimator tracker = new();
        MountChoreography presenter = new(art, tracker);
        ImpactFeelOptions feel = new(ReduceMotion: reduced);
        Vector2 heading = direction switch
        {
            Direction8.South => Vector2.UnitY,
            Direction8.North => -Vector2.UnitY,
            Direction8.East or Direction8.West or Direction8.NorthEast or Direction8.NorthWest
                or Direction8.SouthEast or Direction8.SouthWest or _ => Vector2.UnitX,
        };
        float speed = pose == Pose.Walk ? 120f : 340f;
        Vector2 velocity = pose is Pose.Walk or Pose.Gallop ? heading * speed : Vector2.Zero;

        MountScene Frame(CompiledRideArt? ridden, float time, ActorVisualEffectMask effects = ActorVisualEffectMask.None)
        {
            RiderMoment rider = new(Rider, ridden, foot, direction, velocity, false, effects, true);
            return presenter.Prepare(in rider, feel, detailed: true, time);
        }

        float now = 10f;
        MountScene scene;
        switch (pose)
        {
            case Pose.Walk:
            case Pose.Gallop:
                // Run until the stride phase comes round to the one wanted.
                ulong key = MountChoreography.MountKey(Rider);
                float phase = key % 7 * 0.13f % 1f;
                _ = Frame(mount, now);
                float cycle = pose == Pose.Walk ? 70f : stride;
                float wanted = (((at - phase) % 1f) + 1f) % 1f;
                float left = (wanted + 3f) * cycle;
                scene = default;
                while (left > 0.001f)
                {
                    float step = MathF.Min(left, speed * 0.05f);
                    now += step / speed;
                    left -= step;
                    scene = Frame(mount, now);
                }

                break;
            case Pose.Mount:
                _ = Frame(null, now);
                _ = Frame(mount, now + 0.01f);
                scene = Frame(mount, now + 0.01f + at);
                break;
            case Pose.Thrown:
                _ = Frame(mount, now);
                _ = Frame(null, now + 0.01f, ActorVisualEffectMask.Unsaddled);
                scene = Frame(null, now + 0.01f + at, ActorVisualEffectMask.Unsaddled);
                break;
            case Pose.Graze:
                _ = Frame(mount, now);
                scene = Frame(mount, now + 8f);
                break;
            case Pose.Stand:
            default:
                _ = Frame(mount, now);
                scene = Frame(mount, now + at);
                break;
        }

        ContactShadow.Draw(geom, foot, mount.ShadowRadius);
        MountPresenter.DrawBehind(geom, in scene);
        if (hero is not null)
        {
            string clip = scene.RiderClip ?? "idle";
            VectorRigRenderer.DrawEntityRig(geom, hero, scene.RiderFoot, direction, clip, 0.2f, isNormalized: false, tilt: scene.RiderTilt, art: art);
        }

        MountPresenter.DrawFront(geom, in scene);
    }

    // The same mounts with every colour black, loaded the way a mod would replace them.
    private static string SilhouetteOverlay(string artRoot)
    {
        string root = Directory.CreateTempSubdirectory("carbon-mount-shadows").FullName;
        string source = Path.Combine(artRoot, "mounts");
        string target = Directory.CreateDirectory(Path.Combine(root, "mounts")).FullName;
        foreach (string file in Directory.GetFiles(source, "*.cvg.json"))
        {
            JsonNode node = JsonNode.Parse(File.ReadAllText(file))!;
            if (node["palette"] is JsonObject palette)
            {
                foreach (string name in new System.Collections.Generic.List<string>(((System.Collections.Generic.IDictionary<string,
                    JsonNode?>)palette).Keys))
                {
                    palette[name] = "#000000";
                }
            }

            File.WriteAllText(Path.Combine(target, Path.GetFileName(file)), node.ToJsonString());
        }

        return root;
    }

    private readonly record struct Model(VectorArtLibrary Art, CompiledVectorRig? Hero, CompiledRideArt Mount, float Stride);

    private readonly record struct Shot(Pose Pose, float At, bool Reduced);
}
