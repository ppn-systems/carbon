// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.IO;
using System.Numerics;
using Silk.NET.OpenGL;
using Carbon.Desktop.Rendering.Capture;
using Carbon.Desktop.VectorArt;
using Carbon.Desktop.VectorArt.Animation;
using Carbon.Desktop.VectorArt.Characters;
using Carbon.Desktop.VectorArt.Rendering;
using Carbon.Graphics.Animation.Directions;
using Carbon.Graphics.Batching;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;
using Carbon.Graphics.Batching.Sprites;
using Carbon.Graphics.Fonts.Rendering;
using Carbon.Graphics.OpenGL.States;
using Carbon.Graphics.Windowing.Abstractions;
using Carbon.Progression.Actors;

namespace Carbon.ScreenshotTool;

/// <summary>
/// The villagers from <c>--showcase</c>: <c>villagers.bmp</c> and <c>villagers_more.bmp</c> turn each one front, side and
/// back and put all of them in solid black (a trade has to be named from its outline), <c>villagers_idle*.bmp</c> sample
/// every idle loop at six times and <c>villagers_stroll*.bmp</c> the walk.
/// </summary>
internal static class VillagerSheet
{
    private const float Zoom = 2f;
    private const int Times = 6;

    // The two the actor catalog has no constant for.
    private const ushort WanderingTrader = 212;
    private const ushort Elder = 215;

    // Archetype, short name, and the seconds of its idle loop that show its work.
    private static readonly (ushort Id, string Name, float[] Seconds)[] s_villagers =
    [
        (WorldActorCatalog.VillageMerchant, "merchant", [0f, 1.4f, 2.0f, 2.55f, 2.9f, 3.6f]),
        (WorldActorCatalog.GeneralTrader, "general", [0f, 1.9f, 2.1f, 2.9f, 3.7f, 7.6f]),
        (WanderingTrader, "wanderer", [0f, 1.75f, 2.4f, 2.9f, 3.4f, 7.0f]),
        (WorldActorCatalog.OreBroker, "ore broker", [0f, 2.4f, 2.9f, 3.4f, 4.4f, 7.6f]),
        (WorldActorCatalog.Provisioner, "provisioner", [0f, 2.25f, 2.5f, 3.3f, 3.6f, 7.0f]),
        (WorldActorCatalog.ScrollMerchant, "scrolls", [0f, 2.0f, 2.9f, 3.9f, 5.0f, 7.4f]),
        (WorldActorCatalog.ShrineKeeper, "shrine", [0f, 2.3f, 2.9f, 3.5f, 4.4f, 8.2f]),
        (WorldActorCatalog.TowerKeeper, "tower", [0f, 2.12f, 2.25f, 2.37f, 4.5f, 6.2f]),
        (WorldActorCatalog.RiftKeeper, "rift", [0f, 0.6f, 1.3f, 2.0f, 2.7f, 3.4f]),
        (WorldActorCatalog.FestivalKeeper, "festival", [0f, 2.2f, 2.4f, 2.8f, 4.0f, 6.0f]),
        (Elder, "elder", [0f, 3.4f, 4.1f, 4.6f, 9.4f, 11.0f]),
        (WorldActorCatalog.MasterBlacksmith, "smith", [0f, 0.6f, 0.8f, 1.6f, 5.4f, 6.8f]),
        (WorldActorCatalog.VillageGuard, "guard", [0f, 2.9f, 5.2f, 7.0f, 9.3f, 11.0f]),
        (WorldActorCatalog.FortuneTeller, "fortune", [0f, 3.2f, 4.0f, 4.7f, 6.6f, 9.0f]),
        (WorldActorCatalog.Auctioneer, "auctioneer", [0f, 1.45f, 2.35f, 3.6f, 7.8f, 9.7f]),
    ];

    // All fifteen have work of their own; the first page turns ten of them, the second the other five.
    private const int PerPage = 10;

