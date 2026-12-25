// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Application.World.Hosting;
using Carbon.Economy;
using Carbon.Items.Catalog;
using Carbon.Progression.Skills;

namespace Carbon.Host.Tests;

/// <summary>The tables of a service a test builds by itself, with the shipped skill book.</summary>
internal static class TestTables
{
    public static WorldTables Of(ItemRules itemRules, GameEconomy? economy = null) => new(itemRules, economy, SkillBookCatalog.Embedded);
}
