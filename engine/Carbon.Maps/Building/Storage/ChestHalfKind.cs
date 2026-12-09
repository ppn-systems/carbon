// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Maps.Building.Storage;

/// <summary>Which half of a single or double storage chest a world tile occupies.</summary>
public enum ChestHalfKind : byte
{
    /// <summary>Standalone 27-slot chest.</summary>
    Standalone = 0,

    /// <summary>West half (slots <c>0..26</c>) of an East–West 54-slot double chest.</summary>
    HorizontalLeft = 1,

    /// <summary>East half (slots <c>27..53</c>) of an East–West 54-slot double chest.</summary>
    HorizontalRight = 2,

    /// <summary>North half (slots <c>0..26</c>) of a North–South 54-slot double chest.</summary>
    VerticalTop = 3,

    /// <summary>South half (slots <c>27..53</c>) of a North–South 54-slot double chest.</summary>
    VerticalBottom = 4,
}
