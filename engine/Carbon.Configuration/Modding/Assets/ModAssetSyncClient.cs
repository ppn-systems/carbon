// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using Carbon.Configuration.Sync;
using Carbon.Contracts.Config.ModAssets.S2C;

namespace Carbon.Configuration.Modding.Assets;

/// <summary>
/// Transport-agnostic client state machine synchronizing server mod asset manifests against a
/// content-addressed <see cref="ModAssetBlobCache"/> (ADR-071).
/// </summary>
public sealed class ModAssetSyncClient
{
    private readonly ModAssetBlobCache _cache;
    private readonly int _maxAttemptsPerAsset;
    private readonly Dictionary<string, PendingAsset> _pending = new(StringComparer.Ordinal);
    private readonly Dictionary<string, byte[]> _verified = new(StringComparer.Ordinal);
    private ServerModSummary[] _mods = [];
    private ModAssetManifestEntry[] _entries = [];
    private long _totalBytes;
    private long _downloadedBytes;
    private int _completedFiles;

    /// <summary>Initializes a new instance of the <see cref="ModAssetSyncClient"/> class.</summary>
    public ModAssetSyncClient(ModAssetBlobCache cache, int maxAttemptsPerAsset = 3)
    {
        ArgumentNullException.ThrowIfNull(cache);
        ArgumentOutOfRangeException.ThrowIfLessThan(maxAttemptsPerAsset, 1);
        _cache = cache;
        _maxAttemptsPerAsset = maxAttemptsPerAsset;
    }

    /// <summary>Raised when all server mod assets for the active manifest are verified and materialized.</summary>
    public event Action<SyncedServerModAssets>? Ready;

    /// <summary>Raised when sync fails validation or exceeds retry attempts.</summary>
    public event Action<string>? Faulted;

    /// <summary>Raised whenever active download progress transitions.</summary>
    public event Action<ModAssetSyncProgress>? ProgressChanged;

    /// <summary>Current sync state.</summary>
    public ConfigSyncState State { get; private set; }

    /// <summary>Current resource-pack transfer progress.</summary>
    public ModAssetSyncProgress Progress { get; private set; }

    /// <summary>Manifest version currently tracked.</summary>
    public uint ManifestVersion { get; private set; }

    /// <summary>Reason of the most recent fault, if any.</summary>
    public string? FaultReason { get; private set; }

    /// <summary>Processes an inbound <see cref="ModAssetManifestChangedEvent"/> and returns asset paths to request.</summary>
    public string[] HandleManifest(ModAssetManifestChangedEvent manifest)
    {
        ArgumentNullException.ThrowIfNull(manifest);

        _pending.Clear();
        _verified.Clear();

        if (!ModAssetManifestParser.TryParse(manifest, out ServerModSummary[]? mods, out ModAssetManifestEntry[]? entries, out string? error))
        {
            this.Fault(error);
            return [];
        }

        _mods = mods;
        _entries = entries;
        this.ManifestVersion = manifest.ManifestVersion;
        this.FaultReason = null;
        _totalBytes = 0;
        _downloadedBytes = 0;
        _completedFiles = 0;

        List<string> request = [];
        for (int i = 0; i < entries.Length; i++)
        {
            ModAssetManifestEntry entry = entries[i];
            _totalBytes += entry.ByteLength;
            if (_cache.TryReadVerified(entry.ContentHash, entry.ByteLength, out byte[]? cached))
            {
                _verified[entry.Path] = cached;
                _completedFiles++;
                _downloadedBytes += entry.ByteLength;
            }
            else
            {
                _pending[entry.Path] = new PendingAsset(entry);
                request.Add(entry.Path);
            }
        }

        if (request.Count == 0)
        {
            this.Complete();
            return [];
        }

        this.State = ConfigSyncState.Downloading;
        this.PublishProgress(new ModAssetSyncProgress(true, _completedFiles, _entries.Length, _downloadedBytes, _totalBytes));
        return [.. request];
    }

