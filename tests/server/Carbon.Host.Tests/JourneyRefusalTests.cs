// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Threading.Tasks;
using Carbon.Abstractions.Commands;
using Carbon.Abstractions.Persistence.Identity;
using Carbon.Abstractions.World.Admin;
using Carbon.Abstractions.World.Travel;
using Carbon.Application.World;
using Carbon.Contracts.Common;
using Carbon.Contracts.Identity.Characters;
using Carbon.Contracts.Social.Commands;
using Carbon.Host.Tests.Fakes;
using Carbon.Maps.Worlds;
using Carbon.Testing;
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
        using OrderDesk desk = new();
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

    [Theory]
    [InlineData("tower", JourneyRefusal.Tower)]
    [InlineData("rift", JourneyRefusal.Rift)]
    [InlineData("warfield", JourneyRefusal.War)]
    public async Task AdminJourney_IntoAWorldNoOrderLeadsTo_IsRefusedWithItsReason(string worldId, JourneyRefusal refusal)
    {
        WorldDirectory directory = new(WorldTemplateCatalog.LoadEmbedded(), template => TestWorld.Dependencies(template, new TestSinks()));
        CharacterRecord traveler = new(
            Guid.NewGuid(), Guid.NewGuid(), "Traveler", 1, new CharacterLook(1, 0, []), 0f, 0f, 100f, 100f, 0, [], DateTimeOffset.UnixEpoch,
            WorldId: "skyhaven");
        directory.TryEnterWorld(42UL, traveler).Status.Should().Be(OpStatus.Ok);

        WorldTransferOutcome outcome = await directory.Operator.SubmitAdminWorldTransferAsync(42UL, worldId).ConfigureAwait(true);

        outcome.Status.Should().Be(OpStatus.Invalid);
        outcome.Refusal.Should().Be(refusal);
    }
}
