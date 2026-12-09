// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Infrastructure.Config;

/// <summary>
/// Immutable server-side mod asset file entry backing <see cref="ServerModAssetSnapshot"/> (ADR-071).
/// </summary>
internal sealed record ServerModAssetEntry(
    string WirePath,
    string ModId,
    string Category,
    ulong ContentHash,
    int ByteLength,
    byte[] RawBytes);
