// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Configuration.Modding.Assets;
using Carbon.Configuration.Sync;
using Carbon.Contracts.Config.ModAssets.C2S;
using Carbon.Contracts.Config.ModAssets.S2C;
using Carbon.Desktop.Networking.Session;
using Nalix.Codec.Pooling;
using Nalix.SDK.Options;
using Nalix.SDK.Transport;

namespace Carbon.Desktop.Networking.Configuration;

/// <summary>
/// Server-authoritative community mod asset sync (ADR-071): downloads only un-cached asset blobs announced in
/// <see cref="ModAssetManifestChangedEvent"/>, materializes them into a temporary session folder, and cleans them up on
/// disconnect or reload.
/// </summary>
internal sealed class SessionModAssetSync
{
    internal const int AssetSyncTimeoutMs = 30_000;

    private readonly ModAssetBlobCache _cache;
    private readonly ModAssetSyncClient _syncClient;
    private readonly ModAssetStreamFactory _openAssetStream;
    private readonly Lock _gate = new();
    private ModAssetManifestChangedEvent? _pendingManifest;
    private TaskCompletionSource<SyncedServerModAssets> _readySource = NewReadySource();
    private SyncedServerModAssets _current = SyncedServerModAssets.Empty;
    private ModAssetSyncProgress _progress = ModAssetSyncProgress.Idle;
    private int _pumpRunning;

