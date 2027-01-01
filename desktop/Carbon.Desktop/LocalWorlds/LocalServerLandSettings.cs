// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.IO;
using Carbon.App.Abstractions.Configuration.Launch;
using Carbon.App.Abstractions.Singleplayer;
using Carbon.Configuration.Merging;
using Carbon.Configuration.Modding;
using Carbon.Maps.Generators;
using Carbon.Maps.Worlds;
using Carbon.Primitives.IO;

namespace Carbon.Desktop.LocalWorlds;

/// <summary>
/// Reads <c>worlds.json</c> where the local host will read it, the overlays of the mods it will load included, so that
/// the land shown ahead is the land the host makes (ADR-064, ADR-069).
/// </summary>
internal sealed class LocalServerLandSettings : ILandSettings
{
    private const string WorldsFile = "worlds.json";

    private readonly PathOptions _options;
    private readonly string _baseDirectory;

    public LocalServerLandSettings(PathOptions options)
        : this(options, AppContext.BaseDirectory)
    {
    }

    internal LocalServerLandSettings(PathOptions options, string baseDirectory)
    {
        _options = options ?? throw new ArgumentNullException(nameof(options));
        _baseDirectory = baseDirectory;
    }

    /// <inheritdoc/>
    public WorldGenerationConfig? Below(ulong seed)
    {
        try
        {
            return LandBelow.Settings(this.Worlds(), seed);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidDataException)
        {
            Console.Error.WriteLine($"[Worlds] The land cannot be shown: {ex.Message}");
            return null;
        }
    }

    private WorldTemplateCatalog Worlds()
    {
        string? binary = LocalServerLocator.ResolveHostBinary(_options.HostBinaryPath, _baseDirectory);
        string hostDirectory = (binary is null ? null : Path.GetDirectoryName(binary)) ?? _baseDirectory;
        string workingDirectory = binary is null ? _baseDirectory : LocalServerLocator.ResolveWorkingDirectory(_baseDirectory, binary);
        string? configDirectory = Environment.GetEnvironmentVariable("CARBON_CONFIG_DIR")
            ?? ConfigDirectoryLocator.Find(hostDirectory, WorldsFile)
            ?? ConfigDirectoryLocator.Find(workingDirectory, WorldsFile);
        if (configDirectory is null)
        {
            return WorldTemplateCatalog.LoadEmbedded();
        }

        byte[] document = File.ReadAllBytes(Path.Combine(configDirectory, WorldsFile));
        if (this.ModsDirectory(hostDirectory, workingDirectory, configDirectory) is { } mods)
        {
            foreach (ModPack mod in new DirectoryModSource(mods).Discover())
            {
                string overlay = Path.Combine(mod.RootDirectory, "config", WorldsFile);
                if (File.Exists(overlay))
                {
                    document = ConfigJsonMerger.Merge(document, File.ReadAllBytes(overlay), "worlds");
                }
            }
        }

        return WorldTemplateCatalog.LoadFromJson(document);
    }

    // The client hands the host the folder it found; when it found none, the host looks beside itself.
    private string? ModsDirectory(string hostDirectory, string workingDirectory, string configDirectory)
    {
        if (_options.ResolveEffectiveModsDirectory() is { } chosen)
        {
            return chosen;
        }

        string?[] places = [hostDirectory, workingDirectory, Directory.GetParent(configDirectory)?.Parent?.FullName];
        foreach (string? place in places)
        {
            if (place is not null && Path.Combine(place, ModDirectoryLocator.DefaultFolderName) is var mods && Directory.Exists(mods))
            {
                return mods;
            }
        }

        return null;
    }
}
