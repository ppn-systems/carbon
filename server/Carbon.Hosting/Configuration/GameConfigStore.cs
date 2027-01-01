// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Frozen;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Abstractions.Configuration;
using Carbon.Abstractions.Modding;
using Carbon.Configuration;
using Carbon.Configuration.Catalog;
using Carbon.Configuration.Modding;
using Carbon.Contracts.Config.Documents.C2S;
using Carbon.Contracts.Config.Documents.S2C;
using Carbon.Contracts.Config.ModAssets.C2S;
using Carbon.Contracts.Config.ModAssets.S2C;

using Carbon.Hosting.Configuration.Reload;
using Carbon.Hosting.Configuration.Snapshots;
using Carbon.Hosting.Configuration.Streaming;
using Carbon.Hosting.Modding;

namespace Carbon.Hosting.Configuration;
/// <summary>
/// Thread-safe, transactional owner of the authoritative server config &amp; mod asset snapshot and reload pipeline
/// (ADR-014, ADR-069, ADR-071).
/// </summary>
public sealed class GameConfigStore : IGameConfigStore, IModCatalog, IServerModAssetStore
{
    /// <summary>File pattern of config documents.</summary>
    public const string SearchPattern = "*.json";

    private readonly Lock _reloadGate = new();
    private readonly List<Func<ConfigManifestChange, ConfigCatalog, Action>> _reloadSteps = [];
    private readonly List<Func<IReadOnlyList<ModPack>, Action>> _modReloadSteps = [];
    private readonly FrozenSet<string> _serverOnly;
    private readonly FrozenSet<string> _operatorOnly;
    private readonly IModSource? _modSource;
    private readonly Action<IDictionary<string, byte[]>>? _rewrite;
    private volatile ConfigSnapshot _snapshot;

    private GameConfigStore(
        string directory,
        string? modsDirectory,
        IModSource? modSource,
        ConfigSnapshot snapshot,
        FrozenSet<string> serverOnly,
        FrozenSet<string> operatorOnly,
        Action<IDictionary<string, byte[]>>? rewrite = null)
    {
        _rewrite = rewrite;
        this.Directory = directory;
        this.ModsDirectory = modsDirectory;
        _modSource = modSource;
        _snapshot = snapshot;
        _serverOnly = serverOnly;
        _operatorOnly = operatorOnly;
    }

    /// <summary>Raised after a reload that changed the manifest.</summary>
    public event Action<ConfigManifestChange>? ManifestChanged;

    /// <summary>Raised after a reload that changed active server mods or synced mod assets (ADR-071).</summary>
    public event Action<ServerModAssetReloadOutcome>? AssetManifestChanged;

    /// <summary>Gets the absolute config directory.</summary>
    public string Directory { get; }

    /// <summary>Gets the resolved community mod packs directory, if configured.</summary>
    public string? ModsDirectory { get; }

    /// <summary>Gets active discovered community mod packs applied on top of base config (ADR-069).</summary>
    public IReadOnlyList<ModPack> LoadedMods => _snapshot.Mods;

    /// <summary>Gets the mod overlays left out because the document is the operator's own.</summary>
    public IReadOnlyList<string> IgnoredOverlays => _snapshot.IgnoredOverlays;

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
    /// <param name="operatorDocuments">Documents of the operator: a mod's overlay of one is left out.</param>
    /// <param name="rewrite">
    /// Changes the merged documents before they are hashed and sent, at the load and at every reload (ADR-202 D2).
    /// </param>
    /// <returns>The loaded store.</returns>
    /// <exception cref="InvalidDataException">Thrown when a file or mod overlay is invalid.</exception>
    public static GameConfigStore Load(
        string directory,
        IEnumerable<string>? serverOnlyDocuments = null,
        string? modsDirectory = null,
        IModSource? modSource = null,
        IEnumerable<string>? operatorDocuments = null,
        Action<IDictionary<string, byte[]>>? rewrite = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(directory);
        string full = Path.GetFullPath(directory);
        string? fullMods = string.IsNullOrWhiteSpace(modsDirectory) ? null : Path.GetFullPath(modsDirectory);
        IModSource? effectiveSource = modSource ?? (fullMods is not null ? new DirectoryModSource(fullMods) : null);

        FrozenSet<string> operatorOnly = (operatorDocuments ?? []).ToFrozenSet(StringComparer.Ordinal);
        return new GameConfigStore(
            full,
            fullMods,
            effectiveSource,
            ConfigSnapshotBuilder.Build(full, effectiveSource, operatorOnly, previous: null, rewrite),
            (serverOnlyDocuments ?? []).ToFrozenSet(StringComparer.Ordinal),
            operatorOnly,
            rewrite);
    }

    /// <summary>
    /// Registers a reload step for a server domain built from config, so a reload swaps the served manifest and the
    /// running tables together.
    /// </summary>
    public void AddReloadStep(Func<ConfigManifestChange, ConfigCatalog, Action> prepare)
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
        new(string.Empty, null, null, new ConfigSnapshot([], new ConfigCatalog(1, []), [], ModAssetSnapshot.Empty), FrozenSet<string>.Empty, FrozenSet<string>.Empty);

