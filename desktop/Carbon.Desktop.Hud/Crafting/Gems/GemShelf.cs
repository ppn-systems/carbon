// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;
using Carbon.Desktop.Hud.Common;
using Carbon.Desktop.Hud.Crafting.Forge;
using Carbon.Desktop.Hud.ItemCells;
using Carbon.Graphics.Batching.Common;
using Carbon.Items.Containers;
using static Carbon.Desktop.Hud.Crafting.Gems.SocketLayout;

namespace Carbon.Desktop.Hud.Crafting.Gems;

/// <summary>
/// The gems one picks from on the gem tab (ADR-198): the twelve kinds with how many of each the bag holds, lit when it
/// holds any, and under them the three levels of the shown kind.
/// </summary>
internal static class GemShelf
{
    /// <summary>Gets the gem under <paramref name="mouse"/>: a kind gives its best carried level, a level itself.</summary>
    public static bool TryPick(Vector2 mouse, in ForgeContext context, Gem shown, out Gem picked)
    {
        for (int kind = 0; kind < Gem.Kinds; kind++)
        {
            if (KindRect(context.Ox, context.Oy, (GemKind)kind).Contains(mouse))
            {
                picked = GemPlanner.Best(context.Rules, context.Slots, (GemKind)kind);
                return true;
            }
        }

        for (int level = 1; level <= Gem.Levels; level++)
        {
            if (LevelRect(context.Ox, context.Oy, level).Contains(mouse))
            {
                picked = Gem.Of(shown.Kind, level);
                return true;
            }
        }

        picked = default;
        return false;
    }

    public static void CollectFocus(HudFocusTargets targets, in ForgeContext context)
    {
        for (int kind = 0; kind < Gem.Kinds; kind++)
        {
            targets.Add(KindRect(context.Ox, context.Oy, (GemKind)kind));
        }

        for (int level = 1; level <= Gem.Levels; level++)
        {
            targets.Add(LevelRect(context.Ox, context.Oy, level));
        }
    }

    /// <summary>Draws the cells, the ring on the shown kind and on its shown level: what is ringed is what is set.</summary>
    public static void DrawSkin(in ForgeFrame frame, Gem shown)
    {
        ForgeContext forge = frame.Forge;
        for (int kind = 0; kind < Gem.Kinds; kind++)
        {
            Cell(in frame, KindRect(forge.Ox, forge.Oy, (GemKind)kind), KindState(in forge, (GemKind)kind), (GemKind)kind == shown.Kind);
        }

        for (int level = 1; level <= Gem.Levels; level++)
        {
            Cell(in frame, LevelRect(forge.Ox, forge.Oy, level), LevelState(in forge, Gem.Of(shown.Kind, level)), shown.Level == level);
        }
    }

    public static void DrawGeometry(in ForgeFrame frame, Gem shown)
    {
        ForgeContext forge = frame.Forge;
        for (int kind = 0; kind < Gem.Kinds; kind++)
        {
            Icon(in frame, KindRect(forge.Ox, forge.Oy, (GemKind)kind), KindState(in forge, (GemKind)kind));
        }

        for (int level = 1; level <= Gem.Levels; level++)
        {
            Icon(in frame, LevelRect(forge.Ox, forge.Oy, level), LevelState(in forge, Gem.Of(shown.Kind, level)));
        }
    }

    public static void DrawCellText(in ForgeFrame frame, Gem shown)
    {
        ForgeContext forge = frame.Forge;
        for (int kind = 0; kind < Gem.Kinds; kind++)
        {
            Amount(in frame, KindRect(forge.Ox, forge.Oy, (GemKind)kind), KindState(in forge, (GemKind)kind));
        }

        for (int level = 1; level <= Gem.Levels; level++)
        {
            Amount(in frame, LevelRect(forge.Ox, forge.Oy, level), LevelState(in forge, Gem.Of(shown.Kind, level)));
        }
    }

    /// <summary>Gets the gem item under <paramref name="mouse"/>, for its card.</summary>
    public static bool TryHover(Vector2 mouse, in ForgeContext context, Gem shown, out uint itemId, out RectangleF anchor)
    {
        for (int kind = 0; kind < Gem.Kinds; kind++)
        {
            anchor = KindRect(context.Ox, context.Oy, (GemKind)kind);
            if (anchor.Contains(mouse))
            {
                itemId = context.Rules.Gems.ItemOf(GemPlanner.Best(context.Rules, context.Slots, (GemKind)kind));
                return true;
            }
        }

        for (int level = 1; level <= Gem.Levels; level++)
        {
            anchor = LevelRect(context.Ox, context.Oy, level);
            if (anchor.Contains(mouse))
            {
                itemId = context.Rules.Gems.ItemOf(Gem.Of(shown.Kind, level));
                return true;
            }
        }

        itemId = 0U;
        anchor = default;
        return false;
    }

    // A kind shows its best carried level (level I when none) and all of it the bag holds.
    private static ItemCellState KindState(in ForgeContext forge, GemKind kind)
    {
        int owned = GemPlanner.CarriedOfKind(forge.Rules, forge.Slots, kind);
        uint itemId = forge.Rules.Gems.ItemOf(GemPlanner.Best(forge.Rules, forge.Slots, kind));
        return ItemCellState.OfStack(forge.Rules, itemId, owned) with { Refused = owned == 0 };
    }

    private static ItemCellState LevelState(in ForgeContext forge, Gem gem)
    {
        uint itemId = forge.Rules.Gems.ItemOf(gem);
        int owned = GemPlanner.Carried(forge.Slots, itemId);
        return ItemCellState.OfStack(forge.Rules, itemId, owned) with { Refused = owned == 0 };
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
