// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.App.Hud.Common;
using Carbon.App.Hud.Crafting.Forge;
using Carbon.App.Hud.ItemCells;
using Carbon.Graphics.Batching.Common;
using Carbon.Items.Containers;
using static Carbon.App.Hud.Crafting.Gems.SocketLayout;

namespace Carbon.App.Hud.Crafting.Gems;

/// <summary>
/// The gems one picks from on the gem tab (ADR-198): the kinds the bag holds a gem of, with how many, and under them the
/// levels it holds of the shown kind.
/// </summary>
internal static class GemShelf
{
    /// <summary>Gets what the shelf has to hold; it does not change with the kind that is shown, so its words stay put.</summary>
    public static ShelfShape Shape(in ForgeContext context)
    {
        Span<GemKind> kinds = stackalloc GemKind[Gem.Kinds];
        int carried = CombineBag.CarriedKinds(context.Rules, context.Slots, kinds);
        Span<int> levels = stackalloc int[Gem.Levels];
        int most = 0;
        for (int place = 0; place < carried; place++)
        {
            most = Math.Max(most, CombineBag.CarriedLevels(context.Rules, context.Slots, kinds[place], levels));
        }

        return new ShelfShape(carried, most);
    }

    /// <summary>Gets the gem under <paramref name="mouse"/>: a kind gives its best carried level, a level itself.</summary>
    public static bool TryPick(Vector2 mouse, in ForgeContext context, Gem shown, out Gem picked)
    {
        Span<GemKind> kinds = stackalloc GemKind[Gem.Kinds];
        int carried = CombineBag.CarriedKinds(context.Rules, context.Slots, kinds);
        Span<int> levels = stackalloc int[Gem.Levels];
        int held = CombineBag.CarriedLevels(context.Rules, context.Slots, shown.Kind, levels);
        for (int place = 0; place < carried; place++)
        {
            if (KindRect(context.Ox, context.Oy, place).Contains(mouse))
            {
                picked = GemPlanner.Best(context.Rules, context.Slots, kinds[place]);
                return true;
            }
        }

        for (int place = 0; place < held; place++)
        {
            if (LevelRect(context.Ox, context.Oy, Shape(in context), place).Contains(mouse))
            {
                picked = Gem.Of(shown.Kind, levels[place]);
                return true;
            }
        }

        picked = default;
        return false;
    }

    public static void CollectFocus(FocusTargets targets, in ForgeContext context, Gem shown)
    {
        Span<GemKind> kinds = stackalloc GemKind[Gem.Kinds];
        int carried = CombineBag.CarriedKinds(context.Rules, context.Slots, kinds);
        Span<int> levels = stackalloc int[Gem.Levels];
        int held = CombineBag.CarriedLevels(context.Rules, context.Slots, shown.Kind, levels);
        for (int place = 0; place < carried; place++)
        {
            targets.Add(KindRect(context.Ox, context.Oy, place));
        }

        for (int place = 0; place < held; place++)
        {
            targets.Add(LevelRect(context.Ox, context.Oy, Shape(in context), place));
        }
    }

    /// <summary>Draws the cells, the ring on the shown kind and on its shown level: what is ringed is what is set.</summary>
    public static void DrawSkin(in ForgeFrame frame, Gem shown)
    {
        ForgeContext forge = frame.Forge;
        Span<GemKind> kinds = stackalloc GemKind[Gem.Kinds];
        int carried = CombineBag.CarriedKinds(forge.Rules, forge.Slots, kinds);
        Span<int> levels = stackalloc int[Gem.Levels];
        int held = CombineBag.CarriedLevels(forge.Rules, forge.Slots, shown.Kind, levels);
        for (int place = 0; place < carried; place++)
        {
            Cell(in frame, KindRect(forge.Ox, forge.Oy, place), KindState(in forge, kinds[place]), kinds[place] == shown.Kind);
        }

        for (int place = 0; place < held; place++)
        {
            Cell(in frame, LevelRect(forge.Ox, forge.Oy, Shape(in forge), place), LevelState(in forge, Gem.Of(shown.Kind, levels[place])), shown.Level == levels[place]);
        }
    }

