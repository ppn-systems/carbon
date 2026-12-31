// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Abstractions.World.Activities;
using Carbon.Desktop.Abstractions.World.Ports;
using Carbon.Desktop.Hud.ItemCells;
using Carbon.Desktop.Hud.ItemCells.Cards;
using Carbon.Desktop.Ui.Skin;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;
using Carbon.Graphics.Batching.Sprites;
using Carbon.Items.Containers;
using Carbon.Items.Definitions;

namespace Carbon.Desktop.Hud.Codex.Compendium;

/// <summary>
/// The chosen item of the compendium, drawn as the item card draws it. Where it is found stands beside the card as rows,
/// and an item never found shows nothing but that.
/// </summary>
internal sealed class CodexItemDetail
{
    private readonly ItemCard _card = new(comparesHeld: true, namesSources: false);
    private readonly ItemCardLayout _layout = new();
    private uint _record;
    private string _recordText = string.Empty;

    public ItemCardContent Content => _card.Content;

    /// <summary>A new, whole piece of <paramref name="itemId"/>, as the codex tells of it.</summary>
    public static ItemSlot Sample(IWorldInventoryView inventory, uint itemId)
    {
        float durability = inventory.Items.Rules.Items.TryGet(itemId, out ItemArchetype? def) && def is not null ? def.MaxDurability : 0f;
        return new ItemSlot(itemId, 1, Durability: durability);
    }

    public void Prepare(IWorldCombatView combat, IWorldInventoryView inventory, ICodexSession codex, uint itemId)
    {
        if (!CodexDiscovery.Item(combat, codex, itemId))
        {
            _record = 0U;
            _recordText = string.Empty;
            if (!_card.Content.IsEmpty)
            {
                _card.Content.Clear();
            }

            return;
        }

        Span<ItemSlot> carried = stackalloc ItemSlot[PlayerInventoryLayout.TotalCapacity];
        inventory.CopyInventorySlots(carried);
        ItemSlot sample = Sample(inventory, itemId);
        _card.Fill(inventory.Items, inventory.Foods, in sample, -1, carried, heldSlot: -1, skills: combat.Skills.Current);
        uint record = codex.View.GetFishRecord((ushort)itemId);
        if (record != _record)
        {
            _record = record;
            _recordText = record > 0U ? GameText.Format("codex.heaviest", new TextArg("weight", FishWords.Weight(record))) : string.Empty;
        }
    }

    public void DrawSkin(SpriteBatch spriteBatch, NineSliceUiSkin skin, in CodexFrame frame)
    {
        if (_card.Content.IsEmpty)
        {
            RectangleF unknown = UnknownRect(frame);
            ItemCell.Draw(spriteBatch, skin, in unknown, new ItemCellState { Empty = true });
            return;
        }

        ItemCardPainter.Draw(spriteBatch, skin, _card.Content, _layout, this.Box(frame));
    }

    public void DrawGeometry(GeometryBatch batch, in CodexFrame frame)
    {
        if (!_card.Content.IsEmpty)
        {
            RectangleF box = this.Box(frame);
            ItemCardPainter.DrawIcon(batch, frame.Art, _card.Content, in box, frame.Time, frame.Quality);
        }
    }

    public void DrawText(SpriteBatch spriteBatch, in CodexFrame frame)
    {
        if (_card.Content.IsEmpty)
        {
            RectangleF cell = UnknownRect(frame);
            UiText.DrawCenteredTruncatedText(spriteBatch, frame.Font, "?", in cell, cell.Width, UiPalette.TextMuted, UiPalette.TextOutline, UiMetrics.TitleScale);
            RectangleF name = new(frame.Layout.RightPane.X, cell.Bottom + UiMetrics.Space2, frame.Layout.RightPane.Width, 24f);
            UiText.DrawCenteredTruncatedText(
                spriteBatch, frame.Font, GameText.Get("codex.unknown_entry"), in name, name.Width, UiPalette.TextMuted, UiPalette.TextOutline, UiMetrics.BodyScale);
            return;
        }

        RectangleF box = this.Box(frame);
        ItemCardPainter.DrawText(spriteBatch, frame.Fonts, _card.Content, _layout, box);
        if (_recordText.Length > 0)
        {
            RectangleF line = new(box.X, box.Bottom + UiMetrics.Space2, box.Width, 20f);
            UiText.DrawCenteredTruncatedText(
                spriteBatch, frame.Font, _recordText, in line, line.Width, UiPalette.GoldText, UiPalette.TextOutline, UiMetrics.BodyScale);
        }
    }

    private static RectangleF UnknownRect(in CodexFrame frame)
    {
        RectangleF pane = frame.Layout.RightPane;
        return new RectangleF(pane.X + MathF.Floor((pane.Width - ItemCell.Large) * 0.5f), pane.Y + MathF.Floor(pane.Height * 0.3f), ItemCell.Large, ItemCell.Large);
    }

    private RectangleF Box(in CodexFrame frame)
    {
        _layout.Measure(_card.Content, frame.Fonts);
        RectangleF area = new CodexCompendiumLayout(frame.Layout).CardArea;
        return new RectangleF(area.X, area.Y, ItemCardLayout.Width, _layout.Height);
    }
}
