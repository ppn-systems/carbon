// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Contracts.Common;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Abstractions.World;
using Carbon.Desktop.Rendering.Effects;
using Carbon.Desktop.Ui.Skin;
using Carbon.Desktop.VectorArt;
using Carbon.Desktop.VectorArt.Animation;
using Carbon.Graphics.Batching;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;
using Carbon.Graphics.Batching.Sprites;
using Carbon.Graphics.Fonts.Rendering;
using Carbon.Items.Catalog;
using Carbon.Items.Containers;
using Carbon.Items.Repair;
using Carbon.Maps.Building.Structures;
using Carbon.Desktop.VectorArt.Rendering;

namespace Carbon.Desktop.Hud.Repair;

/// <summary>
/// Draws the repair window (ADR-028) from its <see cref="RepairWindowState"/>: pick ONE damaged item from the equipment or
/// the bag, see its durability now and after, the restore amount and every requirement (materials, the blacksmith's fee,
/// the station tier) from the synced <c>repair.json</c>, with missing ones in red, then repair it fully or as far as the
/// bag pays. While the server works the anvil stage plays <see cref="RepairVfx"/>. The server checks and spends everything.
/// </summary>
public sealed class RepairModalWidget
{
    private static readonly ColorRgba s_barBack = new(10, 14, 22, 235);
    private static readonly ColorRgba s_barNow = new(234, 179, 8, 255);
    private static readonly ColorRgba s_barGain = new(74, 222, 128, 150);
    private static readonly ColorRgba s_barFlash = new(240, 253, 244, 255);

    private readonly CachedText[] _rowSlotTags = NewTagCaches(RepairLayout.MaxRows);
    private readonly CachedLabel<(string Tag, long Durability, long Max)>[] _rowDurability = CachedLabel<(string Tag, long Durability, long Max)>.Rows(RepairLayout.MaxRows);
    private readonly CachedText _listCountText = new();
    private readonly CachedText _durabilityText = new();
    private readonly CachedText _restoresText = new();
    private readonly CachedText _partialBtnText = new();
    private readonly CachedText[] _reqTexts = NewTagCaches(3);

    /// <summary>Gets whether <paramref name="mouse"/> is inside the window.</summary>
    public static bool ContainsPoint(Vector2 mouse, int viewportWidth, int viewportHeight)
    {
        (float ox, float oy) = RepairLayout.Origin(viewportWidth, viewportHeight);
        return new RectangleF(ox, oy, RepairLayout.PanelW, RepairLayout.PanelH).Contains(mouse);
    }

    /// <summary>Draws the window in three passes (frames, art, text).</summary>
    public void Render(
        SpriteBatch spriteBatch,
        GeometryBatch geometryBatch,
        NineSliceUiSkin skin,
        BitmapFont font,
        IVectorArtLibrary? art,
        Matrix4x4 screenProj,
        IWorldInventoryView inventory,
        IWorldEconomyView economy,
        RepairWindowState state,
        int viewportWidth,
        int viewportHeight,
        Vector2? mouse,
        float backdropFade = 1f)
    {
        ArgumentNullException.ThrowIfNull(state);
        ArgumentNullException.ThrowIfNull(spriteBatch);
        ArgumentNullException.ThrowIfNull(geometryBatch);
        ArgumentNullException.ThrowIfNull(skin);
        ArgumentNullException.ThrowIfNull(inventory);
        ArgumentNullException.ThrowIfNull(economy);
        Span<ItemSlot> slots = stackalloc ItemSlot[PlayerInventoryLayout.TotalCapacity];
        Span<RepairRequirement> rows = stackalloc RepairRequirement[RepairPlan.MaxRequirements];
        RepairPlan full = state.BuildPlan(inventory, economy, slots, rows, partial: false);
        if (state.TryGetHeldPlan(rows, out RepairPlan held))
        {
            full = held;
        }

        Span<RepairRequirement> partialRows = stackalloc RepairRequirement[RepairPlan.MaxRequirements];
        RepairPlan partial = state.BuildPlan(inventory, economy, slots, partialRows, partial: true);
        (float ox, float oy) = RepairLayout.Origin(viewportWidth, viewportHeight);

        geometryBatch.Begin(screenProj);
        geometryBatch.FillRectangle(new RectangleF(0f, 0f, viewportWidth, viewportHeight), new ColorRgba(4, 6, 12, ModalTransition.ScaleAlpha(138, backdropFade)));
        geometryBatch.End();

        spriteBatch.Begin(DepthSortMode.Immediate, transformMatrix: screenProj);
        this.DrawSkin(state, spriteBatch, skin, in full, in partial, ox, oy, mouse);
        spriteBatch.End();

        geometryBatch.Begin(screenProj);
        this.DrawGeometry(state, geometryBatch, inventory, art, slots, in full, rows[..full.RequirementCount], ox, oy);
        geometryBatch.End();

        spriteBatch.Begin(DepthSortMode.Immediate, transformMatrix: screenProj);
        this.DrawText(state, spriteBatch, font, inventory, economy, slots, in full, rows[..full.RequirementCount], in partial, ox, oy);
        spriteBatch.End();
    }

