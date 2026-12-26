// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Desktop.Networking.Session;

internal enum WorldInboxEventKind : byte
{
    RebuildForRejoin = 1,
    ImportChunkDelta = 2,
    MapPropChanged = 3,
    MapStructureChanged = 4,
    ConstructionMarker = 5,
    ZoneTransfer = 6,
    ChunkAnswered = 7,
}
