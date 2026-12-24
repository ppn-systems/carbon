// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;
using System.Threading.Tasks;
using Carbon.Desktop.Tests.Fakes;
using Carbon.Items.Containers;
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
}
