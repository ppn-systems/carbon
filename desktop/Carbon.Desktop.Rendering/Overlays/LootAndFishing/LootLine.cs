// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Desktop.Rendering.Overlays.LootAndFishing;

/// <summary>One line over a heap: the name of a drop, or how many more lie there.</summary>
/// <param name="Source">What was handed to <see cref="LootLabelStack.Add"/>, or -1 for the count.</param>
/// <param name="More">How many drops have no name of their own, for the count.</param>
/// <param name="CentreX">Screen x the line is centred on.</param>
/// <param name="Bottom">Screen y the line ends at.</param>
/// <param name="Shown">Whether its heap has a place.</param>
internal readonly record struct LootLine(int Source, int More, float CentreX, float Bottom, bool Shown = false);