    private static readonly ColorRgba s_backdrop = new(96, 108, 92, 255);
    private static readonly ColorRgba s_paper = new(226, 228, 232, 255);
    private static readonly ColorRgba s_shadow = new(18, 22, 40, 90);

    /// <summary>Renders the three pages and captures them into <paramref name="outputDir"/>.</summary>
    public static void Render(
        IGameWindow window,
        GeometryBatch geom,
        SpriteBatch sprites,
        BitmapFont font,
        VectorArtLibrary art,
        Matrix4x4 ortho,
        string outputDir)
    {
        RenderTurnAround(window, geom, sprites, font, art, ortho, 0, Path.Combine(outputDir, "villagers.bmp"));
        RenderTurnAround(window, geom, sprites, font, art, ortho, PerPage, Path.Combine(outputDir, "villagers_more.bmp"));
        RenderLoop(window, geom, sprites, font, art, ortho, "idle", 0, Path.Combine(outputDir, "villagers_idle.bmp"));
        RenderLoop(window, geom, sprites, font, art, ortho, "idle", PerPage, Path.Combine(outputDir, "villagers_idle_more.bmp"));
        RenderLoop(window, geom, sprites, font, art, ortho, "walk", 0, Path.Combine(outputDir, "villagers_stroll.bmp"));
        RenderLoop(window, geom, sprites, font, art, ortho, "walk", PerPage, Path.Combine(outputDir, "villagers_stroll_more.bmp"));
        geom.MinLineThickness = 0f;
    }

    // Front, side and back of a page of villagers, the guard also after dark, and under them everybody in solid black.
    private static void RenderTurnAround(IGameWindow window, GeometryBatch geom, SpriteBatch sprites, BitmapFont font, VectorArtLibrary art, Matrix4x4 ortho, int first, string path)
    {
        const float colWidth = 124f;
        const float rowHeight = 112f;
        const int perRow = 10;
        int last = System.Math.Min(first + PerPage, s_villagers.Length);
        Clear(window);
        Begin(geom, ortho);
        for (int i = first; i < last; i++)
        {
            float x = ((i - first) * colWidth) + (colWidth * 0.5f) + 20f;
            Draw(geom, art, s_villagers[i].Id, new Vector2(x, rowHeight), Direction8.South, "idle", 0f);
            Draw(geom, art, s_villagers[i].Id, new Vector2(x, rowHeight * 2f), Direction8.East, "idle", 0f);
            Draw(geom, art, s_villagers[i].Id, new Vector2(x, rowHeight * 3f), Direction8.North, "idle", 0f);
            if (s_villagers[i].Id == WorldActorCatalog.VillageGuard)
            {
                Draw(geom, art, s_villagers[i].Id, new Vector2(x + (colWidth * 5f), rowHeight), Direction8.South, "idle", 0f, overlays: RigOverlay.AfterDark);
                Draw(geom, art, s_villagers[i].Id, new Vector2(x + (colWidth * 5f), rowHeight * 2f), Direction8.East, "idle", 0f, overlays: RigOverlay.AfterDark);
                Draw(geom, art, s_villagers[i].Id, new Vector2(x + (colWidth * 5f), rowHeight * 3f), Direction8.West, "idle", 0f, overlays: RigOverlay.AfterDark);
            }
        }

        geom.FillRectangle(new RectangleF(0f, ((rowHeight * 3f) + 24f) / Zoom, window.Width / Zoom, 360f / Zoom), s_paper);
        geom.End();

        // Ink only: whatever is drawn now leaves black where it covers the paper.
        geom.Begin(Matrix4x4.CreateScale(Zoom, Zoom, 1f) * ortho, new BlendState(BlendingFactor.Zero, BlendingFactor.OneMinusSrcAlpha, BlendingFactor.Zero, BlendingFactor.One));
        for (int i = 0; i < s_villagers.Length; i++)
        {
            float x = (i % perRow * colWidth) + 82f;
            float y = (rowHeight * 3f) + 122f + (i / perRow * 122f);
            Draw(geom, art, s_villagers[i].Id, new Vector2(x, y), Direction8.South, "idle", 0f, shadow: false);
        }

        geom.End();

        sprites.Begin(DepthSortMode.Immediate, transformMatrix: ortho);
        for (int i = first; i < last; i++)
        {
            sprites.DrawOutlinedString(font, s_villagers[i].Name, new Vector2(((i - first) * colWidth) + 40f, 4f), ColorRgba.White, ColorRgba.Black, 1, 0.75f);
        }

        sprites.End();
        ScreenshotCapture.Capture(window.Device.Gl, window.Width, window.Height, path);
    }

