// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Desktop.Abstractions.Configuration;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Abstractions.World;
using Carbon.Desktop.Hud.Crafting;
using Carbon.Desktop.Hud.ItemCells;
using Carbon.Desktop.Ui.Controls;
using Carbon.Desktop.Ui.Fonts;
using Carbon.Desktop.Ui.Skin;
using Carbon.Desktop.VectorArt;
using Carbon.Desktop.VectorArt.Animation;
using Carbon.Desktop.VectorArt.Items;
using Carbon.Desktop.VectorArt.Rendering;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;
using Carbon.Graphics.Batching.Sprites;
using Carbon.Graphics.Fonts.Rendering;
using Carbon.Items.Repair;
using Carbon.Maps.Building.Structures;

namespace Carbon.Desktop.Hud.Repair;

/// <summary>
/// The work side of the repair window: the item on the anvil, its durability now and after, and every requirement
/// (materials, the blacksmith's fee, the station) with what is missing marked.
/// </summary>
internal sealed class RepairDetail
{
    private const float ItemSize = 40f;

    private static readonly ColorRgba s_flash = new(240, 253, 244, 255);

    private readonly CachedText _durability = new();
    private readonly CachedText _restores = new();
    private readonly CachedText[] _counts = CachedText.CreateArray(RepairPlan.MaxRequirements);
    private readonly CachedText[] _stations = CachedText.CreateArray(2);

    public static void DrawSkin(
        SpriteBatch spriteBatch,
        NineSliceUiSkin skin,
        IWorldInventoryView world,
        RepairWindowState state,
        in RepairPlan plan,
        int requirements,
        float ox,
        float oy)
    {
        ArgumentNullException.ThrowIfNull(skin);
        ArgumentNullException.ThrowIfNull(world);
        ArgumentNullException.ThrowIfNull(state);
        UiSurface.DrawCard(spriteBatch, skin, RepairLayout.DetailCard(ox, oy));
        UiSurface.DrawCard(spriteBatch, skin, RepairLayout.StageRect(ox, oy));
        if (!plan.HasItem)
        {
            return;
        }

        // The wear now, the planned gain behind it, and the bar climbing while the hammer works.
        RepairTable table = world.Items.Rules.Repair;
        RepairQuote quote = plan.Quote;
        RectangleF bar = RepairLayout.DurabilityBar(ox, oy);
        float shown = state.Vfx.GetBarFraction(quote.Durability / quote.MaxDurability);
        float after = state.Vfx.IsActive ? shown : quote.NewDurability / quote.MaxDurability;
        UiGauge.Draw(spriteBatch, skin, in bar, after, ItemWear.ColorOf(table, after).WithAlphaFactor(0.45f));
        skin.DrawFill(spriteBatch, UiGauge.FillRect(in bar, shown, skin.PixelScale), ItemWear.ColorOf(table, shown));
        float flash = state.Vfx.FlashStrength;
        if (flash > 0f)
        {
            skin.DrawFill(spriteBatch, in bar, s_flash with { A = (byte)(200 * flash) });
        }

        for (int i = 0; i < requirements; i++)
        {
            UiRow.Draw(spriteBatch, skin, RepairLayout.Requirement(ox, oy, i), hover: false, chosen: false);
        }
    }

    /// <summary>Gets the material under <paramref name="mouse"/>, for its card.</summary>
    public static bool TryGetHovered(Vector2 mouse, ReadOnlySpan<RepairRequirement> rows, float ox, float oy, out uint itemId, out RectangleF anchor)
    {
        for (int i = 0; i < rows.Length; i++)
        {
            anchor = RepairLayout.Requirement(ox, oy, i);
            if (rows[i].Kind == RepairRequirementKind.Material && anchor.Contains(mouse))
            {
                itemId = rows[i].ItemId;
                return true;
            }
        }

        itemId = 0U;
        anchor = default;
        return false;
    }

