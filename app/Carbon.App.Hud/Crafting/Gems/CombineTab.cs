// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.App.Abstractions.World.Ports;
using Carbon.App.Hud.Common;
using Carbon.App.Hud.Crafting.Forge;
using Carbon.App.Ui.Controls.Layout;
using Carbon.Economy.Gems;
using Carbon.Graphics.Batching.Common;
using Carbon.Items.Containers;
using static Carbon.App.Hud.Crafting.Gems.CombineLayout;

namespace Carbon.App.Hud.Crafting.Gems;

/// <summary>
/// The combine tab of the forge window (ADR-226): the kind and level picked, what a press asks the server for and what the
/// keyboard walks. <see cref="CombineView"/> draws it; the server does the work.
/// </summary>
internal sealed class CombineTab : IForgeTab
{
    private readonly IWorldEconomyView _economy;
    private readonly CombineView _view;
    private Gem _picked;

    public CombineTab(IWorldInventoryView inventory, IWorldEconomyView economy)
    {
        _economy = economy;
        _view = new CombineView(inventory, economy);
    }

    public bool WholeWidth => true;

    /// <summary>Gets the combination the tab plays.</summary>
    public CombineMoment Moment { get; } = new();

    /// <summary>Gets the gem the tab is about: the one chosen while the bag holds it, and while its combination plays.</summary>
    public Gem Picked(in ForgeContext context)
    {
        if (!_picked.IsValid)
        {
            return CombineBag.Opening(context.Rules, context.Slots, _economy.LocalPlayerGold);
        }

        if (this.Moment.IsPlaying(context.Now) || CombineBag.Count(context.Rules, context.Slots, _picked) > 0)
        {
            return _picked;
        }

        return GemPlanner.CarriedOfKind(context.Rules, context.Slots, _picked.Kind) > 0
            ? Gem.Of(_picked.Kind, CombineBag.DefaultLevel(context.Rules, context.Slots, _picked.Kind))
            : CombineBag.Opening(context.Rules, context.Slots, _economy.LocalPlayerGold);
    }

    /// <summary>Shows <paramref name="gem"/>.</summary>
    public void Choose(Gem gem) => _picked = gem;

    public void Forget()
    {
        _picked = default;
        this.Moment.Forget();
    }

    public void Step(float dt, in ForgeContext context, bool reduceMotion)
    {
        // The combination is noticed first, so that what it takes from the bag does not move the tab while it plays.
        this.Moment.Watch(context.Rules, context.Slots, context.Now);
        _picked = this.Picked(in context);
    }

    public IForgeRequest? Click(Vector2 mouse, in ForgeContext context)
    {
        Span<GemKind> kinds = stackalloc GemKind[Gem.Kinds];
        int carried = CombineBag.CarriedKinds(context.Rules, context.Slots, kinds);
        for (int place = 0; place < carried; place++)
        {
            if (KindRect(context.Ox, context.Oy, place).Contains(mouse))
            {
                _picked = Gem.Of(kinds[place], CombineBag.DefaultLevel(context.Rules, context.Slots, kinds[place]));
                return null;
            }
        }

        Gem picked = this.Picked(in context);
        Span<int> levels = stackalloc int[Gem.Levels];
        int held = CombineBag.CarriedLevels(context.Rules, context.Slots, picked.Kind, levels);
        for (int place = 0; place < held; place++)
        {
            if (LevelRect(context.Ox, context.Oy, place).Contains(mouse))
            {
                _picked = Gem.Of(picked.Kind, levels[place]);
                return null;
            }
        }

        if (OneRect(context.Ox, context.Oy).Contains(mouse))
        {
            return this.CanCombineOne(in context)
                ? Request(SocketAction.Combine, CombineBag.SlotOf(context.Slots, context.Rules.Gems.ItemOf(picked)), 0)
                : null;
        }

        if (AllRect(context.Ox, context.Oy).Contains(mouse))
        {
            return this.CanCombineAll(in context) ? Request(SocketAction.CombineAll, 0, (byte)picked.Kind) : null;
        }

        if (CutRect(context.Ox, context.Oy, carried).Contains(mouse))
        {
            return this.CanCut(in context)
                ? Request(SocketAction.Cut, CombineBag.SlotOf(context.Slots, context.Rules.Gems.RoughGemItemId), 0)
                : null;
        }

        return null;
    }

    public void Sent()
    {
        // The bag answers: a combination that arrives in it plays.
    }

    public void CollectFocus(FocusTargets targets, in ForgeContext context)
    {
        ArgumentNullException.ThrowIfNull(targets);
        Span<GemKind> kinds = stackalloc GemKind[Gem.Kinds];
        int carried = CombineBag.CarriedKinds(context.Rules, context.Slots, kinds);
        for (int place = 0; place < carried; place++)
        {
            targets.Add(KindRect(context.Ox, context.Oy, place));
        }

        Span<int> levels = stackalloc int[Gem.Levels];
        int held = CombineBag.CarriedLevels(context.Rules, context.Slots, this.Picked(in context).Kind, levels);
        for (int place = 0; place < held; place++)
        {
            targets.Add(LevelRect(context.Ox, context.Oy, place));
        }

        if (this.CanCombineOne(in context))
        {
            targets.Add(OneRect(context.Ox, context.Oy));
        }

        if (this.CanCombineAll(in context))
        {
            targets.Add(AllRect(context.Ox, context.Oy));
        }

        if (this.CanCut(in context))
        {
            targets.Add(CutRect(context.Ox, context.Oy, carried));
        }
    }

    public void DrawSkin(in ForgeFrame frame) => _view.DrawSkin(in frame, this);

    public void DrawGeometry(in ForgeFrame frame) => _view.DrawGeometry(in frame, this);

    public void DrawCellText(in ForgeFrame frame) => CombineView.DrawCellText(in frame, this);

    public void DrawText(in ForgeFrame frame, UiGlyphQueue signs) => _view.DrawText(in frame, signs, this);

    public bool TryHover(Vector2 mouse, in ForgeContext context, out ItemSlot item, out RectangleF anchor) =>
        CombineView.TryHover(mouse, in context, this.Picked(in context), out item, out anchor);

    internal bool CanCombineOne(in ForgeContext context)
    {
        Gem picked = this.Picked(in context);
        return _economy.IsNearForgeStation() &&
            picked.Level < Gem.Levels &&
            CombineBag.Count(context.Rules, context.Slots, picked) >= context.Rules.Gems.CombineCount &&
            _economy.LocalPlayerGold >= context.Rules.Gems.GetCombineGold(picked.Level + 1);
    }

    internal bool CanCombineAll(in ForgeContext context) =>
        _economy.IsNearForgeStation() &&
        CombineBag.QuoteAll(context.Rules, context.Slots, this.Picked(in context).Kind, _economy.LocalPlayerGold).Count > 0;

    internal bool CanCut(in ForgeContext context) =>
        _economy.IsNearForgeStation() && CombineBag.SlotOf(context.Slots, context.Rules.Gems.RoughGemItemId) >= 0;

    private static SocketRequest Request(SocketAction action, int slot, byte kind) => new(action, (ushort)slot, kind, 0);
}
