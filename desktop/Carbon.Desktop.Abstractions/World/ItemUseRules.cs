// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Desktop.Abstractions.Formatting;
using Carbon.Desktop.Abstractions.Hud;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Items.Catalog;
using Carbon.Items.Containers;
using Carbon.Items.Definitions;
using Carbon.Progression.Config;
using Carbon.Progression.Skills;

namespace Carbon.Desktop.Abstractions.World;

/// <summary>
/// Why the server would not use the held item, asked before the client sends it. The server decides every use; this only
/// puts its first unmet requirement into words, in the order the server checks them.
/// </summary>
public static class ItemUseRules
{
    /// <summary>Gets the notice that says why <paramref name="held"/> cannot be used now, or <see langword="null"/> to send it.</summary>
    public static HudNotice? Refusal(IWorldReadModel world, in ItemSlot held)
    {
        ArgumentNullException.ThrowIfNull(world);
        if (held.IsEmpty || !world.Items.Rules.Items.TryGet(held.ItemId, out ItemArchetype? item) || item.Category != ItemCategory.Consumable)
        {
            return null;
        }

        return item.UnlocksSkillId > 0 ? Scroll(world, item) : null;
    }

    private static HudNotice? Scroll(IWorldReadModel world, ItemArchetype scroll)
    {
        if (!world.Skills.Current.TryGet(scroll.UnlocksSkillId, out SkillDefinition? skill))
        {
            return null;
        }

        if (world.LocalTrainingSkillId == skill.Id)
        {
            return Warning("hud.skills.scroll_in_training");
        }

        if (!skill.IsAllowedForRace(world.LocalPlayerRaceId))
        {
            return Warning("hud.skills.scroll_wrong_race");
        }

        byte rank = world.GetSkillRank(skill.Id);
        if (rank >= skill.MaxRank)
        {
            return Warning("hud.skills.scroll_max_rank");
        }

        ProgressionConfig? config = world.Progression.Current;
        if (world.IsLocalPlayerCreative || config is null ||
            !config.SkillTraining.TryGetScaled((byte)(rank + 1), skill.TrainingTier, out ulong power, out _, out _, out _, out int cost))
        {
            return null;
        }

        if (world.LocalPlayerPower < power)
        {
            return HudNotice.Warning(GameText.Format("hud.skills.scroll_need_power", new TextArg("power", PowerNumberFormatter.FormatExact(power))));
        }

        int held = 0;
        for (int i = 0; i < PlayerInventoryLayout.BagLimit; i++)
        {
            ItemSlot slot = world.GetInventorySlot(i);
            if (!slot.IsEmpty && slot.ItemId == scroll.Id)
            {
                held += slot.Quantity;
            }
        }

        return held < cost
            ? HudNotice.Warning(GameText.Format("hud.skills.scroll_need_count", new TextArg("count", cost), new TextArg("held", held)))
            : null;
    }

    private static HudNotice Warning(string key) => HudNotice.Warning(GameText.Get(key));
}
