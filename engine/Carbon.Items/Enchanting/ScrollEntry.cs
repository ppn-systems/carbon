// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Items.Enchanting;

/// <summary>What one Enchanting Scroll reaches and how it rolls ranks.</summary>
/// <param name="Grade">Scroll grade.</param>
/// <param name="MaxItemTier">Highest item tier it works on; <c>0</c> for every tier.</param>
/// <param name="Weights">Rank weights I..V.</param>
internal readonly record struct ScrollEntry(ScrollGrade Grade, int MaxItemTier, int[] Weights);
