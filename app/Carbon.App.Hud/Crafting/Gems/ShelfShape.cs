// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.App.Hud.Crafting.Gems;

/// <summary>What the shelf of the gem tab has to hold, which says how many rows it takes and where its words start.</summary>
/// <param name="Kinds">How many kinds of gem the bag holds.</param>
/// <param name="Levels">The most levels it holds of any one kind.</param>
internal readonly record struct ShelfShape(int Kinds, int Levels);
