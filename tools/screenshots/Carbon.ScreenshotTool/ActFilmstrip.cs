// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Globalization;
using System.IO;
using System.Numerics;
using Silk.NET.OpenGL;
using Carbon.Desktop.Abstractions.World.Combat;
using Carbon.Desktop.Rendering.Capture;
using Carbon.Desktop.Rendering.World.Actors;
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
using Carbon.Graphics.Windowing.Abstractions;
using Carbon.Items.Catalog;

namespace Carbon.ScreenshotTool;

/// <summary>
/// The film of every act (ADR-135, <c>acts_*.bmp</c> from <c>--showcase</c>): one row per act in eight moments, a page per
/// view and body, and one in solid black, through the clip and tool choice of the world.
/// </summary>
internal static class ActFilmstrip
{
    private const float ArtPixel = 1.5f;
    private const float LabelWidth = 110f;
    private const float ColWidth = 142f;
    private const float FirstRowY = 34f;
    private const float RowHeight = 112f;
    private const int RowsPerPage = 6;
    private const int Moments = 8;

    private static readonly (string Label, ActionAnimationKind Kind, string Held, bool Both, bool Quick)[] s_rows =
    [
        ("reach door", ActionAnimationKind.Reach, "", false, false),
        ("reach chest", ActionAnimationKind.Reach, "", true, false),
        ("hammer", ActionAnimationKind.Hammer, "wood_hammer", false, false),
        ("repair", ActionAnimationKind.Hammer, "iron_hammer", false, true),
        ("fell", ActionAnimationKind.Fell, "wood_axe", false, false),
        ("till", ActionAnimationKind.Till, "hoe", false, false),
        ("sow", ActionAnimationKind.Sow, "", false, false),
        ("pour", ActionAnimationKind.Pour, "watering_can", false, false),
        ("pluck", ActionAnimationKind.Pluck, "", false, false),
        ("dig", ActionAnimationKind.Dig, "", false, false),
        ("kneel", ActionAnimationKind.Kneel, "", false, false),
        ("drink", ActionAnimationKind.Drink, "mana_tonic", false, false),
    ];

    /// <summary>Renders the pages beside each other in <paramref name="outputDir"/>.</summary>
    public static void Render(
        IGameWindow window,
        GeometryBatch geom,
        SpriteBatch sprites,
        BitmapFont font,
        VectorArtLibrary art,
        Matrix4x4 ortho,
        string outputDir)
    {
        ItemRules rules = ItemRules.LoadShippedDefaults();
        foreach (string body in (ReadOnlySpan<string>)["base_hero", "human_female"])
        {
            if (!art.TryGetCharacterRig($"characters/{body}.cvg.json", out CompiledVectorRig? rig))
            {
                continue;
            }

            foreach ((string view, Direction8 facing) in (ReadOnlySpan<(string, Direction8)>)[("side", Direction8.East), ("west", Direction8.West), ("front", Direction8.South), ("back", Direction8.North)])
            {
                Page(window, geom, sprites, font, art, rules, rig, facing, ortho, 3f, false, Path.Combine(outputDir, $"acts_{body}_{view}"), $"{body} {view} x3");
            }

            Page(window, geom, sprites, font, art, rules, rig, Direction8.East, ortho, 1f, false, Path.Combine(outputDir, $"acts_{body}_side_1x"), $"{body} side 1x");
            Page(window, geom, sprites, font, art, rules, rig, Direction8.East, ortho, 3f, true, Path.Combine(outputDir, $"acts_{body}_black"), $"{body} side solid");
        }
    }

    private static void Page(
        IGameWindow window,
        GeometryBatch geom,
        SpriteBatch sprites,
        BitmapFont font,
        VectorArtLibrary art,
        ItemRules rules,
        CompiledVectorRig rig,
        Direction8 facing,
        Matrix4x4 ortho,
        float zoom,
        bool solid,
        string path,
        string title)
    {
        for (int first = 0; first < s_rows.Length; first += RowsPerPage)
        {
            Sheet(window, geom, sprites, font, art, rules, rig, facing, ortho, zoom, solid, $"{path}_{(first / RowsPerPage) + 1}.bmp", title, first);
        }
    }

    private static void Sheet(
        IGameWindow window,
        GeometryBatch geom,
        SpriteBatch sprites,
        BitmapFont font,
        VectorArtLibrary art,
        ItemRules rules,
        CompiledVectorRig rig,
        Direction8 facing,
        Matrix4x4 ortho,
        float zoom,
        bool solid,
        string path,
        string title,
        int first)
    {
        window.Device.SetClearColor(solid ? new Vector4(0.92f, 0.92f, 0.92f, 1f) : new Vector4(0.07f, 0.09f, 0.12f, 1.0f));
        window.Device.Clear(ClearBufferMask.ColorBufferBit);
        geom.MinLineThickness = ArtPixel;
        geom.Begin(Matrix4x4.CreateScale(zoom, zoom, 1f) * ortho);
        for (int row = 0; row < Math.Min(RowsPerPage, s_rows.Length - first); row++)
        {
            (_, ActionAnimationKind kind, string held, bool both, bool quick) = s_rows[first + row];
            uint heldId = held.Length == 0 ? 0U : rules.ItemCatalog.ResolveId(held);
            (CompiledItemVectorArt? item, uint itemId) = ActTool.Of(art, rules, kind, heldId, 0U, VectorRigRenderer.IsMirrored(facing));
            string clip = ActClips.Of(kind, facing, both, quick)!;
            for (int col = 0; col < Moments; col++)
            {
                float progress = Math.Max(0.001f, col / (float)(Moments - 1) * 0.985f);
                Vector2 foot = new((LabelWidth + (col * ColWidth) + (ColWidth * 0.45f)) / zoom, (FirstRowY + (row * RowHeight) + (RowHeight * 0.86f)) / zoom);
                ActionState action = new(kind, 1f, 1f - progress, facing.ToVector(), itemId, 0, Mends: quick);
                VectorRigRenderer.DrawEntityRig(
                    geom,
                    rig,
                    foot,
                    facing,
                    clip,
                    progress,
                    isNormalized: true,
                    equippedItem: item,
                    action: action,
                    equipment: new VisualEquipmentLoadout(0, 0, 0, 0, (ushort)itemId, 0),
                    hitFlash: solid ? 1f : 0f);
            }
        }

        geom.End();
        geom.MinLineThickness = 0f;

        sprites.Begin(DepthSortMode.Immediate, transformMatrix: ortho);
        ColorRgba ink = solid ? new ColorRgba(10, 10, 10, 255) : new ColorRgba(241, 245, 249, 255);
        sprites.DrawString(font, title, new Vector2(8f, 6f), ink);
        for (int col = 0; col < Moments; col++)
        {
            sprites.DrawString(font, string.Create(CultureInfo.InvariantCulture, $"{col / (float)(Moments - 1):0.00}"), new Vector2(LabelWidth + (col * ColWidth) + 50f, 16f), ink);
        }

        for (int row = 0; row < Math.Min(RowsPerPage, s_rows.Length - first); row++)
        {
            sprites.DrawString(font, s_rows[first + row].Label, new Vector2(8f, FirstRowY + (row * RowHeight) + 20f), ink);
        }

        sprites.End();
        ScreenshotCapture.Capture(window.Device.Gl, window.Width, window.Height, path);
    }
}
