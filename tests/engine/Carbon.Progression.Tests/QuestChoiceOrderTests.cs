// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Linq;
using Carbon.Progression.Quests;
using FluentAssertions;
using Xunit;

namespace Carbon.Progression.Tests;

/// <summary>
/// ADR-223 D6: with several forms of a line that fit, the latest choice wins, and "latest" is read from the number of the
/// choice. The shipped chain therefore asks them in that order.
/// </summary>
public sealed class QuestChoiceOrderTests
{
    [Fact]
    public void ShippedChain_AsksItsChoicesInRisingOrder() =>
        Enumerable.Range(0, QuestCatalog.Embedded.Count)
            .Select(static i => QuestCatalog.Embedded[i].Choice)
            .Where(static choice => choice != QuestChoice.None)
            .Should().NotBeEmpty().And.BeInAscendingOrder();
}
