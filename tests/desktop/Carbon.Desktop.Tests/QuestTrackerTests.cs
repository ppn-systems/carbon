// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.App.Abstractions.World.Activities.Runs;
using Carbon.App.Hud.Activities.Quests;
using Carbon.Items.Catalog;
using Carbon.Progression.Quests;
using Carbon.Testing;
using FluentAssertions;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>The quest tracker line (ADR-107 D6) is drawn on every client frame.</summary>
public sealed class QuestTrackerTests
{
    // A hand-written view: a substitute would allocate on every read.
    private sealed class Quest : IQuestSession
    {
        public QuestView View => new(true, 0, true, 3L, true);

        public QuestCatalog Catalog => QuestCatalog.Embedded;

        public bool IsGoalNpc(ushort archetypeId) => false;

        public bool TryGetMarker(out QuestMarker marker)
        {
            marker = default;
            return false;
        }

        public bool TryAccept() => false;

        public bool TryTurnIn(ulong npcNetworkId, byte answer) => false;

        public bool TryTrack(bool tracked) => false;

        public bool TrySkip() => false;
    }

    [Fact]
    public void Lines_OfAnUnchangedQuest_AllocateNothing()
    {
        QuestTrackerWidget tracker = new();
        Quest view = new();
        ItemRules rules = ItemRules.LoadShippedDefaults();
        (_, string goal) = tracker.Refresh(view, rules);

        AllocationResult window = AllocationProbe.Measure(200, warmupIterations: 200, _ => tracker.Refresh(view, rules));

        window.Bytes.Should().Be(0L);
        goal.Should().Contain("3");
    }
}
