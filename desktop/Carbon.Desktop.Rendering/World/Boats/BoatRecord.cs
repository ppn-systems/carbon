// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.VectorArt.Compiled;

namespace Carbon.Desktop.Rendering.World.Boats;

/// <summary>What a boat has done lately, as far as this client has seen it.</summary>
/// <param name="Distance">World units rowed or sailed.</param>
/// <param name="Underway">0 at rest to 1 under way.</param>
/// <param name="StartAge">Seconds since it set off, or negative.</param>
/// <param name="StopAge">Seconds since it stopped, or negative.</param>
/// <param name="TurnAge">Seconds since it turned, or negative.</param>
/// <param name="TurnSide">1 for the last turn to starboard, -1 to port.</param>
/// <param name="Boat">The boat aboard, or the one just left.</param>
/// <param name="ChangeAge">Seconds since somebody got in or out, or negative.</param>
/// <param name="Leaving">Whether that change was getting out.</param>
internal readonly record struct BoatRecord(
    float Distance,
    float Underway,
    float StartAge,
    float StopAge,
    float TurnAge,
    float TurnSide,
    CompiledRideArt? Boat,
    float ChangeAge,
    bool Leaving);
