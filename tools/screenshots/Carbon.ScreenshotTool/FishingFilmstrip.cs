// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.IO;
using System.Numerics;
using Silk.NET.OpenGL;
using Carbon.Contracts.Items;
using Carbon.Desktop.Abstractions.World;
using Carbon.Desktop.Rendering.Capture;
using Carbon.Desktop.Rendering.Feedback;
using Carbon.Desktop.Rendering.World.Actors;
using Carbon.Desktop.Rendering.World.Fishing;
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
using Carbon.Items.Definitions;

namespace Carbon.ScreenshotTool;

/// <summary>
/// Film pages of a cast (<c>fishing.bmp</c> and <c>fishing_ends.bmp</c> from <c>--showcase</c>): every moment of its story
/// east, west, north and south, the three rarities and the three rods. The pictures come from the story, the poser and the
/// presenter the world uses.
/// </summary>
internal static class FishingFilmstrip
{
    private const float Zoom = 2f;
    private const float ArtPixel = 1.5f;
    private const float Tile = 8f;
    private const float Column = 160f;
    private const float Row = 168f;
    private const float FirstY = 160f;

    // The first page holds a fifth row, so its rows stand closer, those who face up and down the page less off their line.
    private const float CloseRow = 138f;
    private const float CloseFirstY = 128f;
    private const float CloseShare = 0.4f;
    private const uint IronRod = 372U;
    private const uint Minnow = 374U;

    private static readonly uint[] s_rods = [371U, IronRod, 373U];
    private static readonly (uint Fish, ItemRarity Rarity)[] s_fish = [(Minnow, ItemRarity.Common), (379U, ItemRarity.Uncommon), (380U, ItemRarity.Rare)];
    private static readonly Direction8[] s_rows = [Direction8.East, Direction8.West, Direction8.North, Direction8.South];

    private static readonly Shot[] s_first =
    [
        new("rest", FishingPhase.None, 0f),
        new("wind", FishingPhase.Waiting, 0.1f),
        new("flight", FishingPhase.Waiting, 0.38f),
        new("wait", FishingPhase.Waiting, 1.8f),
        new("nibble", FishingPhase.Waiting, -1f),
        new("bite", FishingPhase.Bite, 0.2f),
        new("drawn in", FishingPhase.Caught, 0.12f),
        new("leap", FishingPhase.Caught, 0.5f),
    ];

    private static readonly Shot[] s_second =
    [
        new("held", FishingPhase.Caught, CastStory.LiftSeconds + 0.4f),
        new("early", FishingPhase.Missed, 0.28f),
        new("snapped", FishingPhase.Missed, 0.2f, AfterBite: true),
        new("sinking", FishingPhase.Missed, 0.75f, AfterBite: true),
        new("called off", FishingPhase.Cancelled, 0.2f),
        new("low wait", FishingPhase.Waiting, 1.8f, Low: true),
        new("low bite", FishingPhase.Bite, 0.2f, Low: true),
        new("low held", FishingPhase.Caught, CastStory.LiftSeconds + 0.4f, Low: true),
    ];

    // What another angler looks like: the word told of the cast and how long ago.
    private static readonly (string Label, SeenCast Cast, float Age)[] s_seen =
    [
        ("thrown", SeenCast.Thrown, 0.38f),
        ("found lying", SeenCast.Lying, 0.6f),
        ("as it ends", SeenCast.Landed, 0.2f),
        ("landed", SeenCast.Landed, SeenCastStory.BiteSeconds + 0.5f),
        ("held", SeenCast.Landed, SeenCastStory.BiteSeconds + CastStory.LiftSeconds + 0.4f),
        ("got away", SeenCast.GotAway, SeenCastStory.BiteSeconds + 0.2f),
        ("came back bare", SeenCast.Empty, 0.28f),
        ("wound in", SeenCast.CalledOff, 0.2f),
    ];

