// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Desktop.Gameplay.Input;
using Carbon.Economy;
using Carbon.Maps.Props;
using FluentAssertions;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>The middle click in creative mode gives what the harvest table says a prop gives.</summary>
public sealed class CreativePickTests
{
    [Fact]
    public void MiddleClick_OnEveryPropThatGivesSomething_PicksAnItemThatExists()
    {
        GameEconomy economy = GameEconomy.LoadFromDirectory(GameEconomy.FindConfigDirectory(AppContext.BaseDirectory)!);
        PropHarvestTable harvest = PropHarvestTable.LoadEmbedded();
        int walked = 0;
        foreach (MapPropKind kind in Enum.GetValues<MapPropKind>())
        {
            if (!harvest.TryGet(kind, out PropHarvestRule rule))
            {
                WorldInteractionInput.ResolveCreativePickCode(kind).Should().BeNull("{0} gives nothing", kind);
                continue;
            }

            string? code = WorldInteractionInput.ResolveCreativePickCode(kind);

            code.Should().Be(rule.ItemCode, "{0} is in the harvest table", kind);
            economy.ItemRules.ItemCatalog.TryGetByCode(code!, out _).Should().BeTrue("'{0}' of {1} is an item", code, kind);
            walked++;
        }

        walked.Should().BePositive();
    }
}
