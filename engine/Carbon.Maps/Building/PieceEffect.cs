// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Maps.Building;

// What a BuildingGrid tells a change to.
internal enum PieceEffect
{
    // Durability only: nothing that is derived from the piece moves.
    Health,

    // A door swung or a furnace lit: the piece stands where it stood.
    State,

    // A piece came, went or fell: rooms, roofs and the joints of the walls beside it may change.
    Shape,
}
