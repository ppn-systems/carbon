// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;

namespace Carbon.Configuration.Modding.Assets;

/// <summary>
/// Immutable session-scoped view of server mods and their materialized asset directories on the client (ADR-071).
/// Temporary directories on disk are cleaned up explicitly on disconnect or replacement via <see cref="CleanupSessionFiles"/>.
/// </summary>
public sealed class SyncedServerModAssets
{
    /// <summary>Initializes a new instance of the <see cref="SyncedServerModAssets"/> class.</summary>
    public SyncedServerModAssets(
        uint manifestVersion,
        IReadOnlyList<ServerModSummary> serverMods,
        string? sessionDirectory,
        IReadOnlyList<string> artDirectories,
        IReadOnlyList<string> audioDirectories,
        IReadOnlyList<string> vfxDirectories,
        IReadOnlyList<string> localizationDirectories)
    {
        this.ManifestVersion = manifestVersion;
        this.ServerMods = serverMods;
        this.SessionDirectory = sessionDirectory;
        this.ArtDirectories = artDirectories;
        this.AudioDirectories = audioDirectories;
        this.VfxDirectories = vfxDirectories;
        this.LocalizationDirectories = localizationDirectories;
    }

    /// <summary>Empty snapshot before server sync or after disconnecting.</summary>
    public static SyncedServerModAssets Empty { get; } = new(0, [], null, [], [], [], []);

    /// <summary>Server asset manifest version backing this snapshot.</summary>
    public uint ManifestVersion { get; }

    /// <summary>Active server mods in load order.</summary>
    public IReadOnlyList<ServerModSummary> ServerMods { get; }

    /// <summary>Temporary session root holding materialized assets, or <see langword="null"/> when empty.</summary>
    public string? SessionDirectory { get; }

    /// <summary>Materialized <c>assets/art</c> directories in server load order.</summary>
    public IReadOnlyList<string> ArtDirectories { get; }

    /// <summary>Materialized <c>assets/audio</c> directories in server load order.</summary>
    public IReadOnlyList<string> AudioDirectories { get; }

    /// <summary>Materialized <c>assets/vfx</c> directories in server load order.</summary>
    public IReadOnlyList<string> VfxDirectories { get; }

    /// <summary>Materialized <c>assets/localization</c> directories in server load order.</summary>
    public IReadOnlyList<string> LocalizationDirectories { get; }

    /// <summary>Deletes the temporary session directory materialized on disk for this snapshot.</summary>
    public void CleanupSessionFiles() => ModAssetBlobCache.CleanupDirectory(this.SessionDirectory);
}
