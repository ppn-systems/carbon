// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Contracts.Items.Forge;
using Carbon.Desktop.Hud.Windows;
using Carbon.Desktop.Ui.Controls;
using Carbon.Graphics.Batching.Common;
using Carbon.Items.Containers;
using Carbon.Items.Sockets;
using static Carbon.Desktop.Hud.Crafting.SocketLayout;

namespace Carbon.Desktop.Hud.Crafting;

/// <summary>
/// The gem tab of the forge window (ADR-093): the picked socket and gem, the press that asks for the one action and what
/// the keyboard walks. <see cref="GemPlanner"/> says what the action is, <see cref="GemView"/> draws it.
/// </summary>
internal sealed class GemTab : IForgeTab
{
    private readonly GemView _view = new();
    private readonly UiChangeGuard<SocketAction> _guard = new();
    private int _socket;
    private Gem _gem;

    /// <summary>Gets what the tab means for the chosen piece.</summary>
    internal GemPlan Plan(in ForgeContext context)
    {
        ItemSlot target = context.Item;
        return GemPlanner.Plan(context.Rules, context.Slots, in target, _socket, _gem, context.World);
    }

    public void Forget() => _guard.Forget();

    public void Step(float dt, in ForgeContext context, bool reduceMotion)
    {
        GemPlan plan = this.Plan(in context);
        _guard.Show(plan.Action, context.Now);
        _view.Follow(in context);
    }

    public IForgeRequest? Click(Vector2 mouse, in ForgeContext context)
    {
        GemPlan plan = this.Plan(in context);
        for (int i = 0; i < plan.Sockets; i++)
        {
            if (SocketRect(context.Ox, context.Oy, i, plan.Sockets).Contains(mouse))
            {
                _socket = i;
                _guard.Forget();
                return null;
            }
        }

        if (plan.Sockets > 0 && GemShelf.TryPick(mouse, in context, this.Shown(in context), out Gem picked))
        {
            _gem = picked;
            _guard.Forget();
            return null;
        }

        // Set and remove are one button: a double click must not undo, and pay for, what its first half did.
        if (!ForgeAnvilLayout.GetForgeButtonRect(context.Ox, context.Oy).Contains(mouse) || !_guard.Takes(plan.Action, context.Now) || !plan.Enabled)
        {
            return null;
        }

        return new SocketRequest(plan.Action, (ushort)context.Slot, (byte)plan.Socket, (ushort)Math.Max(0, plan.GemSlot));
    }

    public void Sent()
    {
        // The bag answers: a gem that lands in a socket falls into it.
    }

    public void CollectFocus(HudFocusTargets targets, in ForgeContext context)
    {
        ArgumentNullException.ThrowIfNull(targets);
        GemPlan plan = this.Plan(in context);
        for (int i = 0; i < plan.Sockets; i++)
        {
            targets.Add(SocketRect(context.Ox, context.Oy, i, plan.Sockets));
        }

        if (plan.Sockets > 0)
        {
            GemShelf.CollectFocus(targets, in context);
        }

        if (plan.Enabled)
        {
            targets.Add(ForgeAnvilLayout.GetForgeButtonRect(context.Ox, context.Oy));
        }
    }

    public void DrawSkin(in ForgeFrame frame) => _view.DrawSkin(in frame, this.Plan(frame.Forge), this.Shown(frame.Forge), _gem);

    public void DrawGeometry(in ForgeFrame frame) => _view.DrawGeometry(in frame, this.Plan(frame.Forge), this.Shown(frame.Forge));

    public void DrawCellText(in ForgeFrame frame) => GemView.DrawCellText(in frame, this.Plan(frame.Forge), this.Shown(frame.Forge));

    public void DrawText(in ForgeFrame frame, UiGlyphQueue signs) => _view.DrawText(in frame, signs, this.Plan(frame.Forge), this.Shown(frame.Forge));

    public bool TryHover(Vector2 mouse, in ForgeContext context, out ItemSlot item, out RectangleF anchor) =>
        GemView.TryHover(mouse, in context, this.Plan(in context), this.Shown(in context), out item, out anchor);

    private Gem Shown(in ForgeContext context) => GemPlanner.Shown(context.Rules, context.Slots, _gem);
}
