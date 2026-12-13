// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Application.World.Players;
using Carbon.Contracts.Common;
using Carbon.Contracts.Items;
using Carbon.Items.Catalog;
using Carbon.Items.Definitions;

namespace Carbon.Application.World.Codex;

/// <summary>
/// Pure domain validation policy for Cosmetic Wardrobe armor overrides and Codex titles (ADR-079).
/// </summary>
internal static class CodexWardrobePolicy
{
    /// <summary>Validates whether <paramref name="player"/> may equip or hide <paramref name="targetId"/> in <paramref name="slotIndex"/>.</summary>
    public static OpStatus ValidateCosmeticEquip(PlayerState player, byte slotIndex, ushort targetId, ItemCatalog items)
    {
        if (slotIndex >= CosmeticSlotIds.SlotCount)
        {
            return OpStatus.Invalid;
        }

        if (targetId == CosmeticSlotIds.None || targetId == CosmeticSlotIds.Hidden)
        {
            return OpStatus.Ok;
        }

        EquipmentSlotKind expectedSlot = slotIndex switch
        {
            CosmeticSlotIds.HeadSlotIndex => EquipmentSlotKind.Head,
            CosmeticSlotIds.ChestSlotIndex => EquipmentSlotKind.Chest,
            CosmeticSlotIds.LegsSlotIndex => EquipmentSlotKind.Legs,
            CosmeticSlotIds.FeetSlotIndex => EquipmentSlotKind.Feet,
            _ => EquipmentSlotKind.None,
        };

        if (!items.TryGet(targetId, out ItemCatalogEntry? item) ||
            item is null ||
            item.EquipSlot != expectedSlot)
        {
            return OpStatus.Invalid;
        }

        return player.IsCreative || player.Codex.HasDiscoveredItem(targetId)
            ? OpStatus.Ok
            : OpStatus.Forbidden;
    }

    /// <summary>Validates whether <paramref name="player"/> may equip <paramref name="titleId"/>.</summary>
    public static OpStatus ValidateTitleEquip(PlayerState player, ushort titleId)
    {
        if (titleId == 0)
        {
            return OpStatus.Ok;
        }

        if (titleId > CodexTitleEvaluator.TitleCount)
        {
            return OpStatus.Invalid;
        }

        return player.IsCreative || player.Codex.HasUnlockedTitle(titleId)
            ? OpStatus.Ok
            : OpStatus.Forbidden;
    }
}
