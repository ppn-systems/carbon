// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.App.Abstractions.Identity;
using Carbon.App.Abstractions.World.Activities;
using Carbon.App.Abstractions.World.Ports;

namespace Carbon.App.Rendering.Common;

/// <summary>What any figure, the hero or another, is stood and dressed from.</summary>
/// <param name="Terrain">The ground, the water and who is near.</param>
/// <param name="Inventory">The item definitions and what the hero holds and wears.</param>
/// <param name="Profile">The races and the hero's own look.</param>
/// <param name="Season">The festival whose hats are worn.</param>
public readonly record struct FigureViews(
    IWorldTerrainView Terrain, IWorldInventoryView Inventory, ICharacterProfile Profile, ISeasonSession Season);
