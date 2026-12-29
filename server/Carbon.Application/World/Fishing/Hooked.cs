// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Contracts.Adventures.Fishing;
using Carbon.Economy.Fishing;

namespace Carbon.Application.World.Fishing;

/// <summary>What is on the hook at the strike: a piece of rubbish, or a fish with its weight.</summary>
/// <param name="Rubbish">Item id of the rubbish, or <c>0</c> for a fish.</param>
/// <param name="Fish">The fish as it fights at its weight; <c>default</c> when nothing lives there.</param>
/// <param name="Size">The size of its weight.</param>
/// <param name="Grams">Its weight.</param>
internal readonly record struct Hooked(uint Rubbish, FishSpec Fish, FishSize Size, int Grams);