    /// <summary>Processes one inbound <see cref="FetchModAssetsReply"/> or stream terminator.</summary>
    public string[] HandleChunk(FetchModAssetsReply chunk)
    {
        ArgumentNullException.ThrowIfNull(chunk);
        if (this.State != ConfigSyncState.Downloading)
        {
            return [];
        }

        if (!chunk.IsTerminator && _pending.TryGetValue(chunk.Path ?? string.Empty, out PendingAsset? pending))
        {
            this.Accept(pending, chunk);
            if (_pending.Count == 0)
            {
                this.Complete();
                return [];
            }

            if (this.State == ConfigSyncState.Downloading)
            {
                this.PublishProgress(new ModAssetSyncProgress(true, _completedFiles, _entries.Length, _downloadedBytes, _totalBytes));
            }
        }

        return chunk.IsEndOfStream ? this.EndOfStream() : [];
    }

    private void Accept(PendingAsset pending, FetchModAssetsReply chunk)
    {
        ModAssetManifestEntry entry = pending.Entry;
        ReadOnlySpan<byte> payload = chunk.Payload.Span;

        bool consistent = !pending.Rejected
            && chunk.ContentHash == entry.ContentHash
            && chunk.TotalLength == entry.ByteLength
            && chunk.Offset == pending.Received
            && payload.Length <= entry.ByteLength - pending.Received;
        if (!consistent)
        {
            _downloadedBytes = Math.Max(0, _downloadedBytes - pending.Received);
            pending.Reject();
            return;
        }

        pending.Buffer ??= new byte[entry.ByteLength];
        payload.CopyTo(pending.Buffer.AsSpan(pending.Received));
        pending.Received += payload.Length;
        _downloadedBytes += payload.Length;
        if (pending.Received < entry.ByteLength)
        {
            return;
        }

        if (ConfigContentHash.Compute(pending.Buffer) != entry.ContentHash)
        {
            _downloadedBytes = Math.Max(0, _downloadedBytes - pending.Received);
            pending.Reject();
            return;
        }

        if (!_cache.SaveVerified(entry.ContentHash, pending.Buffer))
        {
            _downloadedBytes = Math.Max(0, _downloadedBytes - pending.Received);
            pending.Reject();
            return;
        }

        _verified[entry.Path] = pending.Buffer;
        _completedFiles++;
        _ = _pending.Remove(entry.Path);
    }

    private string[] EndOfStream()
    {
        List<string> retry = new(_pending.Count);
        foreach (PendingAsset pending in _pending.Values)
        {
            if (++pending.Attempts > _maxAttemptsPerAsset)
            {
                this.Fault($"Mod asset '{pending.Entry.Path}' failed verification {_maxAttemptsPerAsset} times.");
                return [];
            }

            _downloadedBytes = Math.Max(0, _downloadedBytes - pending.Received);
            pending.Reset();
            retry.Add(pending.Entry.Path);
        }

        this.PublishProgress(new ModAssetSyncProgress(true, _completedFiles, _entries.Length, _downloadedBytes, _totalBytes));
        return [.. retry];
    }

    private void Complete()
    {
        SyncedServerModAssets result = _cache.MaterializeSessionPack(this.ManifestVersion, _mods, _entries, _verified);
        _verified.Clear();
        this.State = ConfigSyncState.Ready;
        this.PublishProgress(ModAssetSyncProgress.Idle);
        Ready?.Invoke(result);
    }

    private void Fault(string reason)
    {
        _pending.Clear();
        _verified.Clear();
        this.FaultReason = reason;
        this.State = ConfigSyncState.Faulted;
        this.PublishProgress(new ModAssetSyncProgress(false, _completedFiles, _entries.Length, _downloadedBytes, _totalBytes, reason));
        Faulted?.Invoke(reason);
    }

    private void PublishProgress(ModAssetSyncProgress progress)
    {
        this.Progress = progress;
        ProgressChanged?.Invoke(progress);
    }

    private sealed class PendingAsset(ModAssetManifestEntry entry)
    {
        public ModAssetManifestEntry Entry { get; } = entry;

        public byte[]? Buffer { get; set; }

        public int Received { get; set; }

        public bool Rejected { get; private set; }

        public int Attempts { get; set; } = 1;

        public void Reject()
        {
            this.Rejected = true;
            this.Buffer = null;
            this.Received = 0;
        }

        public void Reset()
        {
            this.Rejected = false;
            this.Buffer = null;
            this.Received = 0;
        }
    }
}