    private void DrawSkin(RepairWindowState state, SpriteBatch spriteBatch, NineSliceUiSkin skin, in RepairPlan full, in RepairPlan partial, float ox, float oy, Vector2? mouse)
    {
        ColorRgba frame = state.Vfx.IsPlayingSuccess ? UiPalette.ConfirmBorder : UiPalette.BorderOuter;
        skin.DrawWindow(spriteBatch, new RectangleF(ox, oy, RepairLayout.PanelW, RepairLayout.PanelH), frame, bodyAlpha: 246);
        skin.DrawCard(spriteBatch, RepairLayout.ListCard(ox, oy), UiPalette.BorderSubtle, bodyAlpha: 236);
        skin.DrawCard(spriteBatch, RepairLayout.DetailCard(ox, oy), UiPalette.BorderSubtle, bodyAlpha: 236);

        RectangleF close = RepairLayout.CloseRect(ox, oy);
        bool hoverClose = mouse.HasValue && close.Contains(mouse.Value);
        skin.DrawButton(spriteBatch, in close, hoverClose ? UiPalette.DangerHoverFill : UiPalette.DangerFill, UiPalette.DangerBorder);

        if (state.Damaged.Count > RepairLayout.MaxRows)
        {
            skin.DrawButton(spriteBatch, RepairLayout.ScrollUpRect(ox, oy), UiPalette.CardFill, UiPalette.BorderSubtle);
            skin.DrawButton(spriteBatch, RepairLayout.ScrollDownRect(ox, oy), UiPalette.CardFill, UiPalette.BorderSubtle);
        }

        for (int i = 0; i < RepairLayout.MaxRows && state.ScrollOffset + i < state.Damaged.Count; i++)
        {
            bool selected = state.Damaged[state.ScrollOffset + i] == full.SlotIndex;
            RectangleF row = RepairLayout.ItemRow(ox, oy, i);
            bool hover = !selected && mouse.HasValue && row.Contains(mouse.Value);
            skin.DrawSlot(
                spriteBatch,
                in row,
                selected ? UiPalette.SlotSelectedFill : hover ? UiPalette.SlotHoverFill : UiPalette.SlotFill,
                selected ? UiPalette.BorderActive : UiPalette.BorderSubtle);
        }

        skin.DrawSlot(spriteBatch, RepairLayout.StageRect(ox, oy), UiPalette.SlotFill, UiPalette.BorderOuter);
        bool idle = !state.Vfx.IsActive;
        DrawActionButton(spriteBatch, skin, RepairLayout.FullButtonRect(ox, oy), idle && full.HasItem && full.CanRepair, mouse);
        if (partial.IsPartial)
        {
            // Without a partial plan the slot shows a muted note, not a dead button.
            DrawActionButton(spriteBatch, skin, RepairLayout.PartialButtonRect(ox, oy), idle && partial.CanRepair, mouse);
        }
    }