    public static void DrawGeometry(
        GeometryBatch batch,
        IVectorArtLibrary? art,
        RepairWindowState state,
        in RepairPlan plan,
        ReadOnlySpan<RepairRequirement> rows,
        float ox,
        float oy,
        float time,
        GraphicsQuality quality)
    {
        ArgumentNullException.ThrowIfNull(batch);
        ArgumentNullException.ThrowIfNull(state);
        RectangleF stage = RepairLayout.StageRect(ox, oy);
        Vector2 center = new(stage.X + (stage.Width * 0.5f), stage.Y + 56f);
        DrawAnvil(batch, art, new Vector2(center.X, stage.Bottom - 28f), 64f);
        state.Vfx.DrawBehind(batch, center, stage);
        if (plan.HasItem && art is not null && art.TryGetItem(plan.ItemId, out CompiledItemVectorArt? item))
        {
            GearIcon.Draw(batch, item, center, ItemSize, 0, default, time, quality);
        }

        state.Vfx.DrawFront(batch, center);
        for (int i = 0; i < rows.Length; i++)
        {
            if (rows[i].Kind == RepairRequirementKind.Material)
            {
                RectangleF row = RepairLayout.Requirement(ox, oy, i);
                ItemRow.DrawIcon(batch, art, in row, new ItemCellState { ItemId = rows[i].ItemId, Amount = 1 }, time, quality);
            }
            else if (rows[i].Kind == RepairRequirementKind.Station)
            {
                RectangleF row = RepairLayout.Requirement(ox, oy, i);
                DrawAnvil(batch, art, new Vector2(row.X + 14f, row.Y + (row.Height * 0.5f)), 20f);
            }
        }
    }

    public void DrawText(
        SpriteBatch spriteBatch,
        UiGlyphQueue signs,
        NineSliceUiSkin skin,
        GameFontSet fonts,
        IWorldInventoryView world,
        RepairWindowState state,
        in RepairPlan plan,
        ReadOnlySpan<RepairRequirement> rows,
        float ox,
        float oy)
    {
        ArgumentNullException.ThrowIfNull(fonts);
        ArgumentNullException.ThrowIfNull(world);
        ArgumentNullException.ThrowIfNull(state);
        BitmapFont font = fonts.Ui;
        if (!plan.HasItem)
        {
            _ = TwoLineText.Draw(spriteBatch, font, GameText.Get("repair.select"), RepairLayout.NameRect(ox, oy), UiPalette.TextMuted, scale: UiMetrics.BodyScale);
            return;
        }

        RepairQuote quote = plan.Quote;
        _ = TwoLineText.Draw(spriteBatch, font, world.Items.GetDisplayName(plan.ItemId), RepairLayout.NameRect(ox, oy), UiPalette.TextPrimary, scale: UiMetrics.BodyScale);
        RectangleF now = RepairLayout.DurabilityText(ox, oy);
        NineSliceUiSkin.DrawTruncatedOutlinedString(
            spriteBatch,
            font,
            _durability.Format("repair.durability", new TextArg("now", (long)MathF.Round(quote.Durability)), new TextArg("max", (long)MathF.Round(quote.MaxDurability))),
            new Vector2(now.X, now.Y),
            now.Width,
            UiPalette.TextMuted,
            UiPalette.TextOutline,
            UiMetrics.BodyScale);
        string restores = state.Vfx.IsPlayingSuccess
            ? GameText.Get("repair.done")
            : _restores.Format(
                "repair.restores",
                new TextArg("amount", (long)MathF.Round(quote.RestoredDurability)),
                new TextArg("after", (long)MathF.Round(quote.NewDurability)));
        _ = TwoLineText.Draw(
            spriteBatch, font, restores, RepairLayout.RestoresText(ox, oy), state.Vfx.IsPlayingSuccess ? UiPalette.SuccessText : UiPalette.TextWarm, scale: UiMetrics.BodyScale);

        RectangleF title = RepairLayout.RequirementsTitle(ox, oy);
        NineSliceUiSkin.DrawTruncatedOutlinedString(
            spriteBatch, font, GameText.Get("repair.requirements"), new Vector2(title.X, title.Y), title.Width, UiPalette.TextMuted, UiPalette.TextOutline, UiMetrics.CaptionScale);
        for (int i = 0; i < rows.Length; i++)
        {
            this.DrawRequirement(spriteBatch, signs, skin, font, world, i, in rows[i], RepairLayout.Requirement(ox, oy, i));
        }
    }

