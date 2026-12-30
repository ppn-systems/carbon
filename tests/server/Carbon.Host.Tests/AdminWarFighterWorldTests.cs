// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Threading.Tasks;
using Carbon.Abstractions.World.Admin;
using Carbon.Application.World.War.Arena;
using Carbon.Contracts.Common;
using Carbon.Survival.Components;
using FluentAssertions;
using Xunit;
using F = Carbon.Host.Tests.GuildWarFixture;

namespace Carbon.Host.Tests;

/// <summary>What an operator may do to a fighter of a guild war (ADR-097 D5).</summary>
public sealed class AdminWarFighterWorldTests
{
    [Theory]
    [InlineData(WorldAdminActionKind.HealPlayer)]
    [InlineData(WorldAdminActionKind.FeedPlayer)]
    [InlineData(WorldAdminActionKind.ApplyStatusEffect)]
    [InlineData(WorldAdminActionKind.ClearStatusEffects)]
    [InlineData(WorldAdminActionKind.ToggleGodMode)]
    [InlineData(WorldAdminActionKind.SetGameMode)]
    public async Task AnActThatWouldOnlyTakeTheFighterOut_IsRefused(WorldAdminActionKind kind)
    {
        using F f = await F.CreateAsync().ConfigureAwait(true);
        ulong fighter = await FighterAsync(f).ConfigureAwait(true);
        float health = f.Health(fighter).Current;
        float food = Food(f, fighter);

        WorldAdminOutcome outcome = await ActAsync(f, kind, fighter).ConfigureAwait(true);

        outcome.Status.Should().Be(OpStatus.Conflict);
        f.Player(fighter).Bout.Should().BeOfType<WarFighter>();
        f.Health(fighter).Current.Should().Be(health);
        Food(f, fighter).Should().BeApproximately(food, 0.1f);
        f.Player(fighter).IsGodMode.Should().BeFalse();
        f.Player(fighter).IsCreative.Should().BeFalse();
    }

    [Fact]
    public async Task RevokingAPrivilege_IsRefusedToNobody_AndLeavesTheFighterInTheWar()
    {
        using F f = await F.CreateAsync().ConfigureAwait(true);
        ulong fighter = await FighterAsync(f).ConfigureAwait(true);
        f.Player(fighter).IsGodMode = true;

        WorldAdminOutcome outcome = await ActAsync(f, WorldAdminActionKind.RevokePrivileges, fighter).ConfigureAwait(true);

        outcome.Status.Should().Be(OpStatus.Ok);
        f.Player(fighter).IsGodMode.Should().BeFalse();
        f.Player(fighter).Bout.Should().BeOfType<WarFighter>();
    }

    [Theory]
    [InlineData("")]
    [InlineData("@a[name=BBB0]")]
    public async Task AKill_IsNotRefused_ButTheDeathOfAWarFighterIsAFallInTheWar(string selector)
    {
        using F f = await F.CreateAsync().ConfigureAwait(true);
        ulong fighter = await FighterAsync(f).ConfigureAwait(true);
        f.Player(fighter).IsGodMode = true;

        WorldAdminOutcome outcome = await ActAsync(f, WorldAdminActionKind.KillTarget, fighter, selector).ConfigureAwait(true);

        outcome.Status.Should().Be(OpStatus.Ok);
        f.Player(fighter).IsDead.Should().BeFalse("nobody dies on the battlefield");
        f.Player(fighter).Bout!.IsFighting.Should().BeFalse("the fighter is down");
        f.Player(fighter).IsGodMode.Should().BeFalse();
    }

    private static async Task<ulong> FighterAsync(F f)
    {
        ulong[] a = await f.GuildAsync("AAA", 3).ConfigureAwait(true);
        ulong[] b = await f.GuildAsync("BBB", 3).ConfigureAwait(true);
        await f.StartWarAsync(a, b).ConfigureAwait(true);
        return b[0];
    }

    private static float Food(F f, ulong fighter) =>
        f.Field.Simulation.Entities.GetComponent<NeedsComponent>(f.Player(fighter).Entity).Food;

    private static async Task<WorldAdminOutcome> ActAsync(F f, WorldAdminActionKind kind, ulong fighter, string? selector = null)
    {
        string text = kind == WorldAdminActionKind.ApplyStatusEffect ? "bleeding" : selector ?? string.Empty;
        Task<WorldAdminOutcome> pending = f.Field.Features.Admin.SubmitAdminActionAsync(
            new WorldAdminRequest(kind, 0UL, string.IsNullOrEmpty(selector) ? fighter : 0UL, text, IntArg0: 1L)).AsTask();
        f.Step(1);
        return await pending.ConfigureAwait(true);
    }
}