    // Two blocks of five villagers side by side: a row is one villager through time.
    private static void RenderLoop(IGameWindow window, GeometryBatch geom, SpriteBatch sprites, BitmapFont font, VectorArtLibrary art, Matrix4x4 ortho, string clip, int first, string path)
    {
        const float blockWidth = 640f;
        const float rowHeight = 142f;
        const int perBlock = PerPage / 2;
        const int walkPhases = 4;
        bool walking = clip == "walk";
        int columns = walking ? walkPhases * 2 : Times;
        float colWidth = blockWidth / columns;
        int shown = System.Math.Min(PerPage, s_villagers.Length - first);
        Clear(window);
        Begin(geom, ortho);
        for (int i = 0; i < shown; i++)
        {
            (ushort id, _, float[] seconds) = s_villagers[first + i];
            for (int col = 0; col < columns; col++)
            {
                // The stroll shows its phases from the front, then from the side.
                float t = walking ? col % walkPhases * (WalkSeconds(art, id) / walkPhases) : seconds[col];
                Direction8 direction = walking && col >= walkPhases ? Direction8.East : Direction8.South;
                Vector2 foot = new((i / perBlock * blockWidth) + (col * colWidth) + (colWidth * 0.5f), (i % perBlock * rowHeight) + 124f);
                Draw(geom, art, id, foot, direction, clip, t);
            }
        }

        geom.End();
        sprites.Begin(DepthSortMode.Immediate, transformMatrix: ortho);
        for (int i = 0; i < shown; i++)
        {
            Vector2 at = new((i / perBlock * blockWidth) + 8f, (i % perBlock * rowHeight) + 8f);
            sprites.DrawOutlinedString(font, s_villagers[first + i].Name, at, ColorRgba.White, ColorRgba.Black, 1, 0.75f);
        }

        sprites.End();
        ScreenshotCapture.Capture(window.Device.Gl, window.Width, window.Height, path);
    }

    // The length of one stride, from the clip the villager plays.
    private static float WalkSeconds(VectorArtLibrary art, ushort archetype) =>
        art.TryGetNpc(archetype, out CompiledVectorRig? rig) && rig.TryGetAnimation("walk", out CompiledVectorAnimation? walk) ? walk.Duration : 0f;

    private static void Clear(IGameWindow window)
    {
        window.Device.SetClearColor(new Vector4(s_backdrop.R / 255f, s_backdrop.G / 255f, s_backdrop.B / 255f, 1f));
        window.Device.Clear(ClearBufferMask.ColorBufferBit);
    }

    private static void Begin(GeometryBatch geom, Matrix4x4 ortho)
    {
        geom.MinLineThickness = 1f / Zoom;
        geom.Begin(Matrix4x4.CreateScale(Zoom, Zoom, 1f) * ortho);
    }

    // foot is in screen pixels.
    private static void Draw(
        GeometryBatch geom, VectorArtLibrary art, ushort archetype, Vector2 foot, Direction8 direction, string clip, float time, bool shadow = true,
        RigOverlay overlays = RigOverlay.None)
    {
        if (!art.TryGetNpc(archetype, out CompiledVectorRig? rig))
        {
            return;
        }

        Vector2 at = foot / Zoom;
        if (shadow)
        {
            geom.FillCircle(at, 6f, s_shadow, 12);
        }

        VectorRigRenderer.DrawEntityRig(geom, rig, at, direction, clip, time, isNormalized: false, art: art, overlayTime: time, overlays: overlays);
    }
}
