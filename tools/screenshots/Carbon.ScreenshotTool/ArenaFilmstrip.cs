// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.IO;
using System.Numerics;
using Carbon.Contracts.Social;
using Carbon.Desktop.Rendering.Capture;
using Carbon.Desktop.Rendering.Feedback;
using Carbon.Desktop.Rendering.World.Arenas;
using Carbon.Graphics.Batching;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;
using Carbon.Graphics.Batching.Sprites;
using Carbon.Graphics.Fonts.Rendering;
using Carbon.Graphics.Windowing.Abstractions;
using Silk.NET.OpenGL;

namespace Carbon.ScreenshotTool;

/// <summary>
/// The duel's ring from the countdown to its end, and a war flag through a change of hands, stepped through the real
/// presenters (`--showcase`): <c>duel_ring_film.bmp</c>.
/// </summary>
internal static class ArenaFilmstrip
{
    private const float Zoom = 2f;
    private const float ArtPixel = 1.5f;
    private const float PanelWidth = 320f;
    private const float PanelHeight = 236f;
    private const float Radius = 52f;
    private const float Tile = 16f;

    private static readonly ColorRgba s_grass = new(84, 132, 72, 255);

    private static readonly (string Label, float Drawn, float Own, float Broken)[] s_ring =
    [
        ("countdown: 3", 0.15f, 0.4f, 0f),
        ("countdown: 2", 0.5f, 0.4f, 0f),
        ("countdown: 1", 0.85f, 0.4f, 0f),
        ("fight", 1f, 0.4f, 0f),
        ("near the edge", 1f, 0.8f, 0f),
        ("outside", 1f, 1.14f, 0f),
        ("end +0.15 s", 1f, 0.4f, 0.15f),
        ("end +0.40 s", 1f, 0.4f, 0.4f),
    ];

    private static readonly float[] s_flagTimes = [0f, 0.12f, 0.24f, 0.26f, 0.38f, 0.5f];

    /// <summary>Renders the page and captures it into <paramref name="outputDir"/>.</summary>
    public static void Render(IGameWindow window, GeometryBatch geom, SpriteBatch sprites, BitmapFont font, Matrix4x4 ortho, string outputDir)
    {
        window.Device.SetClearColor(new Vector4(0.07f, 0.09f, 0.12f, 1.0f));
        window.Device.Clear(ClearBufferMask.ColorBufferBit);
        geom.MinLineThickness = ArtPixel;
        geom.Begin(Matrix4x4.CreateScale(Zoom, Zoom, 1f) * ortho);
        for (int i = 0; i < s_ring.Length; i++)
        {
            Ring(geom, i);
        }

        Flags(geom);
        geom.End();
        geom.MinLineThickness = 0f;

        sprites.Begin(DepthSortMode.Immediate, transformMatrix: ortho);
        ColorRgba white = new(241, 245, 249, 255);
        ColorRgba black = new(0, 0, 0, 255);
        for (int i = 0; i < s_ring.Length; i++)
        {
            sprites.DrawOutlinedString(font, s_ring[i].Label, new Vector2((i % 4 * PanelWidth) + 10f, (i / 4 * PanelHeight) + 8f), white, black, 1, 1f);
        }

        sprites.DrawOutlinedString(
            font, "war flag changing hands: ours lowered, theirs raised", new Vector2(10f, (2f * PanelHeight) + 8f), white, black, 1, 1f);
        sprites.End();
        ScreenshotCapture.Capture(window.Device.Gl, window.Width, window.Height, Path.Combine(outputDir, "duel_ring_film.bmp"));
    }

    private static void Panel(GeometryBatch geom, float x, float y, float width, float height) =>
        geom.FillRectangle(new RectangleF((x + 3f) / Zoom, (y + 3f) / Zoom, (width - 6f) / Zoom, (height - 6f) / Zoom), s_grass);

    private static void Ring(GeometryBatch geom, int index)
    {
        (_, float drawn, float out_, float broken) = s_ring[index];
        float x = index % 4 * PanelWidth;
        float y = index / 4 * PanelHeight;
        Panel(geom, x, y, PanelWidth, PanelHeight);
        Vector2 centre = new((x + (PanelWidth / 2f)) / Zoom, (y + (PanelHeight / 2f) + 8f) / Zoom);
        Vector2 own = centre - new Vector2(Radius * out_, 0f);
        Vector2 other = centre + new Vector2(Radius * 0.4f, 0f);
        DuelRingPresenter ring = new();
        ring.Show(new DuelRingSight(centre, Radius, Tile, drawn, own, other));
        if (broken > 0f)
        {
            ring.Dissolve(otherLost: true);
        }

        ring.Draw(geom, 0f, broken, ImpactFeelOptions.Default with { ReduceFlashes = true }, plain: false);

        // The two fighters, as marks: the ring is what the page shows.
        geom.FillRectangle(new RectangleF(own.X - 3f, own.Y - 8f, 6f, 10f), new ColorRgba(226, 232, 240, 255));
        geom.FillRectangle(new RectangleF(other.X - 3f, other.Y - 8f, 6f, 10f), new ColorRgba(214, 122, 62, 255));
    }

    private static void Flags(GeometryBatch geom)
    {
        float y = 2f * PanelHeight;
        float width = 4f * PanelWidth / s_flagTimes.Length;
        for (int i = 0; i < s_flagTimes.Length; i++)
        {
            Panel(geom, i * width, y, width, 720f - y);
            Vector2 foot = new(((i * width) + (width / 2f)) / Zoom, (720f - 40f) / Zoom);
            WarFlagPresenter flags = new();
            flags.Show(0, GuildWarFlagOwner.Own, GuildWarFlagOwner.Own, GuildWarFlagOwner.Own);
            flags.Show(0, GuildWarFlagOwner.Enemy, GuildWarFlagOwner.Own, GuildWarFlagOwner.Own);
            flags.Step(s_flagTimes[i]);
            (GuildWarFlagOwner owner, float hoisted) = flags.ClothOf(0);
            WarFlagPainter.Draw(geom, foot, owner, hoisted, 0.9f, 0.8f);
        }
    }
}
