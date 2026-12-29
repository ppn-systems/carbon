// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Contracts.Adventures.Fishing;

namespace Carbon.Application.World.Fishing;

/// <summary>What a line brought up, as its fisher is told; <c>default</c> for a line that brought up nothing.</summary>
/// <param name="ItemId">The fish or the rubbish.</param>
/// <param name="IsPerfect">Whether the zone never left the mark in the contest.</param>
/// <param name="Grams">The fish's weight; <c>0</c> for rubbish.</param>
/// <param name="Size">Its size, raised by a perfect contest.</param>
/// <param name="IsRecord">Whether it beat the fisher's heaviest of the species.</param>
internal readonly record struct CatchReport(uint ItemId, bool IsPerfect, uint Grams, FishSize Size, bool IsRecord);
