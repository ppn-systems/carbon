// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;
using System.Threading.Tasks;
using Carbon.Desktop.Abstractions.World;
using Carbon.Desktop.Tests.Fakes;
using Carbon.Items.Catalog;
using Carbon.Items.Containers;
using Carbon.Items.Definitions;
using FluentAssertions;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>A consumable used through the client, answered by the server's own rule.</summary>
[Collection(LiveHostGroup.Name)]
public sealed class ConsumableUseLiveTests
{
    private const uint WhirlwindScroll = 222U;
    private const ushort Whirlwind = 1;

    [Fact]
    public async Task Scroll_OfALearnedSkill_RaisesItByOneRank()
    {
        LiveHero hero = await LiveHero.EnterAsync(
            bag => bag.SetSlot(0, new ItemSlot(WhirlwindScroll, 10)),
            progression => progression.SetSkillRank(Whirlwind, 1),
            power: 1_000_000_000UL).ConfigureAwait(true);
        await using (hero.ConfigureAwait(true))
        {
            hero.Client.GetSkillRank(Whirlwind).Should().Be(1);

            _ = hero.Client.TryTriggerPrimaryAction(hero.Client.LocalPlayerInterpolatedPosition + new Vector2(32f, 0f), out _);

            (await hero.StepAsync(60, () => hero.Client.GetSkillRank(Whirlwind) == 2).ConfigureAwait(true))
                .Should().BeTrue("the server raises a learned skill (ADR-080)");
        }
    }

    [Fact]
    public async Task Potion_DuringItsCooldown_IsNeitherPlayedNorSent()
    {
        LiveHero hero = await LiveHero.EnterAsync(bag => bag.SetSlot(0, new ItemSlot(Id("mana_tonic"), 5))).ConfigureAwait(true);
        await using (hero.ConfigureAwait(true))
        {
            Vector2 aim = hero.Client.LocalPlayerInterpolatedPosition + new Vector2(32f, 0f);
            _ = hero.Client.TryTriggerPrimaryAction(aim, out _);
            hero.Client.GetSkillCooldown(ItemUseRules.PotionCooldownId).Should().Be(ConsumableCooldown.PotionSeconds);
            (await hero.StepAsync(25, () => !hero.Client.CurrentAction.IsActive).ConfigureAwait(true)).Should().BeTrue();

            _ = hero.Client.TryTriggerPrimaryAction(aim, out _);

            hero.Client.CurrentAction.IsActive.Should().BeFalse("the click is within the cooldown");
            hero.Client.GetSkillCooldown(ItemUseRules.PotionCooldownId).Should().BeInRange(0.01f, 1.4f, "a stats push keeps the count and the click does not restart it");
        }
    }

    private static uint Id(string code) => ItemRules.LoadShippedDefaults().ItemCatalog.ResolveId(code);
}

