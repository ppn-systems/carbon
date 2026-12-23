// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.Abstractions.World.Quests;
using Carbon.Desktop.Hud.Quests;
using Carbon.Testing;
using FluentAssertions;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>The quest tracker line (ADR-107 D6) is drawn on every client frame.</summary>
public sealed class QuestTrackerTests
{
    // A hand-written view: a substitute would allocate on every read.
    private sealed class View : IWorldQuestView
    {
        public QuestView Quest { get; set; } = new(true, 0, true, 3L, true);
    }

    [Fact]
    public void Lines_OfAnUnchangedQuest_AllocateNothing()
    {
        QuestTrackerWidget tracker = new();
        View view = new();
        (_, string goal, _) = tracker.Refresh(view);

        AllocationResult window = AllocationProbe.Measure(200, warmupIterations: 200, _ => tracker.Refresh(view));

        window.Bytes.Should().Be(0L);
        goal.Should().Contain("3");
    }
}
