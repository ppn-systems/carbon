// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.IO;
using System.Numerics;
using System.Text.Json.Nodes;
using Silk.NET.OpenGL;
using Carbon.Contracts.Entities;
using Carbon.Desktop.Rendering.Capture;
using Carbon.Desktop.Rendering.Feedback;
using Carbon.Desktop.Rendering.World.Actors;
using Carbon.Desktop.VectorArt;
using Carbon.Desktop.VectorArt.Animation;
using Carbon.Desktop.VectorArt.Rendering;
using Carbon.Graphics.Animation.Directions;
using Carbon.Graphics.Batching;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;
using Carbon.Graphics.Batching.Sprites;
using Carbon.Graphics.Fonts.Rendering;
using Carbon.Graphics.Windowing.Abstractions;

namespace Carbon.ScreenshotTool;

/// <summary>
/// Film pages of the mounts (<c>mounts_*.bmp</c> from <c>--showcase</c>): each animal from the side, the front and behind,
/// standing, walking, through eight moments of the gallop, mounting and thrown, in solid black and with reduced motion.
/// The pictures come from the presenter the world uses.
/// </summary>
internal static class MountsFilmstrip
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

    /// <summary>Renders one page per animal into <paramref name="outputDir"/>.</summary>
    public static void Render(IGameWindow window, GeometryBatch geom, SpriteBatch sprites, BitmapFont font, VectorArtLibrary art, string artRoot, Matrix4x4 ortho, string outputDir)
    {
        if (art.DefaultCharacterRig is not { } hero)
        {
            return;
        }

        string black = SilhouetteOverlay(artRoot);
        VectorArtLibrary shadows = VectorArtLibrary.LoadFromDirectory(artRoot, [black]);
        foreach ((uint item, string file, float stride) in s_mounts)
        {
            if (!art.TryGetMount(item, out CompiledMountArt? mount) || !shadows.TryGetMount(item, out CompiledMountArt? silhouette))
            {
                continue;
            }

            window.Device.SetClearColor(new Vector4(0.30f, 0.45f, 0.24f, 1.0f));
            window.Device.Clear(ClearBufferMask.ColorBufferBit);
            geom.MinLineThickness = ArtPixel;
            geom.Begin(Matrix4x4.CreateScale(Zoom, Zoom, 1f) * ortho);
            for (int row = 0; row < s_rows.Length; row++)
            {
                for (int col = 0; col < s_columns.Length; col++)
                {
                    (_, Pose pose, float at, _) = s_columns[col];
                    Draw(geom, art, hero, mount, stride, pose, at, s_rows[row].Direction, FootAt(col, row), false, true);
                }
            }

            // The fourth row: solid black standing and at the gallop, then a standing animal and a mounting with reduced motion.
            for (int side = 0; side < s_rows.Length; side++)
            {
                Draw(geom, shadows, null, silhouette, stride, Pose.Stand, 0f, s_rows[side].Direction, FootAt(side, 3), false, true);
                Draw(geom, shadows, null, silhouette, stride, Pose.Gallop, 0.7f, s_rows[side].Direction, FootAt(3 + side, 3), false, true);
            }

            Draw(geom, art, hero, mount, stride, Pose.Graze, 0f, Direction8.East, FootAt(6, 3), false, true);
            Draw(geom, art, hero, mount, stride, Pose.Graze, 0f, Direction8.South, FootAt(7, 3), false, true);
            Draw(geom, art, hero, mount, stride, Pose.Stand, 0f, Direction8.East, FootAt(8, 3), true, true);
            Draw(geom, art, hero, mount, stride, Pose.Mount, 0.07f, Direction8.East, FootAt(9, 3), true, true);
            Draw(geom, art, hero, mount, stride, Pose.Thrown, 0.35f, Direction8.East, FootAt(10, 3), false, true);
            Draw(geom, art, hero, mount, stride, Pose.Thrown, 0.55f, Direction8.East, FootAt(11, 3), false, true);
            geom.End();
            geom.MinLineThickness = 0f;

            sprites.Begin(DepthSortMode.Immediate, transformMatrix: ortho);
            ColorRgba ink = new(0, 0, 0, 255);
            ColorRgba white = new(241, 245, 249, 255);
            sprites.DrawOutlinedString(font, $"{mount.Title.ToUpperInvariant()}: SIDE, FRONT, BACK; BLACK, GRAZING, REDUCE MOTION, THROWN", new Vector2(12f, 8f), white, ink, 1, 0.9f);
            for (int col = 0; col < s_columns.Length; col++)
            {
                sprites.DrawOutlinedString(font, s_columns[col].Label, new Vector2(FirstX + (col * Column) - 26f, 30f), white, ink, 1, 0.65f);
            }

            sprites.End();
            ScreenshotCapture.Capture(window.Device.Gl, window.Width, window.Height, Path.Combine(outputDir, file + ".bmp"));
        }

        Directory.Delete(black, recursive: true);
    }

    private static Vector2 FootAt(int col, int row) =>
        new((FirstX + (col * Column)) / Zoom, (FirstY + (row * Row)) / Zoom);

    // Plays the presenter up to the moment, then draws it, exactly as the world would.
    private static void Draw(GeometryBatch geom, VectorArtLibrary art, CompiledVectorRig? hero, CompiledMountArt mount, float stride, Pose pose, float at, Direction8 direction, Vector2 foot, bool reduced, bool detailed)
    {
        ActorAnimationTracker tracker = new();
        MountChoreography presenter = new(art, tracker);
        ImpactFeelOptions feel = new(ReduceMotion: reduced);
        Vector2 heading = direction switch
        {
            Direction8.South => Vector2.UnitY,
            Direction8.North => -Vector2.UnitY,
            Direction8.East or Direction8.West or Direction8.NorthEast or Direction8.NorthWest or Direction8.SouthEast or Direction8.SouthWest or _ => Vector2.UnitX,
        };
        float speed = pose == Pose.Walk ? 120f : 340f;
        Vector2 velocity = pose is Pose.Walk or Pose.Gallop ? heading * speed : Vector2.Zero;

        MountScene Frame(CompiledMountArt? ridden, float time, ActorVisualEffectMask effects = ActorVisualEffectMask.None)
        {
            RiderMoment rider = new(Rider, ridden, foot, direction, velocity, false, effects, true);
            return presenter.Prepare(in rider, feel, detailed, time);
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

        ActorFeedbackRenderer.DrawContactShadow(geom, foot, mount.ShadowRadius);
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
                foreach (string name in new System.Collections.Generic.List<string>(((System.Collections.Generic.IDictionary<string, JsonNode?>)palette).Keys))
                {
                    palette[name] = "#000000";
                }
            }

            File.WriteAllText(Path.Combine(target, Path.GetFileName(file)), node.ToJsonString());
        }

        return root;
    }
}
