// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Contracts.Items.Forge;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Abstractions.Localization.Text;
using Carbon.Desktop.Abstractions.World.Ports;
using Carbon.Desktop.Hud.Common;
using Carbon.Desktop.Hud.Common.Labels;
using Carbon.Desktop.Hud.Crafting.Forge;
using Carbon.Desktop.Hud.Crafting.Recipes;
using Carbon.Desktop.Hud.ItemCells;
using Carbon.Desktop.Rendering.Effects;
using Carbon.Desktop.Ui.Controls;
using Carbon.Desktop.Ui.Controls.Layout;
using Carbon.Desktop.Ui.Skin;
using Carbon.Desktop.Ui.Skin.Elements;
using Carbon.Desktop.VectorArt.Compiled;
using Carbon.Desktop.VectorArt.Interface;
using Carbon.Graphics.Batching.Common;
using Carbon.Items.Containers;
using Carbon.Items.Crafting;
using Carbon.Items.Enhancement;
using static Carbon.Desktop.Hud.Crafting.Enhancing.EnhanceLayout;
using static Carbon.Desktop.Hud.Crafting.Forge.ForgeAnvilLayout;

namespace Carbon.Desktop.Hud.Crafting.Enhancing;

/// <summary>Under the anvil: the bar of the odds, the materials, the protection scrolls, the attempts and the button with its price.</summary>
internal sealed class EnhanceFootView
{
    private readonly ForgeEnhancementVfx _vfx;
    private readonly ForgeOddsBar _oddsBar = new();
    private readonly AttemptChipsView _attempts = new();
    private readonly CachedText _button = new();
    private readonly CachedLabel<(int Have, int Need, int Language)>[] _counts = CachedLabel<(int Have, int Need, int Language)>.Rows(MaxMaterialRows);
    private readonly CachedText[] _scrollChoices = CachedText.CreateArray(4);

    private readonly AttemptChoice _choice;

    private readonly IWorldInventoryView _inventory;

    public EnhanceFootView(ForgeEnhancementVfx vfx, AttemptChoice choice, IWorldInventoryView inventory)
    {
        _inventory = inventory;
        _vfx = vfx;
        _choice = choice;
    }

    public void Forget() => _oddsBar.Forget();

    public void Step(float dt, EnhancePlan plan, bool reduceMotion)
    {
        if (plan.Step is not null)
        {
            _oddsBar.Step(plan.Odds, dt, reduceMotion);
        }
    }

    public void DrawSkin(in ForgeFrame frame, EnhancePlan plan, int choice)
    {
        if (plan.Step is not { } step)
        {
            return;
        }

        ForgeContext forge = frame.Forge;
        _oddsBar.Draw(frame.Window.SpriteBatch, frame.Window.Skin, GetOddsBarRect(forge.Ox, forge.Oy), plan.Odds);
        ReadOnlySpan<RecipeIngredient> materials = step.MaterialSpan;
        for (int i = 0; i < materials.Length && i < MaxMaterialRows; i++)
        {
            RectangleF row = GetMaterialRect(forge.Ox, forge.Oy, i);
            ItemRow.Draw(
                frame.Window.SpriteBatch,
                frame.Window.Skin,
                in row,
                ItemCellState.OfStack(forge.Rules, materials[i].ItemId),
                frame.Window.Mouse is { } over && row.Contains(over),
                chosen: false);
        }

        EnhancementTable table = forge.Rules.Enhancement;
        for (int i = -1; step.IsRisky && i < table.Protections.Length; i++)
        {
            RectangleF chip = GetProtectionRect(forge.Ox, forge.Oy, i, table.Protections.Length);
            bool can = EnhancePlanner.CanPickProtection(table, step, forge.Slots, i);
            UiChip.Draw(frame.Window.SpriteBatch, frame.Window.Skin, in chip, on: i == choice, hover: can && frame.Window.Mouse is { } over && chip.Contains(over));
        }

        _attempts.DrawSkin(in frame, _choice);
        RectangleF button = GetSeriesButtonRect(forge.Ox, forge.Oy);
        UiButton.Draw(
            frame.Window.SpriteBatch,
            frame.Window.Skin,
            in button,
            _choice.IsArmed ? UiButtonKind.Danger : UiButtonKind.Primary,
            UiButton.Resolve(in button, frame.Window.Mouse, frame.PointerDown, plan.CanStart(_vfx.IsActive)));
    }

    public void DrawGeometry(in ForgeFrame frame, EnhancePlan plan)
    {
        if (plan.Step is not { } step)
        {
            return;
        }

        ForgeContext forge = frame.Forge;
        ReadOnlySpan<RecipeIngredient> materials = step.MaterialSpan;
        for (int i = 0; i < materials.Length && i < MaxMaterialRows; i++)
        {
            ItemRow.DrawIcon(
                frame.Window.Geometry,
                frame.Window.Art,
                GetMaterialRect(forge.Ox, forge.Oy, i),
                ItemCellState.OfStack(forge.Rules, materials[i].ItemId),
                frame.Window.AnimTime,
                frame.Sheen);
        }

        EnhancementTable table = forge.Rules.Enhancement;
        for (int i = 0; step.IsRisky && frame.Window.Art is { } art && i < table.Protections.Length; i++)
        {
            RectangleF chip = GetProtectionRect(forge.Ox, forge.Oy, i, table.Protections.Length);
            if (art.TryGetItem(table.Protections[i].ItemId, out CompiledItemVectorArt? scroll))
            {
                Vector2 at = new(chip.X + MathF.Floor(chip.Width * 0.5f) - 14f, chip.Y + (chip.Height * 0.5f));
                InterfaceArt.Gear(frame.Window.Geometry, scroll, at, 18f, 0, default, frame.Window.AnimTime, frame.Sheen);
            }
        }
    }

