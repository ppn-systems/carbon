// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Abstractions.World;
using Carbon.Desktop.Hud.ItemCells;
using Carbon.Desktop.Hud.Windows;
using Carbon.Desktop.Ui.Controls;
using Carbon.Desktop.Ui.Skin;
using Carbon.Graphics.Fonts.Rendering;
using Carbon.Graphics.Batching.Common;
using Carbon.Progression.Quests;
using Carbon.Items.Definitions;
using Carbon.Items.Containers;

namespace Carbon.Desktop.Hud.Quests;

/// <summary>The reward of the letter: the items as cells with their card, then the money and the experience in words.</summary>
internal sealed class QuestReward
{
    private readonly CachedLabel<(long Xp, int Version)> _xp = new();
    private readonly ItemCardPopup _card = new(showValue: true, comparesHeld: true);

    public static RectangleF CellRect(in RectangleF line, int index) =>
        new(line.X + (index * (ItemCell.Medium + ItemCell.Gap)), line.Y, ItemCell.Medium, ItemCell.Medium);

    public static void DrawSkin(in HudWindowFrame f, QuestDefinition quest, in RectangleF line)
    {
        for (int i = 0; i < quest.Items.Count; i++)
        {
            RectangleF cell = CellRect(in line, i);
            ItemCell.Draw(f.SpriteBatch, f.Skin, in cell, State(f.World, quest.Items[i], Hovered(in cell, f.Mouse)));
        }
    }

    public static void DrawGeometry(in HudWindowFrame f, QuestDefinition quest, in RectangleF line)
    {
        for (int i = 0; i < quest.Items.Count; i++)
        {
            RectangleF cell = CellRect(in line, i);
            ItemCell.DrawIcon(f.Geometry, f.Art, in cell, State(f.World, quest.Items[i], hover: false), f.AnimTime, f.Quality);
        }
    }

    public void DrawText(in HudWindowFrame f, QuestDefinition quest, in RectangleF line)
    {
        for (int i = 0; i < quest.Items.Count; i++)
        {
            RectangleF cell = CellRect(in line, i);
            ItemCell.DrawText(f.SpriteBatch, f.Skin, f.Fonts, in cell, State(f.World, quest.Items[i], hover: false));
        }

        float x = quest.Items.Count == 0 ? line.X : CellRect(in line, quest.Items.Count - 1).Right + UiMetrics.Space3;
        float middle = line.Y + (line.Height * 0.5f);
        if (quest.Gold > 0L)
        {
            float at = quest.Xp > 0L ? middle - 10f : middle;
            MoneyText.DrawSign(f.SpriteBatch, f.Skin, new Vector2(x, at), diamond: false);
            MoneyText.DrawText(f.SpriteBatch, f.Skin, f.Font, quest.Gold, new Vector2(x, at), diamond: false);
        }

        if (quest.Xp > 0L)
        {
            string xp = _xp.Get((quest.Xp, GameText.Current.Version), static k => GameText.Format("quest.reward_xp", new TextArg("xp", k.Xp)));
            float at = quest.Gold > 0L ? middle + 2f : middle - (f.Font.LineHeight * UiMetrics.BodyScale * 0.5f);
            f.SpriteBatch.DrawOutlinedString(f.Font, xp, new Vector2(x, MathF.Floor(at)), UiPalette.TextWarm, UiPalette.TextOutline, 1, UiMetrics.BodyScale);
        }
    }

    /// <summary>The card of the item under the pointer.</summary>
    public void DrawCard(in HudWindowFrame f, QuestDefinition quest, in RectangleF line)
    {
        for (int i = 0; i < quest.Items.Count; i++)
        {
            RectangleF cell = CellRect(in line, i);
            if (Hovered(in cell, f.Mouse) && TryResolve(f.World, quest.Items[i], out uint id))
            {
                ItemSlot slot = new(id, quest.Items[i].Count);
                _card.Render(in f, in slot, in cell);
                return;
            }
        }

        _card.Hide();
    }

    private static bool Hovered(in RectangleF cell, Vector2? mouse) => mouse is { } point && cell.Contains(point);

    private static bool TryResolve(IWorldReadModel world, QuestRewardItem item, out uint id)
    {
        // The item names and art come from the world's catalog, which arrives with the config.
        bool known = world.Items.Rules.ItemCatalog.TryGetByCode(item.Item, out ItemCatalogEntry? entry);
        id = known ? entry!.Id : 0U;
        return known;
    }

    private static ItemCellState State(IWorldReadModel world, QuestRewardItem item, bool hover) =>
        TryResolve(world, item, out uint id)
            ? ItemCellState.OfStack(world.Items.Rules, id, item.Count) with { Hover = hover }
            : new ItemCellState { Empty = true };
}
