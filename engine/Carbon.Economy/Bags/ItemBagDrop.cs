// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Economy.Bags;

/// <summary>One item stack that comes out of a bag.</summary>
/// <param name="ItemId">Item id.</param>
/// <param name="Count">Stack size.</param>
public readonly record struct ItemBagDrop(uint ItemId, int Count);
