// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Contracts.Config.Documents.S2C;
using Carbon.Contracts.Config.ModAssets.C2S;
using Carbon.Contracts.Config.ModAssets.S2C;

namespace Carbon.Contracts.Config.Documents;

/// <summary>
/// Hard limits of the config sync protocol. Both sides enforce them; the server rejects requests
/// that exceed them and the client rejects manifests or chunks that exceed them.
/// </summary>
public static class ConfigProtocolLimits
{
    /// <summary>Maximum number of documents in a manifest and names in one request.</summary>
    public const int MaxDocuments = 64;

    /// <summary>Maximum length of a document name, in characters.</summary>
    public const int MaxNameLength = 64;

    /// <summary>Maximum canonical size of one document, in bytes (4 MiB).</summary>
    public const int MaxDocumentBytes = 4 * 1024 * 1024;

    /// <summary>Payload bytes carried by one <see cref="FetchConfigDocumentsReply"/> or <see cref="FetchModAssetsReply"/> chunk (16 KiB).</summary>
    public const int ChunkBytes = 16 * 1024;

    /// <summary>Maximum number of active server mods announced in a <see cref="ModAssetManifestChangedEvent"/> (ADR-071).</summary>
    public const int MaxServerMods = 64;

    /// <summary>Maximum number of synced asset files in a <see cref="ModAssetManifestChangedEvent"/> and one <see cref="FetchModAssets"/>.</summary>
    public const int MaxModAssets = 512;

    /// <summary>Maximum length of a canonical synced mod asset path (<c>&lt;modId&gt;/&lt;category&gt;/&lt;relPath&gt;</c>).</summary>
    public const int MaxAssetPathLength = 160;

    /// <summary>Maximum byte size of a single synced mod asset file (4 MiB).</summary>
    public const int MaxAssetFileBytes = 4 * 1024 * 1024;

    /// <summary>Maximum cumulative byte size of all synced mod assets on one server (32 MiB).</summary>
    public const int MaxTotalAssetBytes = 32 * 1024 * 1024;
}
