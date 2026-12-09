// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Frozen;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Abstractions.Configuration;
using Carbon.Abstractions.Modding;
using Carbon.Configuration;
using Carbon.Configuration.Catalog;
using Carbon.Configuration.Modding;
using Carbon.Contracts.Config.C2S;
using Carbon.Contracts.Config.S2C;

namespace Carbon.Infrastructure.Config;

/// <summary>
/// Thread-safe, transactional owner of the authoritative server config &amp; mod asset snapshot and reload pipeline
/// (ADR-014, ADR-069, ADR-071).
/// </summary>
public sealed class GameConfigStore : IGameConfigStore, IModCatalog, IServerModAssetStore
{
    /// <summary>File pattern of config documents.</summary>
    public const string SearchPattern = "*.json";

    private readonly Lock _reloadGate = new();
    private readonly List<Func<ConfigReloadOutcome, ConfigCatalog, Action>> _reloadSteps = [];
    private readonly List<Func<IReadOnlyList<ModPack>, Action>> _modReloadSteps = [];
    private readonly FrozenSet<string> _serverOnly;
    private readonly IModSource? _modSource;
    private volatile ConfigDocumentSnapshot _snapshot;

    private GameConfigStore(
        string directory,
        string? modsDirectory,
        IModSource? modSource,
        ConfigDocumentSnapshot snapshot,
        FrozenSet<string> serverOnly)
    {
        this.Directory = directory;
        this.ModsDirectory = modsDirectory;
        _modSource = modSource;
        _snapshot = snapshot;
        _serverOnly = serverOnly;
    }

    /// <summary>Raised after a reload that changed the manifest.</summary>
    public event Action<ConfigReloadOutcome>? ManifestChanged;

    /// <summary>Raised after a reload that changed active server mods or synced mod assets (ADR-071).</summary>
    public event Action<ServerModAssetReloadOutcome>? AssetManifestChanged;

    /// <summary>Gets the absolute config directory.</summary>
    public string Directory { get; }

    /// <summary>Gets the resolved community mod packs directory, if configured.</summary>
    public string? ModsDirectory { get; }

    /// <summary>Gets active discovered community mod packs applied on top of base config (ADR-069).</summary>
    public IReadOnlyList<ModPack> LoadedMods => _snapshot.Mods;

    /// <summary>Gets the current manifest version.</summary>
    public uint ManifestVersion => _snapshot.Catalog.ManifestVersion;

    /// <summary>Gets every current document entry (server-only ones included), ordered by name.</summary>
    public IReadOnlyList<ConfigManifestEntry> Entries => _snapshot.Entries;

    /// <summary>Gets the current documents, for server-side domain loaders.</summary>
    public ConfigCatalog Catalog => _snapshot.Catalog;

    /// <summary>Loads the config directory (and optional community mod packs). Fails fast: the server must not start with broken config.</summary>
    /// <param name="directory">Config directory (normally <c>resources/config</c>).</param>
    /// <param name="serverOnlyDocuments">Documents loaded for the server but never sent to clients.</param>
    /// <param name="modsDirectory">Optional community mod packs directory (ADR-069).</param>
    /// <param name="modSource">Optional injected mod pack source (defaults to scanning <paramref name="modsDirectory"/>).</param>
    /// <returns>The loaded store.</returns>
    /// <exception cref="InvalidDataException">Thrown when a file or mod overlay is invalid.</exception>
    public static GameConfigStore Load(
        string directory,
        IEnumerable<string>? serverOnlyDocuments = null,
        string? modsDirectory = null,
        IModSource? modSource = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(directory);
        string full = Path.GetFullPath(directory);
        string? fullMods = string.IsNullOrWhiteSpace(modsDirectory) ? null : Path.GetFullPath(modsDirectory);
        IModSource? effectiveSource = modSource ?? (fullMods is not null ? new DirectoryModSource(fullMods) : null);

        return new GameConfigStore(
            full,
            fullMods,
            effectiveSource,
            ConfigSnapshotBuilder.Build(full, effectiveSource, previous: null),
            (serverOnlyDocuments ?? []).ToFrozenSet(StringComparer.Ordinal));
    }

    /// <summary>
    /// Registers a reload step for a server domain built from config, so a reload swaps the served manifest and the
    /// running tables together.
    /// </summary>
    public void AddReloadStep(Func<ConfigReloadOutcome, ConfigCatalog, Action> prepare)
    {
        ArgumentNullException.ThrowIfNull(prepare);
        lock (_reloadGate)
        {
            _reloadSteps.Add(prepare);
        }
    }

