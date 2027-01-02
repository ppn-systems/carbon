// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Economy.Gems;

/// <summary>What combining all of a kind would do (ADR-226).</summary>
/// <param name="Count">How many combinations are made.</param>
/// <param name="Gold">What they cost together.</param>
/// <param name="Highest">The highest level made; 0 when none is.</param>
public readonly record struct CombineQuote(int Count, long Gold, int Highest);
