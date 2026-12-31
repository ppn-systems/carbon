// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Desktop.Abstractions.World.Ports;
using Carbon.Desktop.Hud.Common;
using Carbon.Desktop.Hud.Crafting.Forge;
using Carbon.Desktop.Rendering.Effects;
using Carbon.Desktop.Ui.Controls.Layout;
using Carbon.Graphics.Batching.Common;
using Carbon.Items.Containers;
using Carbon.Items.Enhancement;
using static Carbon.Desktop.Hud.Crafting.Enhancing.EnhanceLayout;
using static Carbon.Desktop.Hud.Crafting.Forge.ForgeAnvilLayout;

namespace Carbon.Desktop.Hud.Crafting.Enhancing;

/// <summary>
/// The enhance tab (ADR-024): the picked protection scroll, the press that starts the hammer and what the keyboard walks.
/// <see cref="EnhancePlanner"/> says what the tab means, <see cref="EnhanceView"/> draws it.
/// </summary>
internal sealed class EnhanceTab : IForgeTab
{
    private readonly ForgeEnhancementVfx _vfx;
    private readonly ForgeWork _work;
    private readonly EnhanceView _view;
    private readonly AttemptChoice _attempts = new();
    private readonly ForgeReceipt _receipt;
    private readonly IWorldEconomyView _economy;
    private int _protectionChoice = -1;
    private ushort _spent;
    private int _slot = -1;
    private ItemSlot _piece;

    public EnhanceTab(ForgeEnhancementVfx vfx, ForgeWork work, IWorldInventoryView inventory, IWorldEconomyView economy)
    {
        _economy = economy;
        _receipt = new ForgeReceipt(economy);
        _vfx = vfx;
        _work = work;
        _view = new EnhanceView(vfx, work, _attempts, _receipt, inventory, economy);
    }

    /// <summary>Gets what the tab means for the chosen piece; a piece in work keeps the scroll it spent.</summary>
    internal EnhancePlan Plan(in ForgeContext context)
    {
        ItemSlot item = context.Item;
        return EnhancePlanner.Plan(
            context.Rules,
            context.Slots,
            in item,
            _protectionChoice,
            _economy.IsNearForgeStation(),
            _economy.LocalPlayerGold,
            _work.IsHeld ? _work.ProtectionItemId : null);
    }

    /// <summary>Gets whether the forge button is drawn enabled.</summary>
    internal bool CanForge(in ForgeContext context) => this.Plan(in context).CanStart(_vfx.IsActive);

    /// <summary>Gives the protection scroll the next attempt spends (0: none); false when the one picked is not carried.</summary>
    internal bool TryResolveProtection(in ForgeContext context, out ushort scrollItemId)
    {
        scrollItemId = 0;
        uint picked = this.Plan(in context).ScrollItemId;
        if (picked == 0U)
        {
            return true;
        }

        if (InventoryContainer.CountItem(context.Slots, picked) <= 0)
        {
            return false;
        }

        scrollItemId = (ushort)picked;
        return true;
    }

    /// <summary>Gets how many attempts a press asks for.</summary>
    internal AttemptChoice Attempts => _attempts;

    public void Forget()
    {
        _view.Forget();
        _attempts.Disarm();
    }

    /// <summary>Takes that the window closed: the next one starts with a single attempt and tells nothing.</summary>
    public void Close()
    {
        _attempts.Reset();
        _receipt.Forget();
    }

    public void Step(float dt, in ForgeContext context, bool reduceMotion)
    {
        _attempts.Follow(context.Slot, context.Item.ItemId);
        _view.Step(dt, this.Plan(in context), reduceMotion);
    }

    public IForgeRequest? Click(Vector2 mouse, in ForgeContext context)
    {
        _attempts.Follow(context.Slot, context.Item.ItemId);
        EnhancementTable table = context.Rules.Enhancement;
        for (int i = -1; i < table.Protections.Length; i++)
        {
            if (GetProtectionRect(context.Ox, context.Oy, i, table.Protections.Length).Contains(mouse))
            {
                _protectionChoice = i;
                _attempts.Disarm();
                return null;
            }
        }

        for (int i = 0; i < AttemptChoice.Counts.Length; i++)
        {
            if (GetAttemptRect(context.Ox, context.Oy, i).Contains(mouse))
            {
                _attempts.Pick(i);
                return null;
            }
        }

        // A button that is off still asks: the server has the last word on what it refuses.
        if (!GetSeriesButtonRect(context.Ox, context.Oy).Contains(mouse) || context.Slot < 0 || _vfx.IsActive ||
            !this.TryResolveProtection(in context, out ushort scroll))
        {
            _attempts.Disarm();
            return null;
        }

        EnhancePlan plan = this.Plan(in context);
        if (!_attempts.Press(plan.CanBreak && plan.Reason is null))
        {
            return null;
        }

        (_slot, _piece, _spent) = (context.Slot, context.Item, scroll);
        _receipt.Press(context.Slot, _economy.Forge.ForgeResultSerial);
        return new EnhanceRequest((ushort)context.Slot, scroll, _attempts.Count);
    }

    // The hammer charges while the server rolls; the outcome effect plays when its result arrives.
    public void Sent()
    {
        _work.Begin(_slot, _piece, _spent);
        _vfx.BeginCharge(_attempts.Count);
    }

    public void CollectFocus(HudFocusTargets targets, in ForgeContext context)
    {
        ArgumentNullException.ThrowIfNull(targets);
        EnhancePlan plan = this.Plan(in context);
        EnhancementTable table = context.Rules.Enhancement;
        if (plan.Step is { IsRisky: true } step && _work.Broken.IsEmpty)
        {
            for (int i = -1; i < table.Protections.Length; i++)
            {
                if (EnhancePlanner.CanPickProtection(table, step, context.Slots, i))
                {
                    targets.Add(GetProtectionRect(context.Ox, context.Oy, i, table.Protections.Length));
                }
            }
        }

        if (plan.Step is not null && _work.Broken.IsEmpty)
        {
            for (int i = 0; i < AttemptChoice.Counts.Length; i++)
            {
                targets.Add(GetAttemptRect(context.Ox, context.Oy, i));
            }
        }

        if (this.CanForge(in context))
        {
            targets.Add(GetSeriesButtonRect(context.Ox, context.Oy));
        }
    }

    public void DrawSkin(in ForgeFrame frame) => _view.DrawSkin(in frame, this.Plan(frame.Forge), _protectionChoice);

    public void DrawGeometry(in ForgeFrame frame) => _view.DrawGeometry(in frame, this.Plan(frame.Forge));

    public void DrawCellText(in ForgeFrame frame)
    {
    }

    public void DrawText(in ForgeFrame frame, UiGlyphQueue signs) => _view.DrawText(in frame, signs, this.Plan(frame.Forge), _protectionChoice);

    public bool TryHover(Vector2 mouse, in ForgeContext context, out ItemSlot item, out RectangleF anchor) =>
        _view.TryHover(mouse, in context, this.Plan(in context), out item, out anchor);
}
