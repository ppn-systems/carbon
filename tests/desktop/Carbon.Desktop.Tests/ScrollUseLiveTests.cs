// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;
using System.Numerics;
using System.Threading.Tasks;
using Carbon.Contracts.Common.Worlds;
using Carbon.Desktop.Abstractions.World;
using Carbon.Desktop.Abstractions.World.Ports;
using Carbon.Desktop.Tests.Fakes;
using Carbon.Items.Catalog;
using Carbon.Items.Containers;
using FluentAssertions;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>Every skill scroll of the game, used through the client and answered by the server's own rule.</summary>
[Collection(LiveHostGroup.Name)]
public sealed class ScrollUseLiveTests
{
    private const int Hotbar = 9;

    private static readonly string[] s_scrolls =
    [
        "scroll_whirlwind", "scroll_arcane_nova", "scroll_vital_surge", "scroll_earthshatter", "scroll_shadow_dash",
        "scroll_venom_volley", "scroll_flame_burst", "scroll_thunderstrike", "scroll_iron_aegis", "scroll_unarmed_mastery",
        "scroll_blade_mastery", "scroll_arcane_focus", "scroll_bow_mastery", "scroll_axe_mastery", "scroll_pickaxe_mastery",
    ];

    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public async Task Scroll_OfEverySkill_TeachesItsFirstRank(bool town, bool creative)
    {
        ItemRules rules = ItemRules.LoadShippedDefaults();
        LiveHero hero = await LiveHero.EnterAsync(
            bag =>
            {
                for (int i = 0; i < s_scrolls.Length; i++)
                {
                    bag.SetSlot((ushort)i, new ItemSlot(rules.ItemCatalog.ResolveId(s_scrolls[i]), 1));
                }
            },
            power: 1_000_000_000UL,
            town: town,
            creative: creative).ConfigureAwait(true);
        await using (hero.ConfigureAwait(true))
        {
            hero.Client.WorldKind.Should().Be(town ? WorldKind.TownHub : WorldKind.Overworld);
            ((IWorldReadModel)hero.Client).IsLocalPlayerCreative.Should().Be(creative);
            List<string> unlearned = [];
            for (int i = 0; i < s_scrolls.Length; i++)
            {
                if (!await UseAsync(hero, i, rules.ItemCatalog.ResolveId(s_scrolls[i])).ConfigureAwait(true))
                {
                    unlearned.Add(s_scrolls[i]);
                }
            }

            unlearned.Should().BeEmpty();
        }
    }

    private static async Task<bool> UseAsync(LiveHero hero, int index, uint itemId)
    {
        byte slot = (byte)(index % Hotbar);
        if (index >= Hotbar)
        {
            _ = hero.Client.Bag.TryMoveInventorySlot((ushort)index, slot);
        }

        hero.Client.Bag.SelectHotbarSlot(slot);
        (await hero.StepUntilAsync(() => hero.Client.GetInventorySlot(slot).ItemId == itemId &&
                hero.Client.Waits.Cooldown(ItemUseRules.PotionWaitId) <= 0f && !hero.Client.Pose.Action.IsActive)
            .ConfigureAwait(true)).Should().BeTrue("the hand is free for slot {0}", index);

        // The server starts its wait a tick or two after the client does.
        await hero.StepAsync(5).ConfigureAwait(true);
        ushort skill = hero.Client.Items.Rules.Items.GetRequired(itemId).UnlocksSkillId;
        ItemSlot held = hero.Client.GetInventorySlot(slot);
        ItemUseRules.Refusal(hero.Client, hero.Client, hero.Client, in held).Should().BeNull();

        _ = hero.Client.TryTriggerPrimaryAction(hero.Client.LocalPlayerInterpolatedPosition + new Vector2(32f, 0f));

        return await hero.StepUntilAsync(() => hero.Client.Growth.GetSkillRank(skill) == 1).ConfigureAwait(true);
    }
}
