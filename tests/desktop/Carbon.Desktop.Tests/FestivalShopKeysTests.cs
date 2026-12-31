// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Contracts.Common.Seasons;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Abstractions.Session;
using Carbon.Desktop.Abstractions.World.Activities;
using Carbon.Desktop.Hud.Activities.Festivals;
using FluentAssertions;
using Xunit;
using Carbon.Desktop.Hud.ItemCells.Cards;
using Carbon.Desktop.Tests.Fakes;

namespace Carbon.Desktop.Tests;

/// <summary>The festival shop's footer names the keys that work there: focus moves with Tab, not with the arrows.</summary>
public sealed class FestivalShopKeysTests
{
    [Fact]
    public void KeyHint_NamesTheFocusKeys()
    {
        string hint = GameText.Get("season.shop.keys");

        hint.Should().Contain("Tab").And.Contain("Enter").And.Contain("Esc");
    }

    [Fact]
    public void Answer_FromAnEarlierVisit_IsNotShownAgain()
    {
        IWorldSession quiet = QuietWorld.Session();
        FestivalShopWidget shop = new(quiet.Season, quiet, new ItemCardFactory(quiet, quiet));
        SeasonView before = new(SeasonKind.Christmas, 0L, null);
        SeasonView answered = before with { MessageKey = "season.shop.done", Answer = 1 };

        shop.Answer(1, in before).Should().BeNull();
        shop.Answer(1, in answered).Should().Be("season.shop.done");
        shop.Answer(2, in answered).Should().BeNull("the shop was opened again");
        shop.Answer(2, answered with { Answer = 2 }).Should().Be("season.shop.done", "the same words answer a new exchange");
    }
}
