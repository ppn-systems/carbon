// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.Hud.Crafting;
using Carbon.Items.Crafting;
using FluentAssertions;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>The alchemy station is called after its bench, never a shrine; why a brew is blocked names the keeper too.</summary>
public sealed class CraftingStationNameTests
{
    [Theory]
    [InlineData("en", "structure.alchemy_bench", "Alchemy Bench")]
    [InlineData("vi", "structure.alchemy_bench", "Bàn Giả Kim")]
    public void Alchemy_IsNamedAfterTheBench(string language, string bench, string said)
    {
        Carbon.Desktop.Abstractions.Localization.Localizer text = WordingLines.In(language);

        string name = text.Text(CraftingStationNames.Key(CraftingStation.Alchemy));

        name.Should().Be(said).And.Be(text.Text(bench));
    }

    [Theory]
    [InlineData("en")]
    [InlineData("vi")]
    public void BlockedBrew_TellsOfTheKeeperToo(string language)
    {
        Carbon.Desktop.Abstractions.Localization.Localizer text = WordingLines.In(language);

        text.Text("craft.blocked.alchemy").Should()
            .Contain(text.Text(CraftingStationNames.Key(CraftingStation.Alchemy))).And.Contain(text.Text("npc.shrine_keeper.name"));
    }
}
