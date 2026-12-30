// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.Hud.Crafting.Gems;

namespace Carbon.Desktop.Hud.Crafting.Drilling;

/// <summary>
/// What drilling offers for a socket not yet drilled (ADR-197 D9), from the synced rules: the price stands in
/// <see cref="GemPlan.Price"/>.
/// </summary>
/// <param name="IsOffered">Whether the picked socket is one to drill.</param>
/// <param name="Chance">The chance of one attempt.</param>
/// <param name="Bits">Drill bits in the bag.</param>
/// <param name="Payable">How many attempts the bag and purse pay for.</param>
internal readonly record struct DrillQuote(bool IsOffered, float Chance, int Bits, int Payable);
