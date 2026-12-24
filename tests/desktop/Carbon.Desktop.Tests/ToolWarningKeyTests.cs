// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.Abstractions.Localization;
using Carbon.Items.Catalog.Tools;
using FluentAssertions;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>A tool warning names the tool, not a number key: the hotbar slot holding it is the player's choice.</summary>
[Collection(GameTextGroup.Name)]
public sealed class ToolWarningKeyTests
{
    [Theory]
    [InlineData("en")]
    [InlineData("vi")]
    public void Describe_AMisusedSword_NamesNoHotbarKey(string code)
    {
        ILocalizer previous = GameText.Current;
        try
        {
            _ = GameText.Initialize(code);

            ToolWarningText.Describe(ToolStrikeOutcome.SwordMisuseOnWood, 0).Should().NotContain("[");
            ToolWarningText.Describe(ToolStrikeOutcome.BladeBluntOnStone, 0).Should().NotContain("[");
        }
        finally
        {
            GameText.Current = previous;
        }
    }
}
