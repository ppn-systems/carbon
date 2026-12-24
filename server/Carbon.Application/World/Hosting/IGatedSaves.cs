// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

namespace Carbon.Application.World.Hosting;

/// <summary>Saves everything unsaved in one pass and returns what failed. Call with the hunt gate held, not the world lock.</summary>
internal interface IGatedSaves
{
    Task<List<Exception>?> SaveRowsGatedAsync(CancellationToken ct);
}
