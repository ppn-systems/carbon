// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Desktop.Hud.Crafting;

/// <summary>One cell of a pinned recipe: the icon's item, what the player has and needs of it, and its name.</summary>
internal readonly record struct PinnedIngredient(uint ItemId, string Count, string Name, bool Met);
