// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Installer.Catalog;

/// <summary>Immutable release archive metadata.</summary>
public sealed record ReleaseArchive(
    string FileName,
    string Url,
    string Sha256,
    long SizeBytes,
    bool RequiresApiStreamAccept = false);
