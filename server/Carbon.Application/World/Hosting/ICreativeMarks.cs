// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;

namespace Carbon.Application.World.Hosting;

/// <summary>Remembers who plays in creative mode, so their deeds do not count. Call under the world lock.</summary>
internal interface ICreativeMarks
{
    void SetCreative(Guid characterId, bool creative);
}