    public void DrawText(in ForgeFrame frame, UiGlyphQueue signs, EnhancePlan plan, int choice)
    {
        if (plan.Step is not { } step)
        {
            return;
        }

        this.DrawMaterials(in frame, signs, plan, step);
        this.DrawChoices(in frame, step, choice);
        _attempts.DrawText(in frame, _choice, plan.Reason, plan.Payable, _vfx.IsActive);
        this.DrawButton(in frame, signs, plan, step);
    }

    /// <summary>Gets the material or protection scroll under <paramref name="mouse"/>, for its card.</summary>
    public bool TryHover(Vector2 mouse, in ForgeContext context, EnhancePlan plan, out ItemSlot item, out RectangleF anchor)
    {
        item = ItemSlot.Empty;
        anchor = default;
        if (plan.Step is not { } step)
        {
            return false;
        }

        ReadOnlySpan<RecipeIngredient> materials = step.MaterialSpan;
        for (int i = 0; i < materials.Length && i < MaxMaterialRows; i++)
        {
            anchor = GetMaterialRect(context.Ox, context.Oy, i);
            if (anchor.Contains(mouse))
            {
                item = ForgeHover.Stack(context.Rules, materials[i].ItemId);
                return true;
            }
        }

        ReadOnlySpan<EnhancementProtection> protections = context.Rules.Enhancement.Protections;
        for (int i = 0; step.IsRisky && i < protections.Length; i++)
        {
            anchor = GetProtectionRect(context.Ox, context.Oy, i, protections.Length);
            if (anchor.Contains(mouse))
            {
                item = ForgeHover.Stack(context.Rules, protections[i].ItemId);
                return true;
            }
        }

        return false;
    }

    private UiButtonState State(in ForgeFrame frame, EnhancePlan plan, in RectangleF button) => _vfx.IsActive
        ? UiButtonState.Normal
        : UiButton.Resolve(in button, frame.Window.Mouse, frame.PointerDown, plan.CanStart(working: false));

    private void DrawMaterials(in ForgeFrame frame, UiGlyphQueue signs, EnhancePlan plan, EnhancementStep step)
    {
        ForgeContext forge = frame.Forge;
        ReadOnlySpan<RecipeIngredient> materials = step.MaterialSpan;
        for (int i = 0; i < materials.Length && i < MaxMaterialRows; i++)
        {
            int have = InventoryContainer.CountItem(forge.Slots, materials[i].ItemId);
            int need = EnhancePlanner.Needed(materials[i], plan.ScrollItemId);
            MaterialRow.DrawText(
                frame.Window.SpriteBatch,
                signs,
                frame.Window.Skin,
                frame.Window.Font,
                GetMaterialRect(forge.Ox, forge.Oy, i),
                _inventory.Items.GetDisplayName(materials[i].ItemId),
                _counts[i].Get((have, need, GameText.Current.Version), static k => $"{GameText.Numbers.Quantity(k.Have)}/{GameText.Numbers.Quantity(k.Need)}"),
                have >= need,

                // Red is said once, beside the button: here the cross marks the muted count.
                quiet: true);
        }
    }

    // The "no scroll" chip plus one per protection scroll, each with the count carried.
    private void DrawChoices(in ForgeFrame frame, EnhancementStep step, int choice)
    {
        ForgeContext forge = frame.Forge;
        EnhancementTable table = forge.Rules.Enhancement;
        for (int i = -1; step.IsRisky && i < table.Protections.Length; i++)
        {
            RectangleF chip = GetProtectionRect(forge.Ox, forge.Oy, i, table.Protections.Length);
            string label = i < 0
                ? GameText.Get("forge.scroll.none")
                : _scrollChoices[i].Format("forge.scroll.choice", new TextArg("count", InventoryContainer.CountItem(forge.Slots, table.Protections[i].ItemId)));

            // The scroll's picture and its count stand together in the middle of the chip.
            float half = MathF.Floor(chip.Width * 0.5f);
            RectangleF text = i < 0 ? chip : new RectangleF(chip.X + half - 4f, chip.Y, 32f, chip.Height);
            ColorRgba color = !EnhancePlanner.CanPickProtection(table, step, forge.Slots, i) ? UiPalette.TextDisabled
                : i == choice ? UiPalette.TextPrimary
                : UiPalette.TextMuted;
            UiText.DrawCenteredTruncatedText(frame.Window.SpriteBatch, frame.Window.Font, label, in text, text.Width - UiMetrics.Space1, color, UiPalette.TextOutline, UiMetrics.CaptionScale);
        }
    }

    private void DrawButton(in ForgeFrame frame, UiGlyphQueue signs, EnhancePlan plan, EnhancementStep step)
    {
        ForgeContext forge = frame.Forge;
        RectangleF button = GetSeriesButtonRect(forge.Ox, forge.Oy);
        bool charging = _vfx.IsActive && _vfx.PlayingOutcome == EnhancementOutcome.None;
        string action = charging ? GameText.Get("forge.forging")
            : _choice.IsArmed ? GameText.Get("forge.confirm_break")
            : _button.Format("forge.button", new TextArg("level", plan.Level + 1));
        PriceLabel.Draw(
            frame.Window.SpriteBatch,
            signs,
            frame.Window.Skin,
            frame.Window.Font,
            action,
            charging || _choice.IsArmed ? 0 : step.Gold,
            plan.Affordable,
            in button,
            this.State(in frame, plan, in button));
    }
}
