// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Maps.Building.Construction;

/// <summary>
/// Port over a builder's inventory used to deliver construction materials.
/// </summary>
public interface IMaterialSource : IMaterialSink
{
    /// <summary>Counts the units of an item available.</summary>
    /// <param name="itemId">Item id string.</param>
    /// <returns>Units available.</returns>
    int CountOf(string itemId);

    /// <summary>Removes up to <paramref name="quantity"/> units of an item.</summary>
    /// <param name="itemId">Item id string.</param>
    /// <param name="quantity">Units requested (always positive).</param>
    /// <returns>Units actually removed.</returns>
    int Take(string itemId, int quantity);
}
