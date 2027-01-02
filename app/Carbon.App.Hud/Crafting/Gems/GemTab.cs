// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.App.Abstractions.World.Ports;
using Carbon.App.Hud.Common;
using Carbon.App.Hud.Crafting.Drilling;
using Carbon.App.Hud.Crafting.Forge;
using Carbon.App.Ui.Controls.Layout;
using Carbon.Economy.Gems;
using Carbon.Graphics.Batching.Common;
using Carbon.Items.Containers;
using static Carbon.App.Hud.Crafting.Gems.SocketLayout;

namespace Carbon.App.Hud.Crafting.Gems;

/// <summary>
/// The gem tab of the forge window (ADR-093): the picked socket and gem, the press that asks for the one action and what
/// the keyboard walks. <see cref="GemPlanner"/> says what the action is, <see cref="GemView"/> draws it.
/// </summary>
internal sealed class GemTab : IForgeTab
{
    private readonly GemView _view;
    private readonly IWorldEconomyView _economy;
    private readonly UiChangeGuard<(bool Drills, SocketAction Action)> _guard = new();
    private int _socket;
    private Gem _gem;
    private bool _asksDrill;
    private (int Slot, ulong InstanceId, uint ItemId) _piece = (-1, 0UL, 0U);
    private Gem _wanted;

    public GemTab(IWorldInventoryView inventory, IWorldEconomyView economy)
    {
        _economy = economy;
        _view = new GemView(inventory, economy);
        this.Drill = new DrillPane(inventory, economy);
    }

    /// <summary>Gets what drills a socket not yet drilled (ADR-197).</summary>
    public DrillPane Drill { get; }

    /// <summary>Takes the gem the player asked to see on the combine tab, once (ADR-226).</summary>
    public bool TryTakeCombine(out Gem gem)
    {
        gem = _wanted;
        _wanted = default;
        return gem.IsValid;
    }

    /// <summary>Gets what the tab means for the chosen piece.</summary>
    internal GemPlan Plan(in ForgeContext context)
    {
        ItemSlot target = context.Item;
        return this.Drill.TryHeld(in context, out GemPlan held)
            ? held
            : GemPlanner.Plan(context.Rules, context.Slots, in target, _socket, this.Shown(in context), _economy);
    }

    public void Forget()
    {
        _guard.Forget();
        this.Drill.Forget();
        _wanted = default;
    }

    public void Step(float dt, in ForgeContext context, bool reduceMotion)
    {
        this.Follow(in context);
        this.Drill.Step(dt, in context);
        GemPlan plan = this.Plan(in context);
        _guard.Show((plan.Drill.IsOffered, plan.Action), context.Now);
        _view.Follow(in context);
    }

    public IForgeRequest? Click(Vector2 mouse, in ForgeContext context)
    {
        this.Follow(in context);
        GemPlan plan = this.Plan(in context);
        if (OpenRect(in context, in plan).Contains(mouse))
        {
            _wanted = this.Shown(in context);
            return null;
        }

        for (int i = 0; i < plan.Sockets; i++)
        {
            if (SocketRect(context.Ox, context.Oy, i, plan.Sockets).Contains(mouse))
            {
                _socket = i;
                _guard.Forget();
                return null;
            }
        }

        _asksDrill = plan.Drill.IsOffered;
        if (plan.Drill.IsOffered)
        {
            return this.Drill.Click(mouse, in context, in plan, out IForgeRequest? drill) && _guard.Takes((true, plan.Action), context.Now) ? drill : null;
        }

        if (plan.Sockets > 0 && GemShelf.TryPick(mouse, in context, this.Shown(in context), out Gem picked))
        {
            _gem = picked;
            _guard.Forget();
            return null;
        }

        // Set and remove are one button: a double click must not undo, and pay for, what its first half did.
        if (!ForgeAnvilLayout.GetForgeButtonRect(context.Ox, context.Oy).Contains(mouse) || !_guard.Takes((false, plan.Action), context.Now) || !plan.Enabled || this.Drill.IsActive)
        {
            return null;
        }

        return new SocketRequest(plan.Action, (ushort)context.Slot, (byte)plan.Socket, (ushort)Math.Max(0, plan.GemSlot));
    }

