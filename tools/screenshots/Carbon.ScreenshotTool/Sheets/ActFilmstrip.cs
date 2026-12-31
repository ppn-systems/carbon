// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Globalization;
using System.Numerics;
using Carbon.Desktop.Abstractions.World.Combat;
using Carbon.Desktop.Rendering.World.Actors;
using Carbon.Desktop.VectorArt;
using Carbon.Desktop.VectorArt.Animation.Compiled;
using Carbon.Desktop.VectorArt.Characters;
using Carbon.Desktop.VectorArt.Compiled;
using Carbon.Desktop.VectorArt.Rendering;
using Carbon.Graphics.Animation.Directions;
using Carbon.Graphics.Batching;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;
using Carbon.Graphics.Batching.Sprites;
using Carbon.Graphics.Fonts.Rendering;
using Carbon.Items.Catalog;

namespace Carbon.ScreenshotTool.Sheets;

/// <summary>
/// The film of every act (ADR-135, <c>acts_*.bmp</c> from <c>--showcase</c>): one row per act in eight moments, a page per
/// view and body, and one in solid black, through the clip and tool choice of the world.
/// </summary>
internal sealed class ActFilmstrip : IShowcaseSheet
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

    public void Draw(SheetSurface surface)
    {
        foreach (string body in (ReadOnlySpan<string>)["base_hero", "human_female"])
        {
            if (!surface.Art.TryGetCharacterRig($"characters/{body}.cvg.json", out CompiledVectorRig? rig))
            {
                continue;
            }

            foreach ((string view, Direction8 facing) in (ReadOnlySpan<(string, Direction8)>)[("side", Direction8.East), ("west", Direction8.West),
                ("front", Direction8.South), ("back", Direction8.North)])
            {
                Pages(surface, new Film(rig, facing, 3f, false, $"acts_{body}_{view}", $"{body} {view} x3"));
            }

            Pages(surface, new Film(rig, Direction8.East, 1f, false, $"acts_{body}_side_1x", $"{body} side 1x"));
            Pages(surface, new Film(rig, Direction8.East, 3f, true, $"acts_{body}_black", $"{body} side solid"));
        }
    }

    private static void Pages(SheetSurface surface, in Film film)
    {
        for (int first = 0; first < s_rows.Length; first += RowsPerPage)
        {
            Page(surface, in film, first);
        }
    }

    private static void Page(SheetSurface surface, in Film film, int first)
    {
        GeometryBatch geom = surface.Geometry;
        SpriteBatch sprites = surface.Sprites;
        VectorArtLibrary art = surface.Art;
        ItemRules rules = surface.Items;
        BitmapFont font = surface.Fonts.Ui;
        (CompiledVectorRig rig, Direction8 facing, float zoom, bool solid, string stem, string title) = film;
        surface.Clear(solid ? new Vector4(0.92f, 0.92f, 0.92f, 1f) : SheetColours.Page);
        geom.MinLineThickness = ArtPixel;
        geom.Begin(Matrix4x4.CreateScale(zoom, zoom, 1f) * surface.Screen);
        for (int row = 0; row < Math.Min(RowsPerPage, s_rows.Length - first); row++)
        {
            (_, ActionAnimationKind kind, string held, bool both, bool quick) = s_rows[first + row];
            uint heldId = held.Length == 0 ? 0U : rules.ItemCatalog.ResolveId(held);
            (CompiledItemVectorArt? item, uint itemId) = ActTool.Of(art, rules, kind, heldId, 0U, VectorRigRenderer.IsMirrored(facing));
            string clip = ActClips.Of(kind, facing, both, quick)!;
            for (int col = 0; col < Moments; col++)
            {
                float progress = Math.Max(0.001f, col / (float)(Moments - 1) * 0.985f);
                Vector2 foot = new((LabelWidth + (col * ColWidth) + (ColWidth * 0.45f)) / zoom,
                    (FirstRowY + (row * RowHeight) + (RowHeight * 0.86f)) / zoom);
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

        sprites.Begin(DepthSortMode.Immediate, transformMatrix: surface.Screen);
        ColorRgba ink = solid ? new ColorRgba(10, 10, 10, 255) : SheetColours.White;
        sprites.DrawString(font, title, new Vector2(8f, 6f), ink);
        for (int col = 0; col < Moments; col++)
        {
            sprites.DrawString(font, string.Create(CultureInfo.InvariantCulture, $"{col / (float)(Moments - 1):0.00}"),
                new Vector2(LabelWidth + (col * ColWidth) + 50f, 16f), ink);
        }

        for (int row = 0; row < Math.Min(RowsPerPage, s_rows.Length - first); row++)
        {
            sprites.DrawString(font, s_rows[first + row].Label, new Vector2(8f, FirstRowY + (row * RowHeight) + 20f), ink);
        }

        sprites.End();
        surface.Save($"{stem}_{(first / RowsPerPage) + 1}.bmp");
    }

    private readonly record struct Film(CompiledVectorRig Rig, Direction8 Facing, float Zoom, bool Solid, string Stem, string Title);
}
