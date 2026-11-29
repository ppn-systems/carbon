// Copyright (c) 2026 PPN Systems. All rights reserved.


namespace Carbon.Maps.Props;

/// <summary>
/// A vegetation layer: when its condition holds, its candidates are tried. An exclusive layer stops the
/// search once its condition holds, even if no candidate matched (an open glade stays empty).
/// </summary>
/// <param name="TreeSlot">Requires a tree lattice slot (which also implies dry land).</param>
/// <param name="AwayFromWater">Requires the tile not to be near water.</param>
/// <param name="MinFoliage">Minimum foliage density for the layer.</param>
/// <param name="Exclusive">Stop the search when the condition holds.</param>
/// <param name="Rules">Candidates, tried in order.</param>
public sealed record PropLayer(bool TreeSlot, bool AwayFromWater, float MinFoliage, bool Exclusive, PropRule[] Rules);
