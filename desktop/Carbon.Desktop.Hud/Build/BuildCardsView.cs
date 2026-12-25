// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Abstractions.World.Construction;
using Carbon.Desktop.Ui.Controls;
using Carbon.Desktop.Ui.Skin;
using Carbon.Desktop.VectorArt;
using Carbon.Desktop.VectorArt.Animation;
using Carbon.Desktop.VectorArt.Rendering;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;
using Carbon.Graphics.Batching.Sprites;
using Carbon.Graphics.Fonts.Rendering;
using Carbon.Items.Catalog;
using Carbon.Maps.Building.Structures;

namespace Carbon.Desktop.Hud.Build;

/// <summary>
/// The pieces on show, each a card with its picture, its name under it, and in the corner the hammer tier it still needs.
/// </summary>
internal static class BuildCardsView
{
    private const float PictureTop = 14f;
    private const float PictureSize = 44f;
    private const float NameTop = 62f;
    private const byte UnbuildableAlpha = 90;

    private static readonly string[] s_tiers = ["0", "1", "2", "3", "4", "5", "6", "7", "8", "9"];

    public static void DrawSkin(
        SpriteBatch spriteBatch, NineSliceUiSkin skin, BuildSnapshot snapshot, BuildPaletteState state, in RectangleF panel, Vector2? mouse)
    {
        for (int i = 0; i < snapshot.Pieces.Shown.Count; i++)
        {
            RectangleF card = BuildPaletteLayout.GetCardRect(in panel, i);
            UiRow.Draw(spriteBatch, skin, in card, mouse is { } at && card.Contains(at), IsChosen(state, snapshot.Pieces.Shown[i]));
        }
    }

    public static void DrawGeometry(GeometryBatch batch, BuildSnapshot snapshot, IVectorArtLibrary? art, in RectangleF panel)
    {
        BonePose pose = BonePose.Identity;
        for (int i = 0; i < snapshot.Pieces.Shown.Count; i++)
        {
            StructureDefinition piece = snapshot.Pieces.Shown[i];
            RectangleF card = BuildPaletteLayout.GetCardRect(in panel, i);
            bool buildable = snapshot.HasHammer(i);
            if (art is not null && art.TryGetStructure((byte)piece.Type, out CompiledStructureArt? drawing) && drawing.Shapes.Length > 0)
            {
                // A piece of several tiles is drawn smaller, so it stays inside the picture's place.
                float scale = MathF.Min(
                    (card.Width - 12f) / (32f * drawing.FootprintWidth), PictureSize / (32f * drawing.FootprintHeight));
                Vector2 origin = new(
                    card.X + ((card.Width - (32f * drawing.FootprintWidth * scale)) * 0.5f),
                    card.Y + PictureTop + ((PictureSize - (32f * drawing.FootprintHeight * scale)) * 0.5f));
                CompiledVectorShape[] shapes = drawing.Shapes;
                for (int s = 0; s < shapes.Length; s++)
                {
                    RigShapePainter.DrawShapeAt(
                        batch, in shapes[s], in pose, origin, scale, scale, hitFlash: 0f, alpha: buildable ? (byte)255 : UnbuildableAlpha);
                }
            }

            if (buildable && !snapshot.HasMaterials(i))
            {
                batch.FillCircle(new Vector2(card.Right - 8f, card.Y + 8f), 3f, UiPalette.BorderActive, 12);
            }
        }
    }

    public static void DrawText(SpriteBatch spriteBatch, BitmapFont font, BuildSnapshot snapshot, BuildPaletteState state, in RectangleF panel)
    {
        for (int i = 0; i < snapshot.Pieces.Shown.Count; i++)
        {
            StructureDefinition piece = snapshot.Pieces.Shown[i];
            RectangleF card = BuildPaletteLayout.GetCardRect(in panel, i);
            _ = TwoLineText.Draw(
                spriteBatch,
                font,
                GameText.StructureName(piece.Type),
                new RectangleF(card.X + 2f, card.Y + NameTop, card.Width - 4f, 30f),
                IsChosen(state, piece) ? UiPalette.TextWarm : UiPalette.TextPrimary,
                centered: true);

            if (!snapshot.HasHammer(i))
            {
                string tier = s_tiers[Math.Clamp(ItemRules.RequiredBuildToolTier(piece.ToolTier), 0, s_tiers.Length - 1)];
                float width = font.MeasureString(tier, scale: UiMetrics.CaptionScale).Width;
                spriteBatch.DrawOutlinedString(
                    font, tier, new Vector2(card.Right - width - 5f, card.Y + 2f), UiPalette.DangerText, UiPalette.TextOutline, 1, UiMetrics.CaptionScale);
            }
        }
    }

    private static bool IsChosen(BuildPaletteState state, StructureDefinition piece) =>
        state.ToolMode == BuildToolMode.Place && state.SelectedStructure == piece.Type;
}
