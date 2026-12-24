// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;
using System.Threading.Tasks;
using Carbon.Combat;
using Carbon.Combat.War;
using Carbon.Maps.War;
using FluentAssertions;
using Xunit;
using F = Carbon.Host.Tests.GuildWarFixture;

namespace Carbon.Host.Tests;

/// <summary>ADR-124 in a guild war: a fighter who stands up is safe for a moment, and takes no flag from behind it.</summary>
public sealed class FairFightWarTests
{
    [Fact]
    public async Task Fighter_WhoStandsUp_CannotBeHitForFourSeconds_ThenCan()
    {
        using F f = await F.CreateAsync().ConfigureAwait(true);
        (ulong[] a, ulong[] b) = await StartWithOneDownedAsync(f).ConfigureAwait(true);
        Vector2 spot = F.Centre(WarfieldLayout.GetCampTile(f.Last(a[0]).Arena, 1));
        float full = f.Health(b[0]).Max;

        Swing(f, a[0], b[0], spot, (FairFightRules.WarProtectionSeconds * F.TickRate) - 2);
        f.Health(b[0]).Current.Should().Be(full, "the protection holds off the other side");

        Swing(f, a[0], b[0], spot, 2 * F.TickRate);
        f.Health(b[0]).Current.Should().BeLessThan(full, "the protection has run out");
    }

    [Fact]
    public async Task Fighters_AreProtectedWhenTheWarBegins()
    {
        using F f = await F.CreateAsync().ConfigureAwait(true);
        ulong[] a = await f.GuildAsync("AAA", 3).ConfigureAwait(true);
        ulong[] b = await f.GuildAsync("BBB", 3).ConfigureAwait(true);
        await f.StartWarAsync(a, b).ConfigureAwait(true);
        f.Down(b[0]);
        f.Step((GuildWarRules.RespawnSeconds * F.TickRate) + 1);

        f.Player(b[0]).IsProtected(f.Field.CurrentTick).Should().BeTrue("they stood up");
        f.Player(a[0]).IsProtected(f.Field.CurrentTick).Should().BeFalse("the start's four seconds are over");
    }

    [Fact]
    public async Task QuitInCombat_InAWar_LeavesAtOnce()
    {
        using F f = await F.CreateAsync().ConfigureAwait(true);
        ulong[] a = await f.GuildAsync("AAA", 3).ConfigureAwait(true);
        ulong[] b = await f.GuildAsync("BBB", 3).ConfigureAwait(true);
        await f.StartWarAsync(a, b).ConfigureAwait(true);
        f.Player(a[0]).LastCombatDamageTick = f.Field.CurrentTick;

        f.Directory.LeaveWorld(a[0]).Should().BeTrue();

        f.Field.Players.FindByCharacter(f.CharacterId(a[0])).Should().BeNull();
    }

    [Fact]
    public async Task Fighter_WhoAttacks_GivesUpTheProtection()
    {
        using F f = await F.CreateAsync().ConfigureAwait(true);
        (ulong[] a, ulong[] b) = await StartWithOneDownedAsync(f).ConfigureAwait(true);
        Vector2 spot = F.Centre(WarfieldLayout.GetCampTile(f.Last(a[0]).Arena, 1));
        float full = f.Health(b[0]).Max;

        _ = f.Field.EnqueueAttackInput(b[0], 0UL, f.Position(b[0]) + new Vector2(0f, 30f), 0);
        f.Step(1);
        Swing(f, a[0], b[0], spot, F.TickRate);

        f.Health(b[0]).Current.Should().BeLessThan(full);
    }

    [Fact]
    public async Task Fighter_WhoStepsUpToAFlag_GivesUpTheProtection()
    {
        using F f = await F.CreateAsync().ConfigureAwait(true);
        (ulong[] a, ulong[] b) = await StartWithOneDownedAsync(f).ConfigureAwait(true);
        f.Player(b[0]).IsProtected(f.Field.CurrentTick).Should().BeTrue();

        f.Place(b[0], F.Centre(WarfieldLayout.GetFlagTile(f.Last(a[0]).Arena, 0)));
        f.Step(1);

        f.Player(b[0]).IsProtected(f.Field.CurrentTick).Should().BeFalse();
    }

    // Starts a war, downs the second guild's first fighter and waits until they stand in their camp again.
    private static async Task<(ulong[] A, ulong[] B)> StartWithOneDownedAsync(F f)
    {
        ulong[] a = await f.GuildAsync("AAA", 3).ConfigureAwait(true);
        ulong[] b = await f.GuildAsync("BBB", 3).ConfigureAwait(true);
        await f.StartWarAsync(a, b).ConfigureAwait(true);
        f.Down(b[0]);
        f.Step(GuildWarRules.RespawnSeconds * F.TickRate);
        for (int i = 0; i < F.TickRate && !f.Player(b[0]).Bout!.IsFighting; i++)
        {
            f.Step(1);
        }

        f.Player(b[0]).IsProtected(f.Field.CurrentTick).Should().BeTrue("they have just stood up");
        return (a, b);
    }

    private static void Swing(F f, ulong attacker, ulong target, Vector2 spot, int ticks)
    {
        for (int i = 0; i < ticks; i++)
        {
            f.Place(target, spot);
            f.Place(attacker, spot + new Vector2(-30f, 0f));
            f.Player(attacker).CurrentStamina = f.Player(attacker).Stats.MaxStamina;
            _ = f.Field.EnqueueAttackInput(attacker, 0UL, spot, 0);
            f.Step(1);
        }
    }
}
