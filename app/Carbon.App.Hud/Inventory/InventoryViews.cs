// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.App.Abstractions.Identity;
using Carbon.App.Abstractions.World.Ports;

namespace Carbon.App.Hud.Inventory;

/// <summary>
/// What the bag window draws from, handed to its tab in one piece: the hero drawn beside the bag, their gear, the bag itself
/// and the purse under it.
/// </summary>
internal readonly record struct InventoryViews(
    ICharacterProfile Profile,
    IWorldCombatView Combat,
    IWorldInventoryView Inventory,
    IWorldEconomyView Economy);