    public static void DrawGeometry(in ForgeFrame frame, Gem shown)
    {
        ForgeContext forge = frame.Forge;
        Span<GemKind> kinds = stackalloc GemKind[Gem.Kinds];
        int carried = CombineBag.CarriedKinds(forge.Rules, forge.Slots, kinds);
        Span<int> levels = stackalloc int[Gem.Levels];
        int held = CombineBag.CarriedLevels(forge.Rules, forge.Slots, shown.Kind, levels);
        for (int place = 0; place < carried; place++)
        {
            Icon(in frame, KindRect(forge.Ox, forge.Oy, place), KindState(in forge, kinds[place]));
        }

        for (int place = 0; place < held; place++)
        {
            Icon(in frame, LevelRect(forge.Ox, forge.Oy, Shape(in forge), place), LevelState(in forge, Gem.Of(shown.Kind, levels[place])));
        }
    }

    public static void DrawCellText(in ForgeFrame frame, Gem shown)
    {
        ForgeContext forge = frame.Forge;
        Span<GemKind> kinds = stackalloc GemKind[Gem.Kinds];
        int carried = CombineBag.CarriedKinds(forge.Rules, forge.Slots, kinds);
        Span<int> levels = stackalloc int[Gem.Levels];
        int held = CombineBag.CarriedLevels(forge.Rules, forge.Slots, shown.Kind, levels);
        for (int place = 0; place < carried; place++)
        {
            Amount(in frame, KindRect(forge.Ox, forge.Oy, place), KindState(in forge, kinds[place]));
        }

        for (int place = 0; place < held; place++)
        {
            Amount(in frame, LevelRect(forge.Ox, forge.Oy, Shape(in forge), place), LevelState(in forge, Gem.Of(shown.Kind, levels[place])));
        }
    }

    /// <summary>Gets the gem item under <paramref name="mouse"/>, for its card.</summary>
    public static bool TryHover(Vector2 mouse, in ForgeContext context, Gem shown, out uint itemId, out RectangleF anchor)
    {
        Span<GemKind> kinds = stackalloc GemKind[Gem.Kinds];
        int carried = CombineBag.CarriedKinds(context.Rules, context.Slots, kinds);
        Span<int> levels = stackalloc int[Gem.Levels];
        int held = CombineBag.CarriedLevels(context.Rules, context.Slots, shown.Kind, levels);
        for (int place = 0; place < carried; place++)
        {
            anchor = KindRect(context.Ox, context.Oy, place);
            if (anchor.Contains(mouse))
            {
                itemId = context.Rules.Gems.ItemOf(GemPlanner.Best(context.Rules, context.Slots, kinds[place]));
                return true;
            }
        }

        for (int place = 0; place < held; place++)
        {
            anchor = LevelRect(context.Ox, context.Oy, Shape(in context), place);
            if (anchor.Contains(mouse))
            {
                itemId = context.Rules.Gems.ItemOf(Gem.Of(shown.Kind, levels[place]));
                return true;
            }
        }

        itemId = 0U;
        anchor = default;
        return false;
    }

    // A kind shows its best carried level and all of it the bag holds.
    private static ItemCellState KindState(in ForgeContext forge, GemKind kind)
    {
        int owned = GemPlanner.CarriedOfKind(forge.Rules, forge.Slots, kind);
        uint itemId = forge.Rules.Gems.ItemOf(GemPlanner.Best(forge.Rules, forge.Slots, kind));
        return ItemCellState.OfStack(forge.Rules, itemId, owned);
    }

    private static ItemCellState LevelState(in ForgeContext forge, Gem gem)
    {
        uint itemId = forge.Rules.Gems.ItemOf(gem);
        int owned = GemPlanner.Carried(forge.Slots, itemId);
        return ItemCellState.OfStack(forge.Rules, itemId, owned);
    }

    private static void Cell(in ForgeFrame frame, in RectangleF cell, ItemCellState state, bool chosen) => ItemCell.Draw(
        frame.Window.SpriteBatch,
        frame.Window.Skin,
        in cell,
        state with { Hover = frame.Window.Mouse is { } mouse && cell.Contains(mouse), Chosen = chosen });

    private static void Icon(in ForgeFrame frame, in RectangleF cell, in ItemCellState state) =>
        ItemCell.DrawIcon(frame.Window.Geometry, frame.Window.Art, cell, state, frame.Window.AnimTime, frame.Sheen);

    private static void Amount(in ForgeFrame frame, in RectangleF cell, in ItemCellState state) =>
        ItemCell.DrawText(frame.Window.SpriteBatch, frame.Window.Skin, frame.Window.Fonts, cell, state);
}
