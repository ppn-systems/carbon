// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Threading.Tasks;
using Carbon.Abstractions.Commands;
using Carbon.Abstractions.World;
using Carbon.Abstractions.World.Admin;
using Carbon.Contracts.Common;
using Carbon.Contracts.Social;
using Carbon.Host.Tests.Fakes;
using FluentAssertions;
using Xunit;

namespace Carbon.Host.Tests;

/// <summary><c>/tp</c> to a player in another world says why the journey was refused (ADR-137).</summary>
public sealed class JourneyRefusalTests
{
    [Theory]
    [InlineData(JourneyRefusal.Tower, CommandFeedbackTokens.JourneyTower)]
    [InlineData(JourneyRefusal.Rift, CommandFeedbackTokens.JourneyRift)]
    [InlineData(JourneyRefusal.War, CommandFeedbackTokens.JourneyWar)]
    public async Task Tp_ToAPlayerWhereNoOrderLeads_SaysWhy(JourneyRefusal refusal, string reason)
    {
        OrderDesk desk = new();
        _ = await desk.JoinAsync(11UL, "Mover").ConfigureAwait(true);
        _ = await desk.JoinAsync(12UL, "Anchor").ConfigureAwait(true);
        desk.AnswerAdminActions(request => request.Kind == WorldAdminActionKind.TeleportToPlayer
            ? WorldAdminOutcome.Failed(OpStatus.NotFound)
            : new WorldAdminOutcome(OpStatus.Ok, "Anchor", "elsewhere", "1", "2"));
        desk.AnswerTransfers(WorldTransferOutcome.Failed(OpStatus.Invalid) with { Refusal = refusal });

        CommandOutcome outcome = await desk.RunAsync(desk.Console, "/tp Mover Anchor").ConfigureAwait(true);

        outcome.Code.Should().Be(CommandFeedbackCode.JourneyRefused);
        outcome.Args.Should().Equal("Mover", reason);
    }
}
