// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.Hud.Crafting;
using Carbon.Items.Crafting;
using FluentAssertions;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>The alchemy station is called what serves it: a built bench or the keeper, not any shrine.</summary>
public sealed class CraftingStationNameTests
{
    [Theory]
    [InlineData("en", "structure.alchemy_bench", "npc.shrine_keeper.name", "Alchemy Bench or Shrine Keeper")]
    [InlineData("vi", "structure.alchemy_bench", "npc.shrine_keeper.name", "Bàn Giả Kim hoặc Người Giữ Điện")]
    public void Alchemy_IsNamedAfterTheBenchAndTheKeeper(string language, string bench, string keeper, string said)
    {
        Carbon.Desktop.Abstractions.Localization.Localizer text = WordingLines.In(language);

        string name = text.Text(CraftingStationNames.Key(CraftingStation.Alchemy));

        name.Should().Be(said).And.Contain(text.Text(bench)).And.Contain(text.Text(keeper));
    }
}
