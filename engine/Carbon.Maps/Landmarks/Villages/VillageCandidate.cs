// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Maps.Settlements;

namespace Carbon.Maps.Landmarks.Villages;

/// <summary>
/// A place a building could stand along a street: its plot, the step before its door, where its path meets the street, its
/// score (lower is better) and the order it was listed in, which breaks ties and feeds the noise.
/// </summary>
internal readonly record struct VillageCandidate(VillagePlot Plot, int FrontX, int FrontY, float StreetX, float StreetY, float Score, int Index);
