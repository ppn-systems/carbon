// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;
using Carbon.Desktop.Abstractions.Configuration.Settings;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Abstractions.World.Ports;
using Carbon.Desktop.Hud.Activities.Bounties.Rendering;
using Carbon.Desktop.Hud.ItemCells;
using Carbon.Desktop.Rendering.World.Actors.Badges;
using Carbon.Desktop.Ui.Skin;
using Carbon.Desktop.VectorArt;
using Carbon.Desktop.VectorArt.Interface;
using Carbon.Graphics.Batching.ArtPixels;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;
using Carbon.Items.Catalog;
using Carbon.Items.Definitions;
using Carbon.Items.LuckyWheel;

namespace Carbon.Desktop.Hud.Economy.LuckyWheel;

/// <summary>What a wedge gives: its rarity, its name, and the cell and icon it is shown with.</summary>
internal static class LuckyWheelPrize
{
    /// <summary>An item has the rarity of the item; only gold and diamonds take the wedge's.</summary>
    public static ItemRarity Rarity(ItemRules rules, LuckyWheelWedge wedge) =>
        wedge.RewardKind == LuckyWheelRewardKind.Item ? ItemRarities.Of(rules, wedge.ItemId) : wedge.Rarity;

    public static string Name(IWorldInventoryView world, LuckyWheelWedge wedge) => wedge.RewardKind switch
    {
        LuckyWheelRewardKind.Gold => GameText.Get("lucky_wheel.reward_gold"),
        LuckyWheelRewardKind.Diamond => GameText.Get("lucky_wheel.reward_diamonds"),
        LuckyWheelRewardKind.Item or _ => world.Items.GetDisplayName(wedge.ItemId),
    };

    public static ItemCellState Cell(ItemRules rules, LuckyWheelWedge wedge)
    {
        if (wedge.RewardKind == LuckyWheelRewardKind.Item)
        {
            return ItemCellState.OfStack(rules, wedge.ItemId, wedge.Amount);
        }

        ItemRarity rarity = wedge.Rarity;
        return new ItemCellState { Amount = wedge.Amount, Rarity = rarity == ItemRarity.Common ? default : ItemRarityColors.GetBorder(rarity) };
    }

    /// <summary>Draws the icon of <paramref name="wedge"/> in <paramref name="cell"/>, whose state is <paramref name="state"/>.</summary>
    public static void DrawIcon(
        GeometryBatch batch, IVectorArtLibrary? art, in RectangleF cell, in ItemCellState state, LuckyWheelWedge wedge, float time, GraphicsQuality quality)
    {
        if (wedge.RewardKind == LuckyWheelRewardKind.Item)
        {
            ItemCell.DrawIcon(batch, art, in cell, in state, time, quality);
            return;
        }

        using ArtPixelScope scope = InterfaceArt.Scope(batch);
        Vector2 center = batch.SnapToArtPixel(ItemCell.IconCenter(in cell));
        float side = ItemCell.IconSide(cell.Width);
        if (wedge.RewardKind == LuckyWheelRewardKind.Gold)
        {
            BountyTierPalette.DrawGoldCoin(batch, center, side * 0.36f, dimmed: false);
            return;
        }

        BountyTierPalette.DrawDiamondPip(batch, center, side * 0.4f, UiPalette.DiamondText);
        BountyTierPalette.DrawDiamondPip(batch, center, side * 0.18f, UiPalette.TextPrimary);
    }
}
