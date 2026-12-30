// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Threading.Tasks;
using Carbon.Abstractions.Commands;
using Carbon.Abstractions.Persistence.Identity;
using Carbon.Contracts.Social.Commands;
using Carbon.Host.Tests.Fakes;
using FluentAssertions;
using Xunit;

namespace Carbon.Host.Tests;

/// <summary>A name given to <c>/op</c>, <c>/role</c> or <c>/ban</c> means the account of that name first (ADR-137).</summary>
public sealed class AccountTargetTests
{
    [Theory]
    [InlineData("/op friend")]
    [InlineData("/role friend gm")]
    [InlineData("/ban friend")]
    public async Task Name_ThatIsAnAccountAndAnotherAccountsHero_ChangesNothing(string line)
    {
        using OrderDesk desk = new();
        _ = await desk.AccountAsync("friend").ConfigureAwait(true);
        AccountRecord stranger = await desk.AccountAsync("stranger").ConfigureAwait(true);
        _ = desk.Enter(11UL, stranger, "friend");

        CommandOutcome outcome = await desk.RunAsync(desk.Console, line).ConfigureAwait(true);

        outcome.Code.Should().Be(CommandFeedbackCode.AccountAmbiguous);
        outcome.Args.Should().Equal("friend", "stranger");
        foreach (string name in new[] { "friend", "stranger" })
        {
            AccountRecord stored = await desk.StoredAsync(name).ConfigureAwait(true);
            stored.RoleId.Should().Be("player");
            stored.IsBanned.Should().BeFalse();
        }
    }

    [Fact]
    public async Task Name_ThatNoAccountBears_MeansTheHeroAndTheAnswerNamesTheAccount()
    {
        using OrderDesk desk = new();
        _ = desk.Enter(11UL, await desk.AccountAsync("stranger").ConfigureAwait(true), "Nightfox");

        CommandOutcome outcome = await desk.RunAsync(desk.Console, "/op Nightfox").ConfigureAwait(true);

        outcome.Code.Should().Be(CommandFeedbackCode.RoleUpdated);
        outcome.Args.Should().Equal("stranger", "admin");
    }

    [Fact]
    public async Task Name_OfAnAccountWhoseOwnHeroBearsIt_IsThatAccount()
    {
        using OrderDesk desk = new();
        _ = await desk.JoinAsync(11UL, "friend").ConfigureAwait(true);

        CommandOutcome outcome = await desk.RunAsync(desk.Console, "/op friend").ConfigureAwait(true);

        outcome.Args.Should().Equal("friend", "admin");
    }
}
