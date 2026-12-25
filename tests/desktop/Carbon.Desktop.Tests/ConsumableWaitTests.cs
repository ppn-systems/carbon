// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;
using System.Threading.Tasks;
using Carbon.Desktop.Abstractions.World;
using Carbon.Desktop.Tests.Fakes;
using Carbon.Items.Catalog;
using Carbon.Items.Containers;
using FluentAssertions;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>The client starts the wait the server will keep the moment it sends the use.</summary>
[Collection(LiveHostGroup.Name)]
public sealed class ConsumableWaitTests
{
    [Theory]
    [InlineData("mana_tonic", 1.5f)]
    [InlineData("home_recall_scroll", 1.5f)]
    [InlineData("war_horn", 1.5f)]
    [InlineData("old_treasure_map", 1.5f)]
    [InlineData("taming_bait", 1f)]
    [InlineData("scroll_whirlwind", 0.75f)]
    [InlineData("bread", 0f)]
    [InlineData("lucky_spin_ticket", 0f)] // using it does nothing
    public async Task Use_StartsTheWaitOfItsKind(string code, float seconds)
    {
        uint item = ItemRules.LoadShippedDefaults().ItemCatalog.ResolveId(code);
        LiveHero hero = await LiveHero.EnterAsync(bag => bag.SetSlot(0, new ItemSlot(item, 1))).ConfigureAwait(true);
        await using (hero.ConfigureAwait(true))
        {
            _ = hero.Client.TryTriggerPrimaryAction(hero.Client.LocalPlayerInterpolatedPosition + new Vector2(32f, 0f), out _);

            hero.Client.GetSkillCooldown(ItemUseRules.PotionWaitId).Should().Be(seconds);
        }
    }
}