    private static void DrawActionButton(SpriteBatch spriteBatch, NineSliceUiSkin skin, RectangleF rect, bool enabled, Vector2? mouse)
    {
        bool hover = enabled && mouse.HasValue && rect.Contains(mouse.Value);
        skin.DrawButton(
            spriteBatch,
            in rect,
            enabled ? (hover ? new ColorRgba(92, 80, 52, 245) : new ColorRgba(62, 54, 38, 240)) : UiPalette.SlotFill,
            enabled ? UiPalette.BorderActive : UiPalette.BorderSubtle);
    }

    private void DrawGeometry(
        RepairWindowState state,
        GeometryBatch batch,
        IWorldInventoryView world,
        IVectorArtLibrary? art,
        ReadOnlySpan<ItemSlot> slots,
        in RepairPlan plan,
        ReadOnlySpan<RepairRequirement> rows,
        float ox,
        float oy)
    {
        UiGlyphs.DrawClose(batch, RepairLayout.CloseRect(ox, oy), UiPalette.TextPrimary);
        if (art is not null && art.TryGetUiIcon("repair", out CompiledItemVectorArt? titleIcon))
        {
            VectorRigRenderer.DrawItemIcon(batch, titleIcon, new Vector2(ox + 30f, oy + 22f), 20f);
        }

        for (int i = 0; i < RepairLayout.MaxRows && state.ScrollOffset + i < state.Damaged.Count; i++)
        {
            ItemSlot item = slots[state.Damaged[state.ScrollOffset + i]];
            RectangleF row = RepairLayout.ItemRow(ox, oy, i);
            if (art is not null && art.TryGetItem(item.ItemId, out CompiledItemVectorArt? icon))
            {
                VectorRigRenderer.DrawItemIcon(batch, icon, new Vector2(row.X + 22f, row.Y + (row.Height * 0.5f)), 26f);
            }

            float max = MaxDurabilityOf(world.Items.Rules.Repair, in item);
            float share = max > 0f ? Math.Clamp(item.Durability / max, 0f, 1f) : 0f;
            RectangleF mini = new(row.X + 46f, row.Y + row.Height - 4f, 150f, 3f);
            batch.FillRectangle(mini, s_barBack);
            batch.FillRectangle(new RectangleF(mini.X, mini.Y, mini.Width * share, mini.Height), DurabilityColor(share));
        }

        RectangleF stage = RepairLayout.StageRect(ox, oy);
        Vector2 center = new(stage.X + (stage.Width * 0.5f), stage.Y + 40f);
        DrawAnvilStructureIcon(batch, art, new Vector2(center.X, stage.Bottom - 22f), 60f);

        state.Vfx.DrawBehind(batch, center, stage);
        if (plan.HasItem && art is not null && art.TryGetItem(plan.ItemId, out CompiledItemVectorArt? itemArt))
        {
            VectorRigRenderer.DrawItemIcon(batch, itemArt, center, 38f);
        }

        state.Vfx.DrawFront(batch, center);
        if (!plan.HasItem)
        {
            return;
        }

        // The durability bar: now (gold), the planned gain (green ghost), animated while the hammer works.
        RepairQuote quote = plan.Quote;
        RectangleF bar = RepairLayout.DurabilityBar(ox, oy);
        float now = quote.Durability / quote.MaxDurability;
        float shown = state.Vfx.GetBarFraction(now);
        batch.FillRectangle(bar, s_barBack);
        if (!state.Vfx.IsActive)
        {
            batch.FillRectangle(new RectangleF(bar.X, bar.Y, bar.Width * (quote.NewDurability / quote.MaxDurability), bar.Height), s_barGain);
        }

        batch.FillRectangle(new RectangleF(bar.X, bar.Y, bar.Width * shown, bar.Height), DurabilityColor(shown));
        float flash = state.Vfx.FlashStrength;
        if (flash > 0f)
        {
            batch.FillRectangle(bar, s_barFlash with { A = (byte)(200 * flash) });
        }

        CompiledItemVectorArt? coin = null;
        _ = art?.TryGetUiIcon("coin", out coin);
        for (int i = 0; i < rows.Length; i++)
        {
            Vector2 at = new(ox + RepairLayout.RequirementX + 10f, oy + RepairLayout.RequirementY + 8f + (i * RepairLayout.RequirementH));
            CompiledItemVectorArt? icon = null;
            if (rows[i].Kind == RepairRequirementKind.Gold)
            {
                icon = coin;
            }
            else if (art is not null && rows[i].Kind == RepairRequirementKind.Material)
            {
                _ = art.TryGetItem(rows[i].ItemId, out icon);
            }
            else if (rows[i].Kind != RepairRequirementKind.Gold)
            {
                DrawAnvilStructureIcon(batch, art, at, 16f);
                continue;
            }

            if (icon is not null)
            {
                VectorRigRenderer.DrawItemIcon(batch, icon, at, 16f);
            }
        }
    }

