// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Economy.Seasons;

/// <summary>A resolved offer: the goods' item id and its price in tokens.</summary>
public readonly record struct FestivalOffer(uint ItemId, int Tokens);