    /// <summary>Renders the pages into <paramref name="outputDir"/>.</summary>
    public static void Render(IGameWindow window, GeometryBatch geom, SpriteBatch sprites, BitmapFont font, VectorArtLibrary art, Matrix4x4 ortho, string outputDir)
    {
        if (art.DefaultCharacterRig is not { } hero || !art.TryGetItem(IronRod, out CompiledItemVectorArt? iron))
        {
            return;
        }

        Begin(window, geom, ortho);
        for (int row = 0; row < s_rows.Length; row++)
        {
            for (int col = 0; col < s_first.Length; col++)
            {
                Cell(geom, art, hero, iron, FootAt(col, row, s_rows[row], CloseRow, CloseFirstY, CloseShare), s_rows[row], s_first[col], s_fish[0]);
            }
        }

        for (int col = 0; col < s_seen.Length; col++)
        {
            Seen(geom, art, hero, iron, FootAt(col, s_rows.Length, Direction8.East, CloseRow, CloseFirstY), col, s_fish[0]);
        }

        End(window, geom, sprites, font, ortho, s_first, "A CAST: EAST, WEST, NORTH, SOUTH; LAST ROW AS OTHERS SEE IT", Path.Combine(outputDir, "fishing.bmp"), seen: true);

        Begin(window, geom, ortho);
        for (int col = 0; col < s_second.Length; col++)
        {
            Cell(geom, art, hero, iron, FootAt(col, 0, Direction8.East), Direction8.East, s_second[col], s_fish[0]);
            Cell(geom, art, hero, iron, FootAt(col, 1, Direction8.West), Direction8.West, s_second[col], s_fish[0]);
        }

        for (int i = 0; i < s_fish.Length; i++)
        {
            Cell(geom, art, hero, iron, FootAt(i * 2, 2, Direction8.East), Direction8.East, s_first[6], s_fish[i]);
            Cell(geom, art, hero, iron, FootAt((i * 2) + 1, 2, Direction8.East), Direction8.East, s_second[0], s_fish[i]);
        }

        for (int i = 0; i < s_rods.Length; i++)
        {
            if (art.TryGetItem(s_rods[i], out CompiledItemVectorArt? rod))
            {
                Cell(geom, art, hero, rod, FootAt(i * 2, 3, Direction8.East), Direction8.East, s_first[0], s_fish[0]);
                Cell(geom, art, hero, rod, FootAt((i * 2) + 1, 3, Direction8.East), Direction8.East, s_first[5], s_fish[0]);
            }
        }

        End(window, geom, sprites, font, ortho, s_second, "ENDS AND LOW: EAST, WEST; RARITIES; WOOD, IRON, CRYSTAL", Path.Combine(outputDir, "fishing_ends.bmp"), seen: false);
    }

    private static void Begin(IGameWindow window, GeometryBatch geom, Matrix4x4 ortho)
    {
        window.Device.SetClearColor(new Vector4(0.22f, 0.52f, 0.64f, 1.0f));
        window.Device.Clear(ClearBufferMask.ColorBufferBit);
        geom.MinLineThickness = ArtPixel;
        geom.Begin(Matrix4x4.CreateScale(Zoom, Zoom, 1f) * ortho);
    }

    private static void End(
        IGameWindow window, GeometryBatch geom, SpriteBatch sprites, BitmapFont font, Matrix4x4 ortho, Shot[] shots, string title, string path, bool seen)
    {
        geom.End();
        geom.MinLineThickness = 0f;
        sprites.Begin(DepthSortMode.Immediate, transformMatrix: ortho);
        ColorRgba ink = new(0, 0, 0, 255);
        ColorRgba white = new(241, 245, 249, 255);
        sprites.DrawOutlinedString(font, title, new Vector2(12f, 8f), white, ink, 0.9f);
        for (int col = 0; col < shots.Length; col++)
        {
            sprites.DrawOutlinedString(font, shots[col].Label, new Vector2((col * Column) + 60f, 30f), white, ink, 0.65f);
        }

        for (int col = 0; seen && col < s_seen.Length; col++)
        {
            float under = CloseFirstY + (s_rows.Length * CloseRow) + 14f;
            sprites.DrawOutlinedString(font, s_seen[col].Label, new Vector2((col * Column) + 24f, under), white, ink, 0.65f);
        }

        sprites.End();
        ScreenshotCapture.Capture(window.Device.Gl, window.Width, window.Height, path);
    }

    // The figure stands away from where it casts, so the whole cast stays in its cell.
    private static Vector2 FootAt(int col, int row, Direction8 direction, float pitch = Row, float first = FirstY, float share = 1f)
    {
        float x = direction == Direction8.East ? 46f : direction == Direction8.West ? 114f : 80f;
        float y = direction == Direction8.South ? -40f : direction == Direction8.North ? 30f : 0f;
        return new Vector2((col * Column) + x, first + (row * pitch) + (y * share)) / Zoom;
    }