    /// <summary>
    /// Re-reads the config directory, mod scripts, and mod assets atomically. Prepares all domain/mod reload steps
    /// before swapping snapshots and notifies connected clients for changed manifests (ADR-014, ADR-071).
    /// </summary>
    /// <returns>
    /// Taken, or refused with the file and the reason. No failure of the files is thrown: one unreadable file must not
    /// end a running server.
    /// </returns>
    public ConfigReloadOutcome Reload()
    {
        List<Exception> faults = [];
        ConfigManifestChange outcome;
        ServerModAssetReloadOutcome? assetOutcome = null;
        lock (_reloadGate)
        {
            ConfigSnapshot previous = _snapshot;
            ConfigSnapshot next;
            List<Action> commits;
            ConfigManifestChange? diff = null;
            try
            {
                next = ConfigSnapshotBuilder.Build(this.Directory, _modSource, _operatorOnly, previous, _rewrite);
                diff = ConfigSnapshotBuilder.DiffDocuments(previous, next);
                commits = this.Prepare(diff, next);
            }
            catch (Exception ex) when (ex is not OutOfMemoryException)
            {
                return new ConfigReloadOutcome(
                    new ConfigManifestChange(previous.Catalog.ManifestVersion, [], []), RefusalOf(ex, diff), faults);
            }

            outcome = diff;
            for (int i = 0; i < commits.Count; i++)
            {
                RunGuarded(commits[i], faults);
            }

            _snapshot = next;
            if (next.AssetsChangedSincePrevious)
            {
                assetOutcome = new ServerModAssetReloadOutcome(
                    next.Assets.ManifestVersion,
                    next.Assets.ServerMods,
                    next.Assets.Entries.Length);
            }
        }

        if (outcome.HasChanges)
        {
            RunGuarded(() => ManifestChanged?.Invoke(outcome), faults);
        }

        if (assetOutcome is not null)
        {
            RunGuarded(() => AssetManifestChanged?.Invoke(assetOutcome), faults);
        }

        return new ConfigReloadOutcome(outcome, null, faults);
    }

    private List<Action> Prepare(ConfigManifestChange diff, ConfigSnapshot next)
    {
        List<Action> commits = new(_reloadSteps.Count + _modReloadSteps.Count);
        if (diff.HasChanges)
        {
            for (int i = 0; i < _reloadSteps.Count; i++)
            {
                commits.Add(_reloadSteps[i](diff, next.Catalog));
            }
        }

        if (diff.HasChanges || next.ModsChangedSincePrevious || next.AssetsChangedSincePrevious)
        {
            for (int i = 0; i < _modReloadSteps.Count; i++)
            {
                commits.Add(_modReloadSteps[i](next.Mods));
            }
        }

        return commits;
    }

    // A step's loaders do not all say which document they read; the documents that changed are then the ones to look at.
    private static ConfigReloadRefusal RefusalOf(Exception failure, ConfigManifestChange? diff)
    {
        string file = RefusedConfigFile.NameIn(failure)
            ?? (diff is { HasChanges: true } ? string.Join(", ", [.. diff.Changed.Select(Named), .. diff.Removed.Select(Named)]) : "config");
        return new ConfigReloadRefusal(file, failure.Message.ReplaceLineEndings(" "));

        static string Named(string document) => document + ".json";
    }

    private static void RunGuarded(Action swap, List<Exception> faults)
    {
        try
        {
            swap();
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            faults.Add(ex);
        }
    }

    /// <summary>Creates the manifest packet of the current snapshot. The caller sends and disposes it.</summary>
    public ConfigManifestChangedEvent CreateManifest() => ConfigDocumentStreamer.CreateManifest(_snapshot, _serverOnly);

    /// <inheritdoc/>
    public ValueTask<ConfigRequestStatus> HandleFetchConfigDocumentsAsync(
        FetchConfigDocuments request,
        Func<FetchConfigDocumentsReply, CancellationToken, ValueTask> send,
        CancellationToken cancellationToken = default) =>
        ConfigDocumentStreamer.HandleFetchConfigDocumentsAsync(_snapshot, _serverOnly, request, send, cancellationToken);

    /// <inheritdoc/>
    public ModAssetManifestChangedEvent CreateAssetManifest() => ModAssetStreamer.CreateManifest(_snapshot.Assets);

    /// <inheritdoc/>
    public ValueTask<ConfigRequestStatus> HandleFetchModAssetsAsync(
        FetchModAssets request,
        Func<FetchModAssetsReply, CancellationToken, ValueTask> send,
        CancellationToken cancellationToken = default) =>
        ModAssetStreamer.HandleFetchModAssetsAsync(_snapshot.Assets, request, send, cancellationToken);
}
