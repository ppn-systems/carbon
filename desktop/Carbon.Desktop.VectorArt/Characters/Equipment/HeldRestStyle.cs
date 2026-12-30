// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Desktop.VectorArt.Characters.Equipment;

/// <summary>How a held item is carried when it is not swung.</summary>
internal enum HeldRestStyle : byte
{
    /// <summary>In the hand at the item's own rest angle.</summary>
    Free,

    /// <summary>Grip in the hand, blade up and forward; on the back when seen from behind.</summary>
    Sword,

    /// <summary>On the shoulder, head behind the hero's head.</summary>
    Shoulder,

    /// <summary>Upright.</summary>
    Staff,

    /// <summary>At the side, nearly upright.</summary>
    Bow,

    /// <summary>Over the shoulder, tip up and behind.</summary>
    Rod,
}
