// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Installer.Deployment;

/// <summary>Extracts release archives safely without path traversal.</summary>
public interface IArchiveExtractor
{
    /// <summary>Extracts <paramref name="archivePath"/> into <paramref name="destinationDir"/> while rejecting Zip-Slip entries.</summary>
    void Extract(string archivePath, string destinationDir);
}
