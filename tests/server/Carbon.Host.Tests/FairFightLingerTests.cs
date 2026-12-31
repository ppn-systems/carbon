// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Threading.Tasks;
using Carbon.Abstractions.Persistence.Identity;
using Carbon.Application.World.Players;
using Carbon.Combat;
using Carbon.Contracts.Common;
using FluentAssertions;
using Xunit;
using F = Carbon.Host.Tests.GuildWarFixture;

namespace Carbon.Host.Tests;

/// <summary>ADR-124 D5-D8: quitting in the middle of a fight leaves the character in the world for ten seconds.</summary>
public sealed class FairFightLingerTests
{
    private const int LingerTicks = FairFightRules.LingerSeconds * F.TickRate;

    [Fact]
    public async Task QuitInCombat_StaysTenSeconds_ThenLeaves()
    {
        using F f = await F.CreateAsync().ConfigureAwait(true);
        ulong conn = await f.EnterAsync("Quitter").ConfigureAwait(true);
        Fight(f, conn);

        f.Directory.LeaveWorld(conn).Should().BeTrue();

        Town(f, LingerTicks - 1);
        Find(f, conn).Should().NotBeNull().And.Match<PlayerState>(s => s.IsLingering);
        f.Town.Players.TryGetByConnection(conn, out _).Should().BeFalse("no request reaches a lingering player");

        Town(f, 2);
        Find(f, conn).Should().BeNull("ten seconds have passed");
    }

    [Fact]
    public async Task QuitOutOfCombat_LeavesAtOnce()
    {
        using F f = await F.CreateAsync().ConfigureAwait(true);
        ulong conn = await f.EnterAsync("Quitter").ConfigureAwait(true);
        Fight(f, conn);
        Town(f, 6 * F.TickRate);

        f.Directory.LeaveWorld(conn).Should().BeTrue();

        Find(f, conn).Should().BeNull();
    }

    [Theory]
    [InlineData("god")]
    [InlineData("creative")]
    [InlineData("expelled")]
    public async Task QuitInCombat_InAnImmediateCase_LeavesAtOnce(string why)
    {
        using F f = await F.CreateAsync().ConfigureAwait(true);
        ulong conn = await f.EnterAsync("Quitter").ConfigureAwait(true);
        Fight(f, conn);
        PlayerState state = f.Player(conn);
        switch (why)
        {
            case "god":
                state.IsGodMode = true;
                break;
            case "creative":
                state.SourceCharacter = state.SourceCharacter with { Flags = Carbon.Contracts.Common.Characters.CharacterTraits.CreativeMode };
                break;
            default:
                f.Directory.Operator.ExpelAccount(state.SourceCharacter.AccountId);
                break;
        }

        f.Directory.LeaveWorld(conn).Should().BeTrue();

        Find(f, conn).Should().BeNull();
    }

    [Fact]
    public async Task QuitInCombat_AfterMovingToAnotherWorld_LeavesNobodyBehind()
    {
        using F f = await F.CreateAsync().ConfigureAwait(true);
        ulong[] a = await f.GuildAsync("AAA", 3).ConfigureAwait(true);
        ulong[] b = await f.GuildAsync("BBB", 3).ConfigureAwait(true);
        foreach (ulong conn in a)
        {
            Fight(f, conn);
        }

        await f.StartWarAsync(a, b).ConfigureAwait(true);

        f.OnField(a[0]).Should().BeTrue();
        f.Town.Players.FindByCharacter(f.CharacterId(a[0])).Should().BeNull("a transfer is not a quit");
    }

    [Fact]
    public async Task Expel_RemovesAPlayerWhoAlreadyLingers()
    {
        using F f = await F.CreateAsync().ConfigureAwait(true);
        ulong conn = await f.EnterAsync("Quitter").ConfigureAwait(true);
        Guid account = f.Player(conn).SourceCharacter.AccountId;
        Fight(f, conn);
        f.Directory.LeaveWorld(conn).Should().BeTrue();

        f.Directory.Operator.ExpelAccount(account);

        Find(f, conn).Should().BeNull();
    }

