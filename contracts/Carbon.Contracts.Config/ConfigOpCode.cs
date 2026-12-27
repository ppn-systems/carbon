// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Contracts.Config;

/// <summary>
/// Opcodes of the config sync module, band <c>0x1000-0x1FFF</c> (ADR-191 D2): a request is even, the packet that answers only it is the
/// request + 1, and everything else the server sends starts at the band + <c>0x800</c>.
/// </summary>
public static class ConfigOpCode
{
    // ── Documents ───────────────────────────────────────────────────────────────
    // The configuration documents the server holds for every client.

    /// <summary>Client asks for the documents whose cached hash does not match the manifest.</summary>
    public const ushort FetchConfigDocuments = 0x1000;

    /// <summary>One chunk of a config document in a stream response to <see cref="FetchConfigDocuments"/>.</summary>
    public const ushort FetchConfigDocumentsReply = 0x1001;

    /// <summary>Server announces every config document with its content hash.</summary>
    public const ushort ConfigManifestChangedEvent = 0x1800;

    // ── ModAssets ───────────────────────────────────────────────────────────────
    // The asset files of the mods a server runs.

    /// <summary>Client asks for missing or stale server mod asset files announced by <see cref="ModAssetManifestChangedEvent"/> (ADR-071).</summary>
    public const ushort FetchModAssets = 0x1020;

    /// <summary>One chunk of a server mod asset file in a stream response to <see cref="FetchModAssets"/> (ADR-071).</summary>
    public const ushort FetchModAssetsReply = 0x1021;

    /// <summary>Server announces active server mods and their synced asset files with content hashes (ADR-071).</summary>
    public const ushort ModAssetManifestChangedEvent = 0x1820;
}
