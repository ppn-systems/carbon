// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Maps.Building.Beds;

/// <summary>The bed a player who rests would meet.</summary>
/// <param name="Kind">Whether there is one, and whether it is free.</param>
/// <param name="Bed">The bed; meaningless with <see cref="BedChoiceKind.None"/>.</param>
public readonly record struct BedChoice(BedChoiceKind Kind, BedPlace Bed);
