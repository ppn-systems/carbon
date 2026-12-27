// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Contracts.Config.Documents.C2S;
using Carbon.Contracts.Config.Documents.S2C;

namespace Carbon.Abstractions.Configuration;

/// <summary>
/// Server-authoritative gameplay config gateway consumed by packet handlers without coupling to
/// concrete filesystem loading or reload mechanics.
/// </summary>
public interface IGameConfigStore
{
    /// <summary>Builds a <see cref="ConfigManifestChangedEvent"/> packet describing the current config snapshot.</summary>
    /// <returns>A pooled or newly allocated <see cref="ConfigManifestChangedEvent"/> packet owned by the caller.</returns>
    ConfigManifestChangedEvent CreateManifest();

    /// <summary>
    /// Validates an untrusted client config request and streams requested documents via <paramref name="send"/>.
    /// </summary>
    /// <param name="request">Untrusted client request.</param>
    /// <param name="send">Delegate sending each packet chunk and terminator to the client.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>The request validation outcome.</returns>
    ValueTask<ConfigRequestStatus> HandleFetchConfigDocumentsAsync(
        FetchConfigDocuments request,
        Func<FetchConfigDocumentsReply, CancellationToken, ValueTask> send,
        CancellationToken cancellationToken = default);
}