    private void DrawRequirement(
        SpriteBatch spriteBatch,
        UiGlyphQueue signs,
        NineSliceUiSkin skin,
        BitmapFont font,
        IWorldInventoryView world,
        int index,
        in RepairRequirement requirement,
        in RectangleF row)
    {
        switch (requirement.Kind)
        {
            case RepairRequirementKind.Material:
                MaterialRow.DrawText(
                    spriteBatch,
                    signs,
                    skin,
                    font,
                    in row,
                    world.Items.GetDisplayName(requirement.ItemId),
                    _counts[index].Format("repair.have_need", new TextArg("have", requirement.Have), new TextArg("need", requirement.Need)),
                    requirement.IsMet);
                break;
            case RepairRequirementKind.Gold:
                MaterialRow.DrawText(spriteBatch, signs, skin, font, in row, GameText.Get("repair.fee_label"), string.Empty, enough: true);
                Vector2 at = new(
                    MathF.Floor(row.Right - UiMetrics.Space1 - MoneyText.Measure(skin, font, requirement.Need)), MathF.Floor(row.Y + (row.Height * 0.5f)));
                MoneyText.QueueSign(signs, skin, at, diamond: false, requirement.IsMet);
                MoneyText.DrawText(spriteBatch, skin, font, requirement.Need, at, diamond: false, requirement.IsMet);
                if (!requirement.IsMet)
                {
                    Vector2 cross = new(MathF.Floor(at.X - UiMetrics.Space2 - (UiPixelGlyphs.Side(skin.PixelScale) * 0.5f)), at.Y);
                    signs.Add(UiPixelGlyph.Cross, cross, MaterialRow.Missing);
                }

                break;
            case RepairRequirementKind.Station:
            default:
                RepairTable table = world.Items.Rules.Repair;
                string needed = GameText.Get(StationKey(table, (int)requirement.Need));
                string name = requirement.IsMet
                    ? GameText.Get("repair.station_label")
                    : _stations[0].Format("repair.station.here", new TextArg("here", GameText.Get(StationKey(table, (int)requirement.Have))));
                MaterialRow.DrawText(spriteBatch, signs, skin, font, in row, name, needed, requirement.IsMet);
                break;
        }
    }

    // The name of a station tier: blacksmith, forge anvil or workbench (repair.json → stations).
    private static string StationKey(RepairTable table, int tier) =>
        tier <= 0 ? "repair.station.none"
            : tier >= table.BlacksmithTier ? "repair.station.blacksmith"
            : tier >= table.ForgeAnvilTier ? "repair.station.anvil"
            : "repair.station.workbench";

    private static void DrawAnvil(GeometryBatch batch, IVectorArtLibrary? art, Vector2 center, float sizePx)
    {
        if (art is null || !art.TryGetStructure((byte)StructureKind.ForgeAnvil, out CompiledStructureArt? anvil) || anvil.Shapes.Length == 0)
        {
            return;
        }

        float scale = sizePx / 32f;
        Vector2 origin = center - new Vector2(16f * scale, 16f * scale);
        BonePose pose = BonePose.Identity;
        CompiledVectorShape[] shapes = anvil.Shapes;
        for (int s = 0; s < shapes.Length; s++)
        {
            RigShapePainter.DrawShapeAt(batch, in shapes[s], in pose, origin, scale, scale, hitFlash: 0f, alpha: 255);
        }
    }
}
