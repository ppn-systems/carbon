// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Desktop.VectorArt.Animation.Compiled;

/// <summary>The seven builds a rig can name (<c>build</c>, ADR-179); each lends its gestures and its weight.</summary>
public enum BuildKind : byte
{
    /// <summary>Two arms and two legs.</summary>
    Person = 0,

    /// <summary>Large and slow: golems, giants, titans.</summary>
    Giant = 1,

    /// <summary>Four legs.</summary>
    Beast = 2,

    /// <summary>Low and many-legged.</summary>
    Crawler = 3,

    /// <summary>Held in the air by wings or by nothing at all.</summary>
    Flyer = 4,

    /// <summary>Lives in water, or moves as if it did.</summary>
    Swimmer = 5,

    /// <summary>No bones to speak of.</summary>
    Ooze = 6,
}
