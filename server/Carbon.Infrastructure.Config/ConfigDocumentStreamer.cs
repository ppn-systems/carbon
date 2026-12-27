// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Frozen;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Abstractions.Configuration;
using Carbon.Configuration;
using Carbon.Configuration.Catalog;
using Carbon.Contracts.Config.Documents;
using Carbon.Contracts.Config.Documents.C2S;
using Carbon.Contracts.Config.Documents.S2C;
using Nalix.Codec.Pooling;

namespace Carbon.Infrastructure.Config;

/// <summary>
/// Builds manifest packets, validates untrusted <see cref="FetchConfigDocuments"/> frames, and streams chunked pooled
/// <see cref="FetchConfigDocumentsReply"/> packets (ADR-014).
/// </summary>
internal static class ConfigDocumentStreamer
{
    public static ConfigManifestChangedEvent CreateManifest(ConfigDocumentSnapshot snapshot, FrozenSet<string> serverOnly)
    {
        List<string> names = new(snapshot.Entries.Length);
        List<ulong> hashes = new(snapshot.Entries.Length);
        List<int> lengths = new(snapshot.Entries.Length);
        List<uint> versions = new(snapshot.Entries.Length);
        foreach (ConfigManifestEntry entry in snapshot.Entries)
        {
            if (serverOnly.Contains(entry.Name))
            {
                continue;
            }

            names.Add(entry.Name);
            hashes.Add(entry.ContentHash);
            lengths.Add(entry.ByteLength);
            versions.Add(entry.Version);
        }

        ConfigManifestChangedEvent manifest = ConfigManifestChangedEvent.Create();
        manifest.ManifestVersion = snapshot.Catalog.ManifestVersion;
        manifest.Names = [.. names];
        manifest.ContentHashes = [.. hashes];
        manifest.ByteLengths = [.. lengths];
        manifest.Versions = [.. versions];
        return manifest;
    }

    public static async ValueTask<ConfigRequestStatus> HandleFetchConfigDocumentsAsync(
        ConfigDocumentSnapshot snapshot,
        FrozenSet<string> serverOnly,
        FetchConfigDocuments request,
        Func<FetchConfigDocumentsReply, CancellationToken, ValueTask> send,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(send);

        ConfigRequestStatus status = Validate(request, snapshot, serverOnly);
        if (status != ConfigRequestStatus.Ok)
        {
            return status;
        }

        foreach (string name in request.Names)
        {
            ConfigCatalogEntry document = snapshot.Catalog.GetRequired(name);
            int total = document.Utf8.Length;
            int offset = 0;
            do
            {
                int length = Math.Min(ConfigProtocolLimits.ChunkBytes, total - offset);
                using PacketScope<FetchConfigDocumentsReply> lease = PacketFactory<FetchConfigDocumentsReply>.Acquire();
                FetchConfigDocumentsReply chunk = lease.Value;
                chunk.IsEndOfStream = false;
                chunk.IsTerminator = false;
                chunk.Name = document.Name;
                chunk.ContentHash = document.ContentHash;
                chunk.Version = document.Version;
                chunk.TotalLength = total;
                chunk.Offset = offset;
                chunk.Payload = document.Utf8.Slice(offset, length);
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

        using (PacketScope<FetchConfigDocumentsReply> lease = PacketFactory<FetchConfigDocumentsReply>.Acquire())
        {
            FetchConfigDocumentsReply terminator = lease.Value;
            terminator.IsEndOfStream = true;
            terminator.IsTerminator = true;
            terminator.Name = string.Empty;
            terminator.ContentHash = 0;
            terminator.Version = 0;
            terminator.TotalLength = 0;
            terminator.Offset = 0;
            terminator.Payload = ReadOnlyMemory<byte>.Empty;
            await send(terminator, cancellationToken).ConfigureAwait(false);
        }

        return ConfigRequestStatus.Ok;
    }

    private static ConfigRequestStatus Validate(FetchConfigDocuments request, ConfigDocumentSnapshot snapshot, FrozenSet<string> serverOnly)
    {
        string[]? names = request.Names;
        if (names is null)
        {
            return ConfigRequestStatus.InvalidName;
        }

        if (names.Length > ConfigProtocolLimits.MaxDocuments)
        {
            return ConfigRequestStatus.TooManyNames;
        }

        if (request.ManifestVersion != snapshot.Catalog.ManifestVersion)
        {
            return ConfigRequestStatus.StaleManifest;
        }

        HashSet<string> seen = new(StringComparer.Ordinal);
        foreach (string name in names)
        {
            if (!ConfigDocumentName.IsValid(name))
            {
                return ConfigRequestStatus.InvalidName;
            }

            if (!seen.Add(name))
            {
                return ConfigRequestStatus.DuplicateName;
            }

            if (!snapshot.Catalog.Contains(name) || serverOnly.Contains(name))
            {
                return ConfigRequestStatus.UnknownName;
            }
        }

        return ConfigRequestStatus.Ok;
    }
}
