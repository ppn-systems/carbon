// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Configuration.Modding;

/// <summary>What a mod pack and the folder it sits in look like on disk: file names and size limits (ADR-069, ADR-071).</summary>
public static class ModPackFormat
{
    /// <summary>Manifest filename expected inside each mod pack root.</summary>
    public const string ManifestFileName = "mod.json";

    /// <summary>Optional toggle and load-order file inside <c>mods/</c>.</summary>
    public const string ToggleFileName = "mods.json";

    /// <summary>Optional pack icon PNG filename inside each mod pack root (<c>64x64</c> recommended).</summary>
    public const string PackIconFileName = "pack.png";

    /// <summary>Maximum allowed size for <c>pack.png</c> (256 KiB).</summary>
    public const int MaxPackIconBytes = 256 * 1024;

    /// <summary>Maximum allowed total uncompressed bytes per <c>.zip</c> / <c>.cpack</c> mod archive (32 MiB).</summary>
    public const long MaxArchiveUncompressedBytes = 32L * 1024L * 1024L;

    /// <summary>Maximum allowed entries per mod archive.</summary>
    public const int MaxArchiveEntries = 512;
}
