// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Abstractions.Configuration;
using Carbon.Configuration.Modding.Assets;
using Carbon.Contracts.Config.Documents;
using Carbon.Contracts.Config.ModAssets;
using Carbon.Contracts.Config.ModAssets.C2S;
using Carbon.Contracts.Config.ModAssets.S2C;
using Nalix.Codec.Pooling;

namespace Carbon.Infrastructure.Config;

/// <summary>
/// Builds <see cref="ModAssetManifestChangedEvent"/> packets, validates untrusted <see cref="FetchModAssets"/> frames,
/// and streams chunked pooled <see cref="FetchModAssetsReply"/> packets (ADR-071).
/// </summary>
internal static class ServerModAssetStreamer
{
    public static ModAssetManifestChangedEvent CreateManifest(ServerModAssetSnapshot snapshot)
    {
        ServerModSummary[] mods = snapshot.ServerMods;
        ServerModAssetEntry[] entries = snapshot.Entries;

        ModWire[] modRows = new ModWire[mods.Length];
        for (int i = 0; i < mods.Length; i++)
        {
            modRows[i] = new ModWire { Id = mods[i].Id, Name = mods[i].Name, Version = mods[i].Version };
        }

        ModAssetFileWire[] files = new ModAssetFileWire[entries.Length];
        for (int i = 0; i < entries.Length; i++)
        {
            files[i] = new ModAssetFileWire { Path = entries[i].WirePath, ContentHash = entries[i].ContentHash, ByteLength = entries[i].ByteLength };
        }

        ModAssetManifestChangedEvent manifest = ModAssetManifestChangedEvent.Create();
        manifest.ManifestVersion = snapshot.ManifestVersion;
        manifest.Mods = modRows;
        manifest.Files = files;
        return manifest;
    }

    public static async ValueTask<ConfigRequestStatus> HandleFetchModAssetsAsync(
        ServerModAssetSnapshot snapshot,
        FetchModAssets request,
        Func<FetchModAssetsReply, CancellationToken, ValueTask> send,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(snapshot);
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(send);

        ConfigRequestStatus status = Validate(request, snapshot);
        if (status != ConfigRequestStatus.Ok)
        {
            return status;
        }

        foreach (string path in request.Paths)
        {
            ServerModAssetEntry entry = snapshot.ByPath[path];
            ReadOnlyMemory<byte> raw = entry.RawBytes;
            int total = raw.Length;
            int offset = 0;
            do
            {
                int length = Math.Min(ConfigProtocolLimits.ChunkBytes, total - offset);
                using PacketScope<FetchModAssetsReply> lease = PacketFactory<FetchModAssetsReply>.Acquire();
                FetchModAssetsReply chunk = lease.Value;
                chunk.IsEndOfStream = false;
                chunk.IsTerminator = false;
                chunk.Path = entry.WirePath;
                chunk.ContentHash = entry.ContentHash;
                chunk.TotalLength = total;
                chunk.Offset = offset;
                chunk.Payload = raw.Slice(offset, length);
                try
                {
                    await send(chunk, cancellationToken).ConfigureAwait(false);
                }
                finally
                {
                    chunk.Payload = ReadOnlyMemory<byte>.Empty;
                }

                offset += length;
            }
            while (offset < total);
        }

        using (PacketScope<FetchModAssetsReply> lease = PacketFactory<FetchModAssetsReply>.Acquire())
        {
            FetchModAssetsReply terminator = lease.Value;
            terminator.IsEndOfStream = true;
            terminator.IsTerminator = true;
            terminator.Path = string.Empty;
            terminator.ContentHash = 0;
            terminator.TotalLength = 0;
            terminator.Offset = 0;
            terminator.Payload = ReadOnlyMemory<byte>.Empty;
            await send(terminator, cancellationToken).ConfigureAwait(false);
        }

        return ConfigRequestStatus.Ok;
    }

    private static ConfigRequestStatus Validate(FetchModAssets request, ServerModAssetSnapshot snapshot)
    {
        string[]? paths = request.Paths;
        if (paths is null)
        {
            return ConfigRequestStatus.InvalidName;
        }

        if (paths.Length > ConfigProtocolLimits.MaxModAssets)
        {
            return ConfigRequestStatus.TooManyNames;
        }

        if (request.ManifestVersion != snapshot.ManifestVersion)
        {
            return ConfigRequestStatus.StaleManifest;
        }

        HashSet<string> seen = new(StringComparer.Ordinal);
        foreach (string path in paths)
        {
            if (!ModAssetPath.IsValid(path))
            {
                return ConfigRequestStatus.InvalidName;
            }

            if (!seen.Add(path))
            {
                return ConfigRequestStatus.DuplicateName;
            }

            if (!snapshot.ByPath.ContainsKey(path))
            {
                return ConfigRequestStatus.UnknownName;
            }
        }

        return ConfigRequestStatus.Ok;
    }
}
