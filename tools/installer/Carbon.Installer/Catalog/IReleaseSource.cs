// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

namespace Carbon.Installer.Catalog;

/// <summary>Discovers installable Carbon Desktop releases.</summary>
public interface IReleaseSource
{
    /// <summary>Fetches available release entries ordered from recommended to fallback.</summary>
    Task<IReadOnlyList<ReleaseEntry>> FetchReleasesAsync(CancellationToken cancellationToken);
}