    /// <summary>Initializes a new instance of the <see cref="SessionModAssetSync"/> class.</summary>
    public SessionModAssetSync(string cacheDirectory, ModAssetStreamFactory openAssetStream)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(cacheDirectory);
        _openAssetStream = openAssetStream ?? throw new ArgumentNullException(nameof(openAssetStream));
        _cache = new ModAssetBlobCache(cacheDirectory);
        _cache.PruneOrphanedSessions();
        _syncClient = new ModAssetSyncClient(_cache);
        _syncClient.Ready += this.OnAssetsReady;
        _syncClient.Faulted += this.OnAssetsFaulted;
        _syncClient.ProgressChanged += this.OnProgressChanged;
    }

    /// <summary>Raised on the network/worker thread whenever verified server mod assets update or clear.</summary>
    public event Action<SyncedServerModAssets>? Changed;

    /// <summary>Raised when resource-pack download progress transitions.</summary>
    public event Action<ModAssetSyncProgress>? ProgressChanged;

    /// <summary>Gets the active server-synced mod assets (or empty when offline).</summary>
    public SyncedServerModAssets Current
    {
        get
        {
            lock (_gate)
            {
                return _current;
            }
        }
    }

    /// <summary>Gets live server resource-pack download progress.</summary>
    public ModAssetSyncProgress Progress
    {
        get
        {
            lock (_gate)
            {
                return _progress;
            }
        }
    }

    /// <summary>Completes once the current server connection finishes syncing its mod assets.</summary>
    internal Task<SyncedServerModAssets> WaitForAssetsAsync(CancellationToken ct)
    {
        Task<SyncedServerModAssets> task;
        lock (_gate)
        {
            task = _readySource.Task;
        }

        return task.WaitAsync(ct);
    }

    /// <summary>Prepares a fresh completion source for a new TCP connection.</summary>
    public void ResetForNewConnection()
    {
        lock (_gate)
        {
            if (_readySource.Task.IsCompleted)
            {
                _readySource = NewReadySource();
            }

            _pendingManifest?.Dispose();
            _pendingManifest = null;
            _progress = ModAssetSyncProgress.Idle;
        }
    }

    /// <summary>Handles a server <see cref="ModAssetManifestChangedEvent"/> push on the network thread.</summary>
    public void OnAssetManifest(ModAssetManifestChangedEvent pkt)
    {
        ModAssetManifestChangedEvent copy = new()
        {
            ManifestVersion = pkt.ManifestVersion,
            ModIds = [.. pkt.ModIds ?? []],
            ModNames = [.. pkt.ModNames ?? []],
            ModVersions = [.. pkt.ModVersions ?? []],
            Paths = [.. pkt.Paths ?? []],
            ContentHashes = [.. pkt.ContentHashes ?? []],
            ByteLengths = [.. pkt.ByteLengths ?? []],
        };

        lock (_gate)
        {
            _pendingManifest?.Dispose();
            _pendingManifest = copy;
        }

        _ = this.PumpAssetSyncAsync();
    }

    /// <summary>Drops any unprocessed manifest packet.</summary>
    public void DiscardPendingManifest()
    {
        lock (_gate)
        {
            _pendingManifest?.Dispose();
            _pendingManifest = null;
            _progress = ModAssetSyncProgress.Idle;
        }
    }

    /// <summary>Clears active session-scoped server assets and deletes temporary files from disk.</summary>
    public void ClearSessionAssets()
    {
        SyncedServerModAssets previous;
        bool hadAssets;
        lock (_gate)
        {
            _pendingManifest?.Dispose();
            _pendingManifest = null;
            previous = _current;
            hadAssets = previous.ServerMods.Count > 0 || previous.SessionDirectory is not null;
            _current = SyncedServerModAssets.Empty;
            _progress = ModAssetSyncProgress.Idle;
        }

        previous.CleanupSessionFiles();
        if (hadAssets)
        {
            Changed?.Invoke(SyncedServerModAssets.Empty);
        }
    }

    /// <summary>Production <see cref="ModAssetStreamFactory"/> streaming chunks over a connected TCP session.</summary>
    public static IAsyncEnumerable<FetchModAssetsReply>? OpenTcpStream(TcpSession? tcp, uint manifestVersion, string[] paths) =>
        tcp is { IsConnected: true } connected ? StreamOverTcpAsync(connected, manifestVersion, paths) : null;

    private static async IAsyncEnumerable<FetchModAssetsReply> StreamOverTcpAsync(TcpSession tcp, uint manifestVersion, string[] paths)
    {
        RequestOptions reqOpts = RequestOptions.Default.WithTimeout(AssetSyncTimeoutMs).WithEncrypt(tcp.State.EncryptionEnabled);
        using PacketScope<FetchModAssets> lease = PacketFactory<FetchModAssets>.Acquire();
        lease.Value.ManifestVersion = manifestVersion;
        lease.Value.Paths = paths;
        await foreach (FetchModAssetsReply chunk in tcp.StreamAnsweredAsync<FetchModAssetsReply>(lease.Value, reqOpts, CancellationToken.None).ConfigureAwait(false))
        {
            yield return chunk;
        }
    }

    private static TaskCompletionSource<SyncedServerModAssets> NewReadySource() =>
        new(TaskCreationOptions.RunContinuationsAsynchronously);

    private async Task PumpAssetSyncAsync()
    {
        if (Interlocked.Exchange(ref _pumpRunning, 1) != 0)
        {
            return;
        }

        try
        {
            while (this.TakePendingManifest() is ModAssetManifestChangedEvent manifest)
            {
                string[] paths;
                using (manifest)
                {
                    paths = _syncClient.HandleManifest(manifest);
                }

                while (paths.Length > 0 && !this.HasPendingManifest())
                {
                    if (_openAssetStream(_syncClient.ManifestVersion, paths) is not { } stream)
                    {
                        return;
                    }

                    paths = await this.DownloadAssetChunksAsync(stream).ConfigureAwait(false);
                }
            }
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            await Console.Error.WriteLineAsync($"[ModAssets] {ex.Message}").ConfigureAwait(false);
            this.OnAssetsFaulted("mod_asset_sync_failed");
        }
        finally
        {
            _ = Interlocked.Exchange(ref _pumpRunning, 0);
            if (this.HasPendingManifest())
            {
                _ = this.PumpAssetSyncAsync();
            }
        }
    }

    private async Task<string[]> DownloadAssetChunksAsync(IAsyncEnumerable<FetchModAssetsReply> stream)
    {
        string[] retry = [];
        bool sawEndOfStream = false;
        await foreach (FetchModAssetsReply chunk in stream.ConfigureAwait(false))
        {
            sawEndOfStream |= chunk.IsEndOfStream;
            string[] again = _syncClient.HandleChunk(chunk);
            if (again.Length > 0)
            {
                retry = again;
            }
        }

        if (!sawEndOfStream && _syncClient.State == ConfigSyncState.Downloading)
        {
            using FetchModAssetsReply end = new() { IsEndOfStream = true, IsTerminator = true };
            retry = _syncClient.HandleChunk(end);
        }

        return retry;
    }

    private ModAssetManifestChangedEvent? TakePendingManifest()
    {
        lock (_gate)
        {
            ModAssetManifestChangedEvent? manifest = _pendingManifest;
            _pendingManifest = null;
            return manifest;
        }
    }

    private bool HasPendingManifest()
    {
        lock (_gate)
        {
            return _pendingManifest is not null;
        }
    }

    private void OnAssetsReady(SyncedServerModAssets assets)
    {
        SyncedServerModAssets previous;
        lock (_gate)
        {
            previous = _current;
            _current = assets;
            if (!_readySource.TrySetResult(assets))
            {
                _readySource = NewReadySource();
                _ = _readySource.TrySetResult(assets);
            }
        }

        if (!string.Equals(previous.SessionDirectory, assets.SessionDirectory, StringComparison.Ordinal))
        {
            previous.CleanupSessionFiles();
        }

        Changed?.Invoke(assets);
    }

    private void OnAssetsFaulted(string reason)
    {
        lock (_gate)
        {
            _progress = new ModAssetSyncProgress(false, _progress.CompletedFiles, _progress.TotalFiles, _progress.DownloadedBytes, _progress.TotalBytes, reason);
            _ = _readySource.TrySetException(new InvalidOperationException(reason));
        }

        ProgressChanged?.Invoke(this.Progress);
    }

    private void OnProgressChanged(ModAssetSyncProgress progress)
    {
        lock (_gate)
        {
            _progress = progress;
        }

        ProgressChanged?.Invoke(progress);
    }
}
