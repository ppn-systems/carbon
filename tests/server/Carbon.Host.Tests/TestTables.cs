// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Application.World.Hosting;
using Carbon.Economy;
using Carbon.Data.Registry;
using Carbon.Items.Catalog;
using Carbon.Maps.Props;
using Carbon.Maps.Props.Growth;
using Carbon.Progression.Races;
using Carbon.Progression.Skills;

namespace Carbon.Host.Tests;

/// <summary>The tables of a service a test builds by itself, with the shipped skill book.</summary>
internal static class TestTables
{
    public static WorldTables Of(
        ItemRules itemRules, GameEconomy? economy = null, DefinitionRegistry<ushort, SkillDefinition>? skills = null) =>
        new(itemRules, economy, skills ?? SkillBookCatalog.Embedded, RaceCatalog.LoadShippedDefaults(), PropHarvestTable.LoadEmbedded(),
            PropRegrowthRules.LoadEmbedded());
}
