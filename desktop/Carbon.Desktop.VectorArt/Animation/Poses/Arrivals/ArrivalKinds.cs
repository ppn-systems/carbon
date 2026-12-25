// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Desktop.VectorArt.Animation.Poses.Arrivals;

/// <summary>The words an art file names a way with.</summary>
public static class ArrivalKinds
{
    /// <summary>Reads <paramref name="word"/>; false for a missing or unknown one.</summary>
    public static bool TryParse(string? word, out ArrivalKind kind)
    {
        (bool known, kind) = word switch
        {
            "rise" => (true, ArrivalKind.Rise),
            "leap" => (true, ArrivalKind.Leap),
            "gather" => (true, ArrivalKind.Gather),
            "burn" => (true, ArrivalKind.Burn),
            _ => (false, default),
        };
        return known;
    }
}
