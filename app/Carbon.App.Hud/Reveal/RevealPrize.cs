// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.App.Hud.Reveal;

/// <summary>One thing that was won: the item it is and how many of it. Its picture, name and rarity come from the item catalogue.</summary>
/// <param name="ItemId">The item.</param>
/// <param name="Count">How many.</param>
internal readonly record struct RevealPrize(ushort ItemId, int Count);
