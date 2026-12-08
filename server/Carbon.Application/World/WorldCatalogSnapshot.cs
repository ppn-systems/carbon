// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Combat.Statuses.Config;
using Carbon.Data.Registry;
using Carbon.Economy;
using Carbon.Items.Races;
using Carbon.Maps.Hydrology;
using Carbon.Maps.Props;
using Carbon.Survival.Config;
using Carbon.Survival.Food;
using Carbon.Survival.Stamina;
using Carbon.Maps.Props.Growth;
using Carbon.Items.Progression.Skills;
using Carbon.Items.Progression.Config;

namespace Carbon.Application.World;

/// <summary>
/// Parameter bundle capturing a hot-reloaded snapshot of swappable server game catalogs (ADR-014, ADR-069).
/// </summary>
public sealed record WorldCatalogSnapshot(
    GameEconomy? Economy,
    NeedsConfig NeedsConfig,
    FoodCatalog FoodCatalog,
    ProgressionConfig? Progression = null,
    StatusEffectCatalog? StatusEffects = null,
    StaminaConfig? Stamina = null,
    WaterRules? Water = null,
    PropRegrowthRules? PropRegrowth = null,
    RaceCatalog? Races = null,
    PropHarvestTable? PropHarvest = null,
    DefinitionRegistry<ushort, SkillDefinition>? Skills = null);