    [Fact]
    public async Task SigningInAgain_TakesOverTheSamePlayer_WithHealthAndBagAsTheyAreNow()
    {
        using F f = await F.CreateAsync().ConfigureAwait(true);
        ulong conn = await f.EnterAsync("Quitter").ConfigureAwait(true);
        CharacterRecord stale = await f.SavedAsync(conn).ConfigureAwait(true);
        Fight(f, conn);
        PlayerState before = f.Player(conn);
        f.Directory.LeaveWorld(conn).Should().BeTrue();
        f.Town.Simulation.Entities.SetHealth(before.Entity, new(17f, f.Town.Simulation.Entities.GetHealth(before.Entity).Max));
        before.Inventory.SetSlot(1, default);

        const ulong again = 5_000UL;
        f.Directory.TryEnterWorld(again, stale).Status.Should().Be(OpStatus.Ok);

        PlayerState after = f.Player(again);
        after.Should().BeSameAs(before, "there is never a second copy");
        after.IsLingering.Should().BeFalse();
        after.Inventory.GetSlot(1).IsEmpty.Should().BeTrue("the store is not read again");
        f.Town.Simulation.Entities.GetHealth(after.Entity).Current.Should().BeApproximately(17f, 1f);
        Town(f, LingerTicks + 1);
        f.Town.Players.TryGetByConnection(again, out _).Should().BeTrue("the linger is over");
    }

    [Fact]
    public async Task SwitchingCharacterInCombat_OnTheSameConnection_IsRefusedAndTheFirstLingers()
    {
        using F f = await F.CreateAsync().ConfigureAwait(true);
        ulong conn = await f.EnterAsync("Quitter").ConfigureAwait(true);
        CharacterRecord first = await f.SavedAsync(conn).ConfigureAwait(true);
        CharacterRecord other = first with { Id = Guid.NewGuid(), Name = "Other" };
        (await f.Characters.TryCreateAsync(other).ConfigureAwait(true)).Should().BeTrue();
        Fight(f, conn);

        f.Directory.TryEnterWorld(conn, other).Status.Should().Be(OpStatus.Conflict);

        Find(f, conn).Should().NotBeNull().And.Match<PlayerState>(s => s.IsLingering);
        f.Town.Players.FindByCharacter(other.Id).Should().BeNull();
    }

    [Fact]
    public async Task AnotherCharacterOfTheAccount_WaitsForTheLingerToEnd()
    {
        using F f = await F.CreateAsync().ConfigureAwait(true);
        ulong conn = await f.EnterAsync("Quitter").ConfigureAwait(true);
        CharacterRecord first = await f.SavedAsync(conn).ConfigureAwait(true);
        CharacterRecord other = first with { Id = Guid.NewGuid(), Name = "Other" };
        (await f.Characters.TryCreateAsync(other).ConfigureAwait(true)).Should().BeTrue();
        Fight(f, conn);
        f.Directory.LeaveWorld(conn).Should().BeTrue();

        f.Directory.TryEnterWorld(5_000UL, other).Status.Should().Be(OpStatus.Conflict);

        Town(f, LingerTicks + 1);
        f.Directory.TryEnterWorld(5_000UL, other).Status.Should().Be(OpStatus.Ok);
    }

    [Fact]
    public async Task Shutdown_DuringTheLinger_SavesThePlayerAsTheyStand()
    {
        using F f = await F.CreateAsync().ConfigureAwait(true);
        ulong conn = await f.EnterAsync("Quitter").ConfigureAwait(true);
        Fight(f, conn);
        PlayerState state = f.Player(conn);
        f.Directory.LeaveWorld(conn).Should().BeTrue();
        f.Town.Simulation.Entities.SetHealth(state.Entity, new(23f, f.Town.Simulation.Entities.GetHealth(state.Entity).Max));

        f.Directory.FailPendingCommands();
        await f.Directory.FlushDirtyPersistenceAsync().ConfigureAwait(true);

        Find(f, conn).Should().BeNull();
        (await f.SavedAsync(conn).ConfigureAwait(true)).CurrentHealth.Should().BeApproximately(23f, 1f);
    }

    private static void Fight(F f, ulong conn)
    {
        Town(f, 1);
        f.Player(conn).LastCombatDamageTick = f.Town.CurrentTick;
    }

    private static void Town(F f, int ticks)
    {
        for (int i = 0; i < ticks; i++)
        {
            f.Town.StepFixedTick();
        }
    }

    private static PlayerState? Find(F f, ulong conn) => f.Town.Players.FindByCharacter(f.CharacterId(conn));
}
