// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Contracts.Items.Forge;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Abstractions.Localization.Text;
using Carbon.Desktop.Abstractions.World.Ports;
using Carbon.Desktop.Hud.Common.Frames;
using Carbon.Desktop.Hud.Economy.Stations;
using Carbon.Desktop.Hud.ItemCells.Cards;
using Carbon.Desktop.Rendering.Effects.Forge.Sculpting;
using Carbon.Desktop.Ui.Controls.Layout;
using Carbon.Desktop.Ui.Controls.Text;
using Carbon.Desktop.Ui.Skin;
using Carbon.Desktop.Ui.Skin.Elements;
using Carbon.Desktop.Ui.Skin.Panels;
using Carbon.Economy.Vendor;
using Carbon.Graphics.Batching;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Sprites;
using Carbon.Graphics.Fonts.Rendering;
using Carbon.Items.Containers;
using Carbon.Items.Repair;

namespace Carbon.Desktop.Hud.Economy.Repair;

/// <summary>
/// Draws the repair window (ADR-028) from its <see cref="RepairWindowState"/>: the damaged gear at the left
/// (<see cref="RepairList"/>), the chosen piece and what its repair takes at the right (<see cref="RepairDetail"/>), and
/// the buttons to repair it fully or as far as the bag pays. The server checks and spends everything.
/// </summary>
internal sealed class RepairModalWidget
{
    private readonly IWorldInventoryView _inventory;

    internal RepairModalWidget(IWorldInventoryView inventory, ItemCardFactory cards)
    {
        _inventory = inventory;
        _card = cards.Card();
    }

    private readonly RepairList _list = new();
    private readonly RepairDetail _detail = new();
    private readonly ItemCardPopup _card;
    private readonly UiGlyphQueue _signs = new();
    private readonly CachedText _partial = new();
    private readonly ItemSlot[] _slots = new ItemSlot[PlayerInventoryLayout.TotalCapacity];

    /// <summary>Gets whether <paramref name="mouse"/> is inside the window.</summary>
    public static bool ContainsPoint(Vector2 mouse, int viewportWidth, int viewportHeight)
    {
        (float ox, float oy) = RepairLayout.Origin(viewportWidth, viewportHeight);
        return RepairLayout.Window(ox, oy).Contains(mouse);
    }

    /// <summary>The geometry pass: the item art, inside a begun batch.</summary>
    internal void DrawGeometry(
        in HudWindowFrame frame, RepairWindowState state, in RepairPlan full, ReadOnlySpan<RepairRequirement> requirements, bool reduceFlashes = false)
    {
        (float ox, float oy) = RepairLayout.Origin(frame.ViewportWidth, frame.ViewportHeight);
        UiWindowFrame.DrawCloseGlyph(frame.Geometry, RepairLayout.Window(ox, oy));
        RepairList.DrawGeometry(frame.Geometry, _inventory, frame.Art, state, _slots, ox, oy, frame.AnimTime, frame.Quality);
        RepairDetail.DrawGeometry(
            frame.Geometry, frame.Art, state, in full, requirements, ox, oy, frame.AnimTime, new StageStyle(frame.Quality, frame.ReduceMotion, reduceFlashes));
    }

