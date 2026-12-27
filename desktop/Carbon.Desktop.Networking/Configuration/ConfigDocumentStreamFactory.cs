// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;
using Carbon.Contracts.Config.Documents.S2C;

namespace Carbon.Desktop.Networking.Configuration;

/// <summary>
/// Opens the server's document stream for one config request, or returns <see langword="null"/> when there is no
/// connected transport to ask (the sync then waits for the next connection's manifest).
/// </summary>
/// <param name="manifestVersion">The manifest version the requested documents belong to.</param>
/// <param name="names">The documents to download.</param>
internal delegate IAsyncEnumerable<FetchConfigDocumentsReply>? ConfigDocumentStreamFactory(uint manifestVersion, string[] names);
