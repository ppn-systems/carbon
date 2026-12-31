// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.Hud.ItemCells.Cards;
using Carbon.Desktop.Abstractions.World.Ports;
using System;
using System.Numerics;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Hud.Common;
using Carbon.Desktop.Hud.Common.Frames;
using Carbon.Desktop.Hud.ItemCells;
using Carbon.Desktop.Ui.Controls.Text;
using Carbon.Desktop.Ui.Skin;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Fonts.Rendering;
using Carbon.Items.Definitions;
using Carbon.Progression.Quests;

namespace Carbon.Desktop.Hud.Activities.Quests.Presentation;

/// <summary>The reward of the letter: the items as cells with their card, then the money and the experience in words.</summary>
internal sealed class QuestReward
{
    private readonly IWorldInventoryView _inventory;

    internal QuestReward(IWorldInventoryView inventory, ItemCardFactory cards)
    {
        _inventory = inventory;
        this.Cells = new RewardCells(inventory, cards);
    }

    private readonly CachedLabel<(long Xp, int Version)> _xp = new();

    public RewardCells Cells { get; }

    /// <summary>Puts the quest's items into the cells; call before any drawing.</summary>
    public void Fill(QuestDefinition quest, in RectangleF line)
    {
        this.Cells.Begin(in line, ItemCellSize.Large);
        for (int i = 0; i < quest.Items.Count; i++)
        {
            // The item names and art come from the world's catalog, which arrives with the config.
            if (_inventory.Items.Rules.ItemCatalog.TryGetByCode(quest.Items[i].Item, out ItemCatalogEntry? entry))
            {
                this.Cells.Add(entry.Id, quest.Items[i].Count);
            }
        }
    }

    /// <summary>The cells and the money's sign, all from the skin's atlas, so the text pass switches no texture for them.</summary>
    public void DrawSkin(in HudWindowFrame f, QuestDefinition quest, in RectangleF line)
    {
        this.Cells.DrawSkin(in f);
        if (quest.Gold > 0L)
        {
            MoneyText.DrawSign(f.SpriteBatch, f.Skin, this.MoneyAt(quest, in line), diamond: false);
        }
    }

    /// <summary>The money and the experience in words; the cells' counts are drawn last, from their own font.</summary>
    public void DrawText(in HudWindowFrame f, QuestDefinition quest, in RectangleF line)
    {
        float middle = line.Y + (line.Height * 0.5f);
        if (quest.Gold > 0L)
        {
            MoneyText.DrawText(f.SpriteBatch, f.Skin, f.Font, quest.Gold, this.MoneyAt(quest, in line), diamond: false);
        }

        if (quest.Xp > 0L)
        {
            string xp = _xp.Get((quest.Xp, GameText.Current.Version), static k => GameText.Format("quest.reward_xp", new TextArg("xp", k.Xp)));
            float at = quest.Gold > 0L ? middle + 2f : middle - (f.Font.LineHeight * UiMetrics.BodyScale * 0.5f);
            f.SpriteBatch.DrawOutlinedString(f.Font, xp, new Vector2(this.Beside(in line), MathF.Floor(at)), UiPalette.TextWarm, UiPalette.TextOutline, UiMetrics.BodyScale);
        }
    }

    private float Beside(in RectangleF line) => this.Cells.Count == 0 ? line.X : this.Cells.End + UiMetrics.Space3;

    private Vector2 MoneyAt(QuestDefinition quest, in RectangleF line)
    {
        float middle = line.Y + (line.Height * 0.5f);
        return new Vector2(this.Beside(in line), quest.Xp > 0L ? middle - 10f : middle);
    }
}
