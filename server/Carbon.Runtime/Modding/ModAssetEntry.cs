// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Runtime.Modding;

/// <summary>
/// Immutable server-side mod asset file entry backing <see cref="ModAssetSnapshot"/> (ADR-071).
/// </summary>
internal sealed record ModAssetEntry(
    string WirePath,
    string ModId,
    string Category,
    ulong ContentHash,
    int ByteLength,
    byte[] RawBytes);