    // Tells the director what the server would have, at the times it would have, then draws the last of it.
    private static void Cell(
        GeometryBatch geom,
        VectorArtLibrary art,
        CompiledVectorRig hero,
        CompiledItemVectorArt rod,
        Vector2 foot,
        Direction8 direction,
        in Shot shot,
        (uint Fish, ItemRarity Rarity) catchOf)
    {
        geom.MinLineThickness = shot.Low ? 0f : ArtPixel;
        float reach = direction == Direction8.South ? 30f : direction == Direction8.North ? 40f : 42f;
        Vector2 water = foot + (direction.ToVector() * reach);
        int tx = (int)MathF.Floor(water.X / Tile);
        int ty = (int)MathF.Floor(water.Y / Tile);
        CastDirector director = new();
        ImpactFeelOptions feel = new();

        CastScene At(FishingPhase said, float time)
        {
            FishingView view = new(said, tx, ty, catchOf.Fish);
            return director.Prepare(in view, foot, Tile, true, feel, time);
        }

        float age = shot.Age < 0f ? NibbleAt(NibbleSchedule.SeedOf(tx, ty)) : shot.Age;
        CastScene scene = default;
        if (shot.Phase == FishingPhase.Waiting)
        {
            _ = At(shot.Phase, 10f);
            scene = At(shot.Phase, 10f + age);
        }
        else if (shot.Phase != FishingPhase.None)
        {
            _ = At(FishingPhase.Waiting, 6f);
            if (shot.AfterBite)
            {
                _ = At(FishingPhase.Bite, 9f);
            }

            _ = At(shot.Phase, 10f);
            scene = At(shot.Phase, 10f + age);
        }

        Figure(geom, art, hero, rod, foot, direction, in scene, catchOf.Rarity);
        FishingPresenter.DrawBiteMark(geom, in scene, foot);
    }

    // The same cast as another sees it: told as the server tells it, and drawn without the mark of a bite.
    private static void Seen(
        GeometryBatch geom, VectorArtLibrary art, CompiledVectorRig hero, CompiledItemVectorArt rod, Vector2 foot, int col, (uint Fish, ItemRarity Rarity) catchOf)
    {
        geom.MinLineThickness = ArtPixel;
        Vector2 water = foot + (Direction8.East.ToVector() * 42f);
        RemoteCast cast = new(s_seen[col].Cast, (int)MathF.Floor(water.X / Tile), (int)MathF.Floor(water.Y / Tile), (ushort)catchOf.Fish, s_seen[col].Age);
        CastScene scene = CastDirector.OfAnother(in cast, foot, Tile, true, false, new ImpactFeelOptions(), 10f + cast.Age);
        Figure(geom, art, hero, rod, foot, Direction8.East, in scene, catchOf.Rarity);
    }

    private static void Figure(
        GeometryBatch geom,
        VectorArtLibrary art,
        CompiledVectorRig hero,
        CompiledItemVectorArt rod,
        Vector2 foot,
        Direction8 direction,
        in CastScene scene,
        ItemRarity rarity)
    {
        CastPose pose = CastPoser.Of(in scene, foot);
        ActorFeedbackRenderer.DrawContactShadow(geom, foot, 9f);
        HeldTip tip = new();
        VectorRigRenderer.DrawEntityRig(
            geom, hero, foot, scene.Shows ? scene.Facing : direction, pose.Clip ?? "idle", 0.2f, isNormalized: false,
            equippedItem: pose.ShowsRod ? rod : null, art: art, heldTipAngle: scene.Shows ? pose.RodAngle : null, heldTip: tip,
            heldBend: pose.Bend);
        FishingPresenter.Draw(geom, art, in scene, tip.Position ?? foot, foot, rarity);
    }

    // The first moment the float of this seed twitches, a little way in.
    private static float NibbleAt(uint seed)
    {
        float age = NibbleSchedule.FirstSeconds;
        while (!NibbleSchedule.TryAt(age, seed, out _))
        {
            age += 0.02f;
        }

        return age + 0.05f;
    }

    private readonly record struct Shot(string Label, FishingPhase Phase, float Age, bool AfterBite = false, bool Low = false);
}
