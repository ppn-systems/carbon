// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.App.Abstractions.Session;
using Carbon.App.Abstractions.World.Activities;
using Carbon.App.Abstractions.World.Activities.Runs;
using Carbon.App.Abstractions.World.Ports;
using Carbon.Economy.Seasons;
using Carbon.Progression.Achievements;
using Carbon.Progression.Quests;
using NSubstitute;

namespace Carbon.Desktop.Tests.Fakes;

/// <summary>
/// A substitute world whose features show nothing yet. NSubstitute gives a feature a substitute of its own, whose
/// reference-typed views would be <see langword="null"/>, which no session ever hands out.
/// </summary>
internal static class QuietWorld
{
    /// <summary>A session for a HUD whose test feeds no window from it.</summary>
    public static IWorldSession Session() => For<IWorldSession>();

    public static T For<T>()
        where T : class, IWorldReadModel
    {
        T world = Substitute.For<T>();
        world.Pets.View.Returns(PetView.Empty);
        world.Codex.View.Returns(CodexView.Empty);
        world.Bounties.Board.Returns(BountyBoardView.Empty);
        world.Achievements.View.Returns(AchievementView.Empty);
        world.Achievements.Catalog.Returns(AchievementCatalog.Embedded);
        world.Quests.Catalog.Returns(QuestCatalog.Embedded);
        world.Season.Festivals.Returns(FestivalCatalog.Embedded);
        world.Hazards.Charges.Returns(QuietFeatures.Instance); // NSubstitute cannot proxy a member that takes a span
        world.ClearReceivedCalls(); // setting up is not something the code under test did
        return world;
    }
}
