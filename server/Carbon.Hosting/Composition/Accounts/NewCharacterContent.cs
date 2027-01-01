// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Application.Identity.Characters;
using Carbon.Items.Catalog;
using Carbon.Progression.Config;
using Carbon.Progression.Races;

namespace Carbon.Hosting.Composition.Accounts;

/// <summary>What a new character is made of, as the worlds have it now.</summary>
internal sealed record NewCharacterContent(
    Func<ItemRules> ItemRules,
    Func<ProgressionConfig> Progression,
    Func<RaceCatalog> Races,
    DebugStarterKit DebugKit);
