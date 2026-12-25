// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Globalization;
using System.Numerics;
using Silk.NET.OpenGL;
using Carbon.Contracts.Entities;
using Carbon.Desktop.Abstractions.World;
using Carbon.Desktop.Rendering.Capture;
using Carbon.Desktop.Rendering.World;
using Carbon.Desktop.Rendering.World.Actors;
using Carbon.Desktop.VectorArt;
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
/// Actors and loot film page (<c>actors_loot.bmp</c> from <c>--showcase</c>): a drop from 0 to 520 ms for three rarities,
/// and each status glyph on a figure, alone and all together, in its two frames.
/// </summary>
internal static class ActorsLootFilmstrip
{
    private const float Zoom = 3f;
    private const float ArtPixel = 1.5f;
    private const float LabelWidth = 110f;
    private const float FilmColumn = 128f;
    private const float FirstRowY = 40f;
    private const float RowHeight = 126f;
    private const float StatusY = 476f;
    private const float StatusRow = 112f;
    private const float StatusColumn = 130f;

    private static readonly (string Label, ItemRarity Rarity, ushort Item)[] s_drops =
    [
        ("Common", ItemRarity.Common, 1),
        ("Rare", ItemRarity.Rare, 3),
        ("Legendary", ItemRarity.Legendary, 3),
    ];

    private static readonly float[] s_ages = [0f, 0.065f, 0.13f, 0.2f, 0.26f, 0.32f, 0.38f, 0.45f, 0.52f];

    private static readonly (string Label, ActorVisualEffectMask Effects)[] s_statuses =
    [
        ("Burning", ActorVisualEffectMask.Burning),
        ("Poisoned", ActorVisualEffectMask.Poisoned),
        ("Bleeding", ActorVisualEffectMask.Bleeding),
        ("Frostbite", ActorVisualEffectMask.Frostbite),
        ("Stunned", ActorVisualEffectMask.Stunned),
        ("All five", ActorStatusPainter.Glyphs),
        ("Slowed", ActorVisualEffectMask.Slowed),
        ("War haste", ActorVisualEffectMask.WarHaste),
    ];

    /// <summary>Renders the page and captures it to <paramref name="path"/>.</summary>
    public static void Render(IGameWindow window, GeometryBatch geom, SpriteBatch sprites, BitmapFont font, VectorArtLibrary art, Matrix4x4 ortho, string path)
    {
        if (art.DefaultCharacterRig is not { } hero)
        {
            return;
        }

        window.Device.SetClearColor(new Vector4(0.36f, 0.40f, 0.46f, 1.0f)); // the plaza's stone, where the marks must read
        window.Device.Clear(ClearBufferMask.ColorBufferBit);

        geom.MinLineThickness = ArtPixel;
        geom.Begin(Matrix4x4.CreateScale(Zoom, Zoom, 1f) * ortho);
        for (int row = 0; row < s_drops.Length; row++)
        {
            (_, ItemRarity rarity, ushort item) = s_drops[row];
            for (int col = 0; col < s_ages.Length; col++)
            {
                Vector2 at = new((LabelWidth + (col * FilmColumn) + 50f) / Zoom, (FirstRowY + (row * RowHeight) + 108f) / Zoom);
                RemoteEntityView drop = new(7UL, EntityKind.LootDrop, string.Empty, at, Vector2.Zero, 6f, 0f, 0f, ArchetypeId: item, LootCount: 1);
                LootLook look = new(rarity, LootMotion.Sample(s_ages[col], 1f), s_ages[col] + 1f);
                LootDropRenderer.DrawGround(geom, in drop, in look);
                LootDropRenderer.Draw(geom, art, in drop, in look);
            }
        }

        for (int frame = 0; frame < 2; frame++)
        {
            float time = 1f + (frame * 0.1f);
            for (int col = 0; col < s_statuses.Length; col++)
            {
                ActorVisualEffectMask effects = s_statuses[col].Effects;
                Vector2 foot = new((LabelWidth + (col * StatusColumn) + 40f) / Zoom, (StatusY + (frame * StatusRow) + 112f) / Zoom);
                ActorFooting footing = new(foot, 7f, 7f, hero.WorldHeight, 0f, false, null, default, null, default);
                ActorFeedbackRenderer.DrawContactShadow(geom, foot, footing.Radius);
                GroundMarkerRenderer.DrawStatusRings(geom, in footing, effects, time, reduceFlashes: false);
                ActorStatusPainter.DrawBehind(geom, foot, footing.Radius, footing.Height, effects, time, 3UL);
                VectorRigRenderer.DrawEntityRig(geom, hero, foot, Direction8.South, "idle", 0.3f, isNormalized: false);
                ActorStatusPainter.Draw(geom, foot, footing.Radius, footing.Height, effects, time, 3UL);
            }
        }

        geom.End();
        geom.MinLineThickness = 0f;

        sprites.Begin(DepthSortMode.Immediate, transformMatrix: ortho);
        ColorRgba black = new(0, 0, 0, 255);
        ColorRgba white = new(241, 245, 249, 255);
        sprites.DrawOutlinedString(font, "DROP FROM 0 TO 520 MS, AND STATUS GLYPHS (TWO FRAMES)", new Vector2(16f, 12f), white, black, 1, 1.0f);
        for (int row = 0; row < s_drops.Length; row++)
        {
            sprites.DrawOutlinedString(font, s_drops[row].Label, new Vector2(12f, FirstRowY + (row * RowHeight) + 80f), white, black, 1, 0.8f);
        }

        for (int col = 0; col < s_ages.Length; col++)
        {
            string text = string.Create(CultureInfo.InvariantCulture, $"{s_ages[col] * 1000f:0} ms");
            sprites.DrawOutlinedString(font, text, new Vector2(LabelWidth + (col * FilmColumn) + 28f, FirstRowY + 4f), white, black, 1, 0.7f);
        }

        for (int col = 0; col < s_statuses.Length; col++)
        {
            sprites.DrawOutlinedString(font, s_statuses[col].Label, new Vector2(LabelWidth + (col * StatusColumn) + 8f, StatusY - 16f), white, black, 1, 0.7f);
        }

        sprites.End();
        ScreenshotCapture.Capture(window.Device.Gl, window.Width, window.Height, path);
    }
}