    /// <summary>Draws the window in three passes (frames, art, text) and the card of the item under the pointer.</summary>
    public void Render(
        in HudWindowFrame frame, RepairWindowState state, IWorldEconomyView economy, bool pointerDown, StationOffer offer = default, bool reduceFlashes = false)
    {
        ArgumentNullException.ThrowIfNull(state);
        ArgumentNullException.ThrowIfNull(economy);
        Span<RepairRequirement> rows = stackalloc RepairRequirement[RepairPlan.MaxRequirements];
        RepairPlan full = state.BuildPlan(_inventory, economy, _slots, rows, partial: false);
        if (state.TryGetHeldPlan(rows, out RepairPlan held))
        {
            full = held;
        }

        Span<RepairRequirement> partialRows = stackalloc RepairRequirement[RepairPlan.MaxRequirements];
        RepairPlan partial = state.BuildPlan(_inventory, economy, _slots, partialRows, partial: true);
        ReadOnlySpan<RepairRequirement> requirements = rows[..full.RequirementCount];
        (float ox, float oy) = RepairLayout.Origin(frame.ViewportWidth, frame.ViewportHeight);
        SpriteBatch sprites = frame.SpriteBatch;
        NineSliceUiSkin skin = frame.Skin;

        frame.Geometry.Begin(frame.ScreenProj);
        UiWindowFrame.DrawScrim(frame.Geometry, frame.ViewportWidth, frame.ViewportHeight, frame.TransitionAlpha);
        frame.Geometry.End();

        RectangleF close = RepairLayout.CloseRect(ox, oy);
        RectangleF fullButton = RepairLayout.FullButtonRect(ox, oy);
        RectangleF partialButton = RepairLayout.PartialButtonRect(ox, oy);
        UiButtonState fullState = UiButton.Resolve(in fullButton, frame.Mouse, pointerDown, !state.Vfx.IsActive && full.HasItem && full.CanRepair);
        UiButtonState partialState = UiButton.Resolve(in partialButton, frame.Mouse, pointerDown, !state.Vfx.IsActive && partial.CanRepair);

        sprites.Begin(DepthSortMode.Immediate, transformMatrix: frame.ScreenProj);
        UiWindowFrame.Draw(sprites, skin, RepairLayout.Window(ox, oy), UiButton.Resolve(in close, frame.Mouse, pointerDown));
        _list.DrawSkin(sprites, skin, _inventory, state, _slots, full.HasItem ? full.SlotIndex : -1, ox, oy, frame.Mouse, pointerDown);
        RepairDetail.DrawSkin(sprites, skin, _inventory, state, in full, requirements.Length, ox, oy, reduceFlashes);
        UiButton.Draw(sprites, skin, in fullButton, UiButtonKind.Primary, fullState);
        if (partial.IsPartial)
        {
            UiButton.Draw(sprites, skin, in partialButton, UiButtonKind.Secondary, partialState);
        }

        RectangleF panel = RepairLayout.Window(ox, oy);
        StationSwitch.DrawSkin(sprites, skin, in panel, in offer, StationScreen.Repair, frame.Mouse, pointerDown);
        bool both = RepairPlaces.HasBoth(economy);
        if (both)
        {
            RepairVenueTabs.DrawSkin(sprites, skin, ox, oy, state.Venue, frame.Mouse, pointerDown);
        }

        sprites.End();

        frame.Geometry.Begin(frame.ScreenProj);
        this.DrawGeometry(in frame, state, in full, requirements, reduceFlashes);
        StationSwitch.DrawGlyphs(frame.Geometry, in panel, in offer, StationScreen.Repair);
        frame.Geometry.End();

        sprites.Begin(DepthSortMode.Immediate, transformMatrix: frame.ScreenProj);
        BitmapFont font = frame.Font;
        RepairList.DrawCellText(sprites, skin, frame.Fonts, _inventory, state, _slots, ox, oy);
        UiWindowFrame.DrawTitle(sprites, font, GameText.Get("repair.title"), ox + UiMetrics.WindowInset, oy, StationSwitchLayout.Left(in panel, in offer) - ox - (UiMetrics.WindowInset * 2f));
        _list.DrawText(sprites, skin, frame.Fonts, _inventory, state, _slots, ox, oy);
        _detail.DrawText(sprites, _signs, skin, frame.Fonts, _inventory, state, in full, requirements, ox, oy);
        if (both)
        {
            RepairVenueTabs.DrawText(sprites, font, _inventory.Items.Rules.Repair, economy.GetRepairStationTier(RepairVenue.Station), state.Venue, ox, oy);
        }
        else
        {
            DrawVenue(
                sprites, font, _inventory.Items.Rules.Repair, state.Venue, economy.GetRepairStationTier(state.Venue),
                economy.GetRepairStationTier(RepairVenue.Station) > 0, ox, oy);
        }
        if (full.HasItem && !full.CanRepair && !state.Vfx.IsActive && RepairReason.KeyOf(requirements) is { } reason)
        {
            RectangleF line = RepairLayout.Reason(ox, oy);
            UiText.DrawCenteredTruncatedText(sprites, font, GameText.Get(reason), in line, line.Width, UiPalette.DangerText, UiPalette.TextOutline, UiMetrics.CaptionScale);
        }

        UiButton.DrawLabel(
            sprites,
            font,
            state.Vfx.IsWorking ? GameText.Get("repair.button.working") : GameText.Get("repair.button.full"),
            in fullButton,
            state.Vfx.IsWorking ? UiButtonState.Normal : fullState);
        if (partial.IsPartial)
        {
            string label = _partial.Format("repair.button.partial", new TextArg("steps", partial.Quote.Steps), new TextArg("total", partial.Quote.StepsNeeded));
            UiButton.DrawLabel(sprites, font, label, in partialButton, partialState);
        }

        _signs.Draw(sprites, skin);
        sprites.End();
        this.DrawCard(in frame, state, in full, requirements, ox, oy);
    }

    // Which station or smith the window works at.
    private static void DrawVenue(SpriteBatch spriteBatch, BitmapFont font, RepairTable table, RepairVenue venue, int tier, bool stationInReach, float ox, float oy)
    {
        string key = RepairPlaces.VenueLineKey(table, venue, tier, stationInReach);
        _ = TwoLineText.Draw(
            spriteBatch, font, GameText.Get(key), RepairLayout.Venue(ox, oy), tier > 0 ? UiPalette.SuccessText : UiPalette.DangerText, centered: true);
    }

    private void DrawCard(
        in HudWindowFrame frame, RepairWindowState state, in RepairPlan plan, ReadOnlySpan<RepairRequirement> requirements, float ox, float oy)
    {
        if (frame.Mouse is { } mouse)
        {
            for (int i = 0; i < RepairLayout.MaxRows && state.Range.First + i < state.Damaged.Count; i++)
            {
                RectangleF row = RepairLayout.ItemRowRect(ox, oy, i);
                if (row.Contains(mouse))
                {
                    _card.Render(frame.CardSurface, in _slots[state.Damaged[state.Range.First + i]], in row);
                    return;
                }
            }

            RectangleF stage = RepairLayout.StageRect(ox, oy);
            if (plan.HasItem && stage.Contains(mouse))
            {
                _card.Render(frame.CardSurface, in _slots[plan.SlotIndex], in stage);
                return;
            }

            if (RepairDetail.TryGetHovered(mouse, requirements, ox, oy, out uint itemId, out RectangleF anchor))
            {
                ItemSlot material = new(itemId, 1);
                _card.Render(frame.CardSurface, in material, in anchor);
                return;
            }
        }

        _card.Hide();
    }
}
