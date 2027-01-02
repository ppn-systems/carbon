// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Maps.Landmarks.Places;

/// <summary>
/// The kinds of generated place that stand alone, out in the land (ADR-212) or under it (ADR-227 D12): each is marked on
/// the map once seen and found by <c>/locate</c> under its name here.
/// </summary>
public enum PlaceKind : byte
{
    /// <summary>A wayfarer inn in a land without villages.</summary>
    Inn = 0,

    /// <summary>A lighthouse with its pier on the coast (ADR-210).</summary>
    Lighthouse = 1,

    /// <summary>A hot spring in tundra or on the peaks (ADR-213).</summary>
    HotSpring = 2,

    /// <summary>A wooden wreck on the bed of the deep sea (ADR-211).</summary>
    Shipwreck = 3,

    /// <summary>A stone temple that went under the deep sea (ADR-211).</summary>
    SunkenTemple = 4,

    /// <summary>A home of those left under the ground on the Night of the Cut Ropes (ADR-227 D12).</summary>
    LeftHome = 5,

    /// <summary>A camp of miners in the underworld, with a fire and a cache (ADR-227 D12).</summary>
    MinersCamp = 6,

    /// <summary>A small temple of the Root Fire beside a way of the underworld (ADR-227 D12).</summary>
    RootTemple = 7,

    /// <summary>The great temple of the Root Fire round a lair of its keeper (ADR-227 D10, D12).</summary>
    GreatTemple = 8,
}
