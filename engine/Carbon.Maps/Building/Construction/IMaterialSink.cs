// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Maps.Building.Construction;

/// <summary>
/// Port receiving refunded or dropped construction materials (a player inventory, or ground loot at the site).
/// Keeps <c>Carbon.Maps</c> independent of the items module.
/// </summary>
public interface IMaterialSink
{
    /// <summary>Hands materials to the sink. Implementations decide what to do with overflow (e.g. drop on the ground).</summary>
    /// <param name="itemId">Item id string.</param>
    /// <param name="quantity">Units given (always positive).</param>
    void Add(string itemId, int quantity);
}
