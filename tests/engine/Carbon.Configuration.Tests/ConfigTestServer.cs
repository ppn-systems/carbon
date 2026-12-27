// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using Carbon.Contracts.Config.Documents;
using Carbon.Contracts.Config.Documents.S2C;

namespace Carbon.Configuration.Tests;

/// <summary>Minimal in-test stand-in for the server: builds manifests and chunked document streams.</summary>
internal static class ConfigTestServer
{
    public static byte[] Utf8(string json) => Encoding.UTF8.GetBytes(json);

    public static ConfigManifestChangedEvent Manifest(uint manifestVersion, params (string Name, byte[] Bytes, uint Version)[] documents) => new()
    {
        ManifestVersion = manifestVersion,
        Documents =
        [
            .. documents.Select(static d => new ConfigDocumentWire
            {
                Name = d.Name,
                ContentHash = ConfigContentHash.Compute(d.Bytes),
                ByteLength = d.Bytes.Length,
                Version = d.Version,
            }),
        ],
    };

    /// <summary>Chunks <paramref name="bytes"/>; the advertised hash is always the hash of <paramref name="advertised"/>.</summary>
    public static List<FetchConfigDocumentsReply> Chunks(string name, byte[] bytes, uint version, int chunkBytes, byte[]? advertised = null)
    {
        byte[] reference = advertised ?? bytes;
        List<FetchConfigDocumentsReply> chunks = [];
        int offset = 0;
        do
        {
            int length = Math.Min(chunkBytes, bytes.Length - offset);
            chunks.Add(new FetchConfigDocumentsReply
            {
                Name = name,
                ContentHash = ConfigContentHash.Compute(reference),
                Version = version,
                TotalLength = reference.Length,
                Offset = offset,
                Payload = bytes.AsSpan(offset, length).ToArray(),
            });
            offset += length;
        }
        while (offset < bytes.Length);

        return chunks;
    }

    public static FetchConfigDocumentsReply Terminator() => new() { IsEndOfStream = true, IsTerminator = true };
}