    /// <summary>
    /// Registers a reload step for mod runtimes (scripts, dynamic commands) prepared transactionally on every
    /// <see cref="Reload"/> when active mods/scripts change (ADR-071).
    /// </summary>
    public void AddModReloadStep(Func<IReadOnlyList<ModPack>, Action> prepare)
    {
        ArgumentNullException.ThrowIfNull(prepare);
        lock (_reloadGate)
        {
            _modReloadSteps.Add(prepare);
        }
    }

    /// <summary>Creates a store with no documents and no directory (for hosts or tests without gameplay config).</summary>
    public static GameConfigStore CreateEmpty() =>
        new(string.Empty, null, null, new ConfigDocumentSnapshot([], new ConfigCatalog(1, []), [], ServerModAssetSnapshot.Empty), FrozenSet<string>.Empty);

    /// <summary>
    /// Re-reads the config directory, mod scripts, and mod assets atomically. Prepares all domain/mod reload steps
    /// before swapping snapshots and notifies connected clients for changed manifests (ADR-014, ADR-071).
    /// </summary>
    public ConfigReloadOutcome Reload()
    {
        ConfigReloadOutcome result;
        bool notifyConfigChanged = false;
        bool notifyAssetsChanged = false;
        ServerModAssetReloadOutcome? assetOutcome = null;
        lock (_reloadGate)
        {
            ConfigDocumentSnapshot previous = _snapshot;
            ConfigDocumentSnapshot next = ConfigSnapshotBuilder.Build(this.Directory, _modSource, previous);
            result = ConfigSnapshotBuilder.DiffDocuments(previous, next);
            bool modsOrAssetsChanged = next.ModsChangedSincePrevious || next.AssetsChangedSincePrevious;
            if (!result.HasChanges && !modsOrAssetsChanged)
            {
                return result;
            }

            List<Action> commits = new(_reloadSteps.Count + _modReloadSteps.Count);
            if (result.HasChanges)
            {
                for (int i = 0; i < _reloadSteps.Count; i++)
                {
                    commits.Add(_reloadSteps[i](result, next.Catalog));
                }
            }

            if (modsOrAssetsChanged || result.HasChanges)
            {
                for (int i = 0; i < _modReloadSteps.Count; i++)
                {
                    commits.Add(_modReloadSteps[i](next.Mods));
                }
            }

            for (int i = 0; i < commits.Count; i++)
            {
                commits[i]();
            }

            _snapshot = next;
            notifyConfigChanged = result.HasChanges;
            if (next.AssetsChangedSincePrevious)
            {
                notifyAssetsChanged = true;
                assetOutcome = new ServerModAssetReloadOutcome(
                    next.Assets.ManifestVersion,
                    next.Assets.ServerMods,
                    next.Assets.Entries.Length);
            }
        }

        if (notifyConfigChanged)
        {
            ManifestChanged?.Invoke(result);
        }

        if (notifyAssetsChanged && assetOutcome is not null)
        {
            AssetManifestChanged?.Invoke(assetOutcome);
        }

        return result;
    }

    /// <summary>Creates the manifest packet of the current snapshot. The caller sends and disposes it.</summary>
    public ConfigManifest CreateManifest() => ConfigDocumentStreamer.CreateManifest(_snapshot, _serverOnly);

    /// <inheritdoc/>
    public ValueTask<ConfigRequestStatus> HandleRequestAsync(
        ConfigRequest request,
        Func<ConfigDocument, CancellationToken, ValueTask> send,
        CancellationToken cancellationToken = default) =>
        ConfigDocumentStreamer.HandleRequestAsync(_snapshot, _serverOnly, request, send, cancellationToken);

    /// <inheritdoc/>
    public ModAssetManifest CreateAssetManifest() => ServerModAssetStreamer.CreateManifest(_snapshot.Assets);

    /// <inheritdoc/>
    public ValueTask<ConfigRequestStatus> HandleAssetRequestAsync(
        ModAssetRequest request,
        Func<ModAssetChunk, CancellationToken, ValueTask> send,
        CancellationToken cancellationToken = default) =>
        ServerModAssetStreamer.HandleRequestAsync(_snapshot.Assets, request, send, cancellationToken);
}
