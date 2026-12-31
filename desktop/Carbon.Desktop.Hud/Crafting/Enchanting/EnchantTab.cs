// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Desktop.Abstractions.World.Economy;
using Carbon.Desktop.Abstractions.World.Ports;
using Carbon.Desktop.Abstractions.World.Views;
using Carbon.Desktop.Hud.Common;
using Carbon.Desktop.Hud.Crafting.Forge;
using Carbon.Desktop.Ui.Controls.Layout;
using Carbon.Economy.Enchanting;
using Carbon.Graphics.Batching.Common;
using Carbon.Items.Containers;
using static Carbon.Desktop.Hud.Crafting.Enchanting.EnchantingLayout;

namespace Carbon.Desktop.Hud.Crafting.Enchanting;

/// <summary>
/// The enchant tab of the forge window (ADR-052): the picked scroll and line, the press that starts the weaving and what
/// the keyboard walks. <see cref="EnchantPlanner"/> says what can be done, <see cref="EnchantingView"/> draws it.
/// </summary>
internal sealed class EnchantTab : IForgeTab
{
    private readonly EnchantingView _view;
    private readonly IWorldEconomyView _economy;
    private readonly IForgeSession _anvil;
    private int _shownSlot = -1;
    private uint _seenSerial;
    private bool _serialSeeded;

    public EnchantTab(IWorldInventoryView inventory, IWorldEconomyView economy)
    {
        _economy = economy;
        _anvil = economy.Forge;
        _view = new EnchantingView(inventory, economy);
    }

    /// <summary>Gets what moves on the tab.</summary>
    public EnchantingEffects Effects { get; } = new();

    /// <summary>Gets the line picked for a cleanse or reroll (<c>-1</c> = none).</summary>
    public int SelectedLine { get; private set; } = -1;

    /// <summary>Gets the picked scroll choice.</summary>
    public int Choice { get; private set; }

    /// <summary>Gets the action the picked scroll performs.</summary>
    public EnchantAction Action => EnchantPlanner.ActionOf(this.Choice);

    /// <summary>Shows another item, or none (<c>-1</c>): the picked line and the running effects belonged to the one before.</summary>
    public void Show(int slot)
    {
        _shownSlot = slot;
        this.SelectedLine = -1;
        this.Effects.Clear();
    }

    /// <summary>Picks up a new server result.</summary>
    public void Observe(float dt)
    {
        uint serial = _anvil.EnchantResultSerial;
        if (!_serialSeeded)
        {
            _seenSerial = serial;
            _serialSeeded = true;
        }

        this.Effects.Update(dt);
        if (serial == _seenSerial)
        {
            return;
        }

        _seenSerial = serial;
        this.Effects.EndPending();

        // An answer about an item that is no longer shown plays nothing on the one that is.
        EnchantOutcomeView result = _anvil.LastEnchantResult;
        if (result.SlotIndex != _shownSlot)
        {
            return;
        }

        this.Effects.Play(result);
        if (result.Succeeded && result.Action == EnchantAction.Cleanse)
        {
            this.SelectedLine = -1;
        }
    }

    /// <summary>Picks scroll choice <paramref name="choice"/>.</summary>
    public void Pick(int choice) => this.Choice = Math.Clamp(choice, 0, ChoiceCount - 1);

    /// <summary>Gets why the picked action cannot run on the chosen piece, or <see langword="null"/>.</summary>
    internal string? Reason(in ForgeContext context)
    {
        ItemSlot target = context.Item;
        return EnchantPlanner.Reason(context.Rules, context.Slots, _economy, in target, this.Choice, this.SelectedLine);
    }

    /// <summary>Gets whether the action button is drawn enabled.</summary>
    internal bool CanAct(in ForgeContext context) => !this.Effects.IsPending && !context.Item.IsEmpty && this.Reason(in context) is null;

    public void Forget() => this.Effects.Clear();

    public void Step(float dt, in ForgeContext context, bool reduceMotion) => _view.Follow(in context);

    public IForgeRequest? Click(Vector2 mouse, in ForgeContext context)
    {
        for (int i = 0; i < ChoiceCount; i++)
        {
            if (ChoiceRect(context.Ox, context.Oy, i).Contains(mouse))
            {
                this.Pick(i);
                return null;
            }
        }

        ItemSlot target = context.Item;
        int lines = target.Enchantments.Count;
        for (int i = 0; i < ItemEnchantments.MaxLines; i++)
        {
            if (LineRect(context.Ox, context.Oy, i).Contains(mouse))
            {
                this.SelectedLine = i < lines ? i : -1;
                return null;
            }
        }

        if (!ForgeAnvilLayout.GetForgeButtonRect(context.Ox, context.Oy).Contains(mouse) || !this.CanAct(in context) || context.Slot < 0)
        {
            return null;
        }

        return new EnchantRequest(
            (ushort)context.Slot,
            this.Action,
            (ushort)EnchantPlanner.ScrollOf(context.Rules.Enchantments, this.Choice),
            (byte)Math.Max(0, this.SelectedLine));
    }

    // The rune circle spins while the server rolls the line (ADR-052); the result effect plays when it arrives.
    public void Sent() => this.Effects.BeginPending();

    public void CollectFocus(HudFocusTargets targets, in ForgeContext context)
    {
        ArgumentNullException.ThrowIfNull(targets);
        for (int i = 0; i < ChoiceCount; i++)
        {
            targets.Add(ChoiceRect(context.Ox, context.Oy, i));
        }

        for (int i = 0; i < context.Item.Enchantments.Count; i++)
        {
            targets.Add(LineRect(context.Ox, context.Oy, i));
        }

        if (this.CanAct(in context))
        {
            targets.Add(ForgeAnvilLayout.GetForgeButtonRect(context.Ox, context.Oy));
        }
    }

    public void DrawSkin(in ForgeFrame frame) => _view.DrawSkin(in frame, this);

    public void DrawGeometry(in ForgeFrame frame) => _view.DrawGeometry(in frame, this);

    public void DrawCellText(in ForgeFrame frame) => EnchantingView.DrawCellText(in frame);

    public void DrawText(in ForgeFrame frame, UiGlyphQueue signs) => _view.DrawText(in frame, signs, this);

    public bool TryHover(Vector2 mouse, in ForgeContext context, out ItemSlot item, out RectangleF anchor) =>
        EnchantingView.TryHover(mouse, in context, out item, out anchor);
}