    private void DrawText(
        RepairWindowState state,
        SpriteBatch spriteBatch,
        BitmapFont font,
        IWorldInventoryView inventory,
        IWorldEconomyView economy,
        ReadOnlySpan<ItemSlot> slots,
        in RepairPlan plan,
        ReadOnlySpan<RepairRequirement> rows,
        in RepairPlan partial,
        float ox,
        float oy)
    {
        ColorRgba black = UiPalette.TextOutline;
        RepairTable table = inventory.Items.Rules.Repair;
        spriteBatch.DrawOutlinedString(font, GameText.Get("repair.title"), new Vector2(ox + 46f, oy + 13f), UiPalette.TextWarm, black, 1, 1f);
        int tier = economy.GetRepairStationTier(state.Venue);
        string venue = state.Venue == RepairVenue.Blacksmith
            ? GameText.Get(tier > 0 ? "repair.venue.blacksmith" : "repair.venue.no_blacksmith")
            : GameText.Get(VenueKey(table, tier));
        NineSliceUiSkin.DrawTruncatedOutlinedString(
            spriteBatch,
            font,
            venue,
            new Vector2(ox + 170f, oy + 14f),
            300f,
            tier > 0 ? UiPalette.ConfirmBorder : UiPalette.DangerBorder,
            black,
            1f);

        spriteBatch.DrawOutlinedString(font, _listCountText.Format("repair.list_count", new TextArg("count", state.Damaged.Count)), new Vector2(ox + 26f, oy + 52f), UiPalette.TextMuted, black, 1, 1f);
        if (state.Damaged.Count > RepairLayout.MaxRows)
        {
            NineSliceUiSkin.DrawCenteredText(spriteBatch, font, "^", RepairLayout.ScrollUpRect(ox, oy), UiPalette.TextPrimary, black, 1f);
            NineSliceUiSkin.DrawCenteredText(spriteBatch, font, "v", RepairLayout.ScrollDownRect(ox, oy), UiPalette.TextPrimary, black, 1f);
        }

        for (int i = 0; i < RepairLayout.MaxRows && state.ScrollOffset + i < state.Damaged.Count; i++)
        {
            ushort s = state.Damaged[state.ScrollOffset + i];
            ItemSlot item = slots[s];
            RectangleF row = RepairLayout.ItemRow(ox, oy, i);
            float max = MaxDurabilityOf(inventory.Items.Rules.Repair, in item);
            NineSliceUiSkin.DrawTruncatedOutlinedString(spriteBatch, font, inventory.Items.GetDisplayName(item.ItemId), new Vector2(row.X + 46f, row.Y + 5f), 150f, UiPalette.TextPrimary, black, 1f);
            string tag = s >= PlayerInventoryLayout.BagLimit ? GameText.Get("repair.tag.equipped")
                : s < PlayerInventoryLayout.HotbarCount ? _rowSlotTags[i].Format("repair.tag.slot", new TextArg("slot", s + 1))
                : GameText.Get("repair.tag.bag");
            string durability = _rowDurability[i].Get((tag, Whole(item.Durability), Whole(max)), static k => $"{k.Tag}  {k.Durability}/{k.Max}");
            spriteBatch.DrawOutlinedString(font, durability, new Vector2(row.X + 46f, row.Y + 21f), UiPalette.TextMuted, black, 1, 1f);
        }

        if (state.Damaged.Count == 0)
        {
            spriteBatch.DrawOutlinedString(font, GameText.Get("repair.none_damaged"), new Vector2(ox + 26f, oy + 82f), UiPalette.TextMuted, black, 1, 1f);
        }

        if (!plan.HasItem)
        {
            spriteBatch.DrawOutlinedString(font, GameText.Get("repair.select"), new Vector2(ox + RepairLayout.InfoX, oy + 66f), UiPalette.TextMuted, black, 1, 1f);
            return;
        }

        RepairQuote quote = plan.Quote;
        NineSliceUiSkin.DrawTruncatedOutlinedString(
            spriteBatch,
            font,
            inventory.Items.GetDisplayName(plan.ItemId),
            new Vector2(ox + RepairLayout.InfoX, oy + 58f),
            210f,
            UiPalette.TextPrimary,
            black,
            1.25f);
        spriteBatch.DrawOutlinedString(
            font,
            _durabilityText.Format("repair.durability", new TextArg("now", Whole(quote.Durability)), new TextArg("max", Whole(quote.MaxDurability))),
            new Vector2(ox + RepairLayout.InfoX, oy + 86f),
            UiPalette.TextMuted,
            black,
            1,
            1f);
        spriteBatch.DrawOutlinedString(
            font,
            state.Vfx.IsPlayingSuccess
                ? GameText.Get("repair.done")
                : _restoresText.Format(
                    "repair.restores",
                    new TextArg("amount", Whole(quote.RestoredDurability)),
                    new TextArg("after", Whole(quote.NewDurability))),
            new Vector2(ox + RepairLayout.InfoX, oy + 132f),
            state.Vfx.IsPlayingSuccess ? UiPalette.ConfirmBorder : UiPalette.TextWarm,
            black,
            1,
            1f);

        spriteBatch.DrawOutlinedString(font, GameText.Get("repair.requirements"), new Vector2(ox + RepairLayout.RequirementX, oy + RepairLayout.RequirementY - 24f), UiPalette.TextWarm, black, 1, 1f);
        for (int i = 0; i < rows.Length; i++)
        {
            RepairRequirement row = rows[i];
            CachedText? reqCache = i < _reqTexts.Length ? _reqTexts[i] : null;
            string text = row.Kind switch
            {
                RepairRequirementKind.Material => FormatReq(reqCache,
                    "repair.material",
                    new TextArg("name", inventory.Items.GetDisplayName(row.ItemId)),
                    new TextArg("have", row.Have),
                    new TextArg("need", row.Need)),
                RepairRequirementKind.Gold => FormatReq(reqCache, "repair.fee", new TextArg("gold", row.Need), new TextArg("have", row.Have)),
                RepairRequirementKind.Station => row.IsMet
                    ? FormatReq(reqCache, "repair.station.ok", new TextArg("station", GameText.Get(StationKey(table, (int)row.Need))))
                    : FormatReq(reqCache,
                        "repair.station.low",
                        new TextArg("station", GameText.Get(StationKey(table, (int)row.Need))),
                        new TextArg("here", GameText.Get(StationKey(table, (int)row.Have)))),
                _ => string.Empty,
            };
            NineSliceUiSkin.DrawTruncatedOutlinedString(
                spriteBatch,
                font,
                text,
                new Vector2(ox + RepairLayout.RequirementX + 26f, oy + RepairLayout.RequirementY + (i * RepairLayout.RequirementH)),
                310f,
                row.IsMet ? UiPalette.ConfirmBorder : UiPalette.DangerBorder,
                black,
                1f);
        }

        string fullLabel = state.Vfx.IsWorking ? GameText.Get("repair.button.working") : GameText.Get("repair.button.full");
        bool fullEnabled = state.Vfx.IsWorking || (!state.Vfx.IsActive && plan.HasItem && plan.CanRepair);
        NineSliceUiSkin.DrawCenteredText(spriteBatch, font, fullLabel, RepairLayout.FullButtonRect(ox, oy), fullEnabled ? UiPalette.TextPrimary : UiPalette.TextDisabled, black, 1f);
        string partialLabel = partial.IsPartial
            ? _partialBtnText.Format("repair.button.partial", new TextArg("steps", partial.Quote.Steps), new TextArg("total", partial.Quote.StepsNeeded))
            : GameText.Get("repair.button.partial_none");
        NineSliceUiSkin.DrawCenteredTruncatedText(
            spriteBatch,
            font,
            partialLabel,
            RepairLayout.PartialButtonRect(ox, oy),
            RepairLayout.ButtonW - 10f,
            partial.IsPartial ? UiPalette.TextPrimary : UiPalette.TextMuted,
            black,
            partial.IsPartial ? 1f : 0.85f);
    }

