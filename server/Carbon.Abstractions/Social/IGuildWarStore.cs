// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

namespace Carbon.Abstractions.Social;

/// <summary>Saved guild war results and renown (ADR-097 D9). A war in progress is never saved.</summary>
public interface IGuildWarStore
{
    /// <summary>Gets the wars that ended at or after <paramref name="sinceUnixMs"/>.</summary>
    Task<IReadOnlyList<GuildWarResultRecord>> LoadResultsSinceAsync(long sinceUnixMs, CancellationToken ct = default);

    /// <summary>Saves a result and adds its renown to both guilds, in one transaction.</summary>
    Task SaveResultAsync(GuildWarResultRecord result, CancellationToken ct = default);
}