    public void Sent()
    {
        // A drill press plays until it is answered; else the bag answers: a gem that lands in a socket falls into it.
        if (_asksDrill)
        {
            this.Drill.Sent();
        }
    }

    public void CollectFocus(FocusTargets targets, in ForgeContext context)
    {
        ArgumentNullException.ThrowIfNull(targets);
        GemPlan plan = this.Plan(in context);
        bool shelf = HasShelf(in plan);
        if (!shelf)
        {
            targets.Add(OpenRect(in context, in plan));
        }

        for (int i = 0; i < plan.Sockets; i++)
        {
            targets.Add(SocketRect(context.Ox, context.Oy, i, plan.Sockets));
        }

        if (plan.Drill.IsOffered)
        {
            this.Drill.CollectFocus(targets, in context, in plan);
            return;
        }

        if (plan.Sockets > 0)
        {
            GemShelf.CollectFocus(targets, in context, this.Shown(in context));
            targets.Add(OpenRect(in context, in plan));
        }

        if (plan.Enabled)
        {
            targets.Add(ForgeAnvilLayout.GetForgeButtonRect(context.Ox, context.Oy));
        }
    }

    public void DrawSkin(in ForgeFrame frame)
    {
        GemPlan plan = this.Plan(frame.Forge);
        _view.DrawSkin(in frame, in plan, this.Shown(frame.Forge));
        this.Drill.View.DrawSkin(in frame, in plan);
    }

    public void DrawGeometry(in ForgeFrame frame)
    {
        GemPlan plan = this.Plan(frame.Forge);
        _view.DrawGeometry(in frame, in plan, this.Shown(frame.Forge));
        this.Drill.View.DrawGeometry(in frame, in plan);
    }

    public void DrawCellText(in ForgeFrame frame) => GemView.DrawCellText(in frame, this.Plan(frame.Forge), this.Shown(frame.Forge));

    public void DrawText(in ForgeFrame frame, UiGlyphQueue signs)
    {
        GemPlan plan = this.Plan(frame.Forge);
        _view.DrawText(in frame, signs, in plan, this.Shown(frame.Forge));
        this.Drill.View.DrawText(in frame, signs, in plan);
    }

    public bool TryHover(Vector2 mouse, in ForgeContext context, out ItemSlot item, out RectangleF anchor)
    {
        GemPlan plan = this.Plan(in context);
        return DrillPaneView.TryHover(mouse, in context, in plan, out item, out anchor) ||
            GemView.TryHover(mouse, in context, in plan, this.Shown(in context), out item, out anchor);
    }

    /// <summary>Gets where the way to the combine tab stands: beside the shelf while there is one.</summary>
    internal static RectangleF OpenRect(in ForgeContext context, in GemPlan plan) => HasShelf(in plan)
        ? ShelfOpenRect(context.Ox, context.Oy, GemShelf.Shape(in context))
        : CombineOpenRect(context.Ox, context.Oy);

    private static bool HasShelf(in GemPlan plan) => plan.Sockets > 0 && !plan.Drill.IsOffered;

    // Another piece is shown at the socket that has something to do: an open one, else the next to drill.
    private void Follow(in ForgeContext context)
    {
        ItemSlot item = context.Item;
        (int, ulong, uint) piece = (context.Slot, item.InstanceId, item.ItemId);
        if (piece != _piece)
        {
            _piece = piece;
            _socket = GemPlanner.FirstSocket(context.Rules, in item);
        }
    }

    private Gem Shown(in ForgeContext context) => GemPlanner.Shown(context.Rules, context.Slots, _gem);
}
