// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.App.Abstractions.World.Ports;
using Carbon.App.Hud.Common;
using Carbon.App.Hud.Crafting.Forge;
using Carbon.Economy.Gems;
using Carbon.Graphics.Batching.Common;
using Carbon.Items.Containers;
using static Carbon.App.Hud.Crafting.Gems.CombineLayout;

namespace Carbon.App.Hud.Crafting.Gems;

/// <summary>
/// The combine page of the gem tab (ADR-226): every kind as a row of its levels, one press to combine three of the picked
/// level and one to combine all of the kind. <see cref="CombinePainter"/> draws it; the server does the work.
/// </summary>
internal sealed class CombinePage
{
    private readonly IWorldEconomyView _economy;

    // The level the player picked per kind; 0 lets the row choose.
    private readonly int[] _picked = new int[Gem.Kinds];

    public CombinePage(IWorldInventoryView inventory, IWorldEconomyView economy)
    {
        _economy = economy;
        this.Painter = new CombinePainter(inventory);
    }

    public CombinePainter Painter { get; }

    /// <summary>Gets the combination the page plays.</summary>
    public CombineMoment Moment { get; } = new();

    /// <summary>Gets whether a forge is in reach, without which nothing is combined.</summary>
    public bool AtForge => _economy.IsNearForgeStation();

    /// <summary>Gets the gem the row of <paramref name="kind"/> is about.</summary>
    public Gem Picked(in ForgeContext context, GemKind kind) =>
        Gem.Of(kind, _picked[(int)kind] > 0 ? _picked[(int)kind] : CombineBag.DefaultLevel(context.Rules, context.Slots, kind));

    public bool CanCombineOne(in ForgeContext context, GemKind kind) =>
        this.AtForge && CombineBag.CanCombine(context.Rules, context.Slots, this.Picked(in context, kind));

    public bool CanCombineAll(in ForgeContext context, GemKind kind) =>
        this.AtForge && CombineBag.CanCombineAny(context.Rules, context.Slots, kind);

    public void Forget()
    {
        Array.Clear(_picked);
        this.Moment.Forget();
    }

    public void Step(in ForgeContext context) => this.Moment.Watch(context.Rules, context.Slots, context.Now);

    /// <summary>Takes a press on the page, and gives what it asks the server for, if anything.</summary>
    public IForgeRequest? Click(Vector2 mouse, in ForgeContext context)
    {
        for (int k = 0; k < Gem.Kinds; k++)
        {
            GemKind kind = (GemKind)k;
            for (int level = 1; level <= Gem.Levels; level++)
            {
                if (CellRect(context.Ox, context.Oy, kind, level).Contains(mouse))
                {
                    _picked[k] = level;
                    return null;
                }
            }

            if (OneRect(context.Ox, context.Oy, kind).Contains(mouse))
            {
                Gem gem = this.Picked(in context, kind);
                return this.CanCombineOne(in context, kind)
                    ? new SocketRequest(SocketAction.Combine, (ushort)CombineBag.SlotOf(context.Rules, context.Slots, gem), 0, 0)
                    : null;
            }

            if (AllRect(context.Ox, context.Oy, kind).Contains(mouse))
            {
                return this.CanCombineAll(in context, kind) ? new SocketRequest(SocketAction.CombineAll, 0, (byte)kind, 0) : null;
            }
        }

        return null;
    }

    public void CollectFocus(FocusTargets targets, in ForgeContext context)
    {
        targets.Add(BackRect(context.Ox, context.Oy));
        for (int k = 0; k < Gem.Kinds; k++)
        {
            GemKind kind = (GemKind)k;
            for (int level = 1; level <= Gem.Levels; level++)
            {
                targets.Add(CellRect(context.Ox, context.Oy, kind, level));
            }

            if (this.CanCombineOne(in context, kind))
            {
                targets.Add(OneRect(context.Ox, context.Oy, kind));
            }

            if (this.CanCombineAll(in context, kind))
            {
                targets.Add(AllRect(context.Ox, context.Oy, kind));
            }
        }
    }

    /// <summary>Gets the gem under <paramref name="mouse"/>, for its card.</summary>
    public static bool TryHover(Vector2 mouse, in ForgeContext context, out ItemSlot item, out RectangleF anchor)
    {
        for (int k = 0; k < Gem.Kinds; k++)
        {
            for (int level = 1; level <= Gem.Levels; level++)
            {
                anchor = CellRect(context.Ox, context.Oy, (GemKind)k, level);
                if (anchor.Contains(mouse))
                {
                    item = ForgeHover.Stack(context.Rules, context.Rules.Gems.ItemOf(Gem.Of((GemKind)k, level)));
                    return true;
                }
            }
        }

        item = ItemSlot.Empty;
        anchor = default;
        return false;
    }
}