    private static string FormatReq(CachedText? cache, string key, params ReadOnlySpan<TextArg> args) =>
        cache is not null ? cache.Format(key, args) : GameText.Format(key, args);

    // The name of a station tier: blacksmith, forge anvil or workbench (repair.json → stations).
    private static string StationKey(RepairTable table, int tier) =>
        tier <= 0 ? "repair.station.none"
            : tier >= table.BlacksmithTier ? "repair.station.blacksmith"
            : tier >= table.ForgeAnvilTier ? "repair.station.anvil"
            : "repair.station.workbench";

    // The window header at a player station: which one is in reach.
    private static string VenueKey(RepairTable table, int tier) =>
        tier <= 0 ? "repair.venue.none"
            : tier >= table.ForgeAnvilTier ? "repair.venue.anvil"
            : "repair.venue.workbench";

    // The effective maximum as the synced repair table quotes it (enhancement included).
    private static float MaxDurabilityOf(RepairTable table, in ItemSlot item) =>
        table.TryQuote(in item, 1, RepairVenue.Station, out RepairQuote quote) == RepairError.None ? quote.MaxDurability : 0f;

    private static long Whole(float value) => (long)MathF.Round(value);

    private static CachedText[] NewTagCaches(int count)
    {
        CachedText[] caches = new CachedText[count];
        for (int i = 0; i < count; i++)
        {
            caches[i] = new CachedText();
        }

        return caches;
    }

    private static void DrawAnvilStructureIcon(GeometryBatch batch, IVectorArtLibrary? art, Vector2 center, float sizePx)
    {
        if (art is null || !art.TryGetStructure((byte)StructureKind.ForgeAnvil, out CompiledStructureArt? anvilArt) || anvilArt.Shapes.Length == 0)
        {
            return;
        }

        float scale = sizePx / 32f;
        Vector2 origin = center - new Vector2(16f * scale, 16f * scale);
        BonePose pose = BonePose.Identity;
        CompiledVectorShape[] shapes = anvilArt.Shapes;
        for (int s = 0; s < shapes.Length; s++)
        {
            VectorRigRenderer.DrawShapeAt(batch, in shapes[s], in pose, origin, scale, scale, hitFlash: 0f, alpha: 255);
        }
    }

    private static ColorRgba DurabilityColor(float share) =>
        share < 0.25f ? new ColorRgba(239, 68, 68, 255) : share < 0.75f ? s_barNow : new ColorRgba(74, 222, 128, 255);
}
