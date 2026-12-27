// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;
using Carbon.Contracts.Config.ModAssets.S2C;

namespace Carbon.Desktop.Networking.Configuration;

/// <summary>
/// Opens the server's mod asset stream for one <c>FetchModAssets</c>, or returns <see langword="null"/> when no
/// connected transport is available (ADR-071).
/// </summary>
internal delegate IAsyncEnumerable<FetchModAssetsReply>? ModAssetStreamFactory(uint manifestVersion, string[] paths);
