// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.IO;
using System.Security.Cryptography;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;

namespace Carbon.Installer.Catalog;

/// <summary>Validates <see cref="ChannelManifestDocument"/> payloads, HTTPS URLs, SHA-256 digests, and ECDSA signatures.</summary>
public static class ManifestValidator
{
    /// <summary>Deserializes and validates a release manifest JSON string.</summary>
    public static bool TryValidate(
        string json,
        string? expectedSlug,
        string? publicKeySpkiBase64,
        out ChannelManifestDocument? manifest,
        out string? error)
    {
        manifest = null;
        error = null;

        if (string.IsNullOrWhiteSpace(json))
        {
            error = "Manifest payload is empty.";
            return false;
        }

        ChannelManifestDocument? parsed;
        try
        {
            parsed = JsonSerializer.Deserialize(json, ChannelManifestJsonContext.Default.ChannelManifestDocument);
        }
        catch (JsonException ex)
        {
            error = $"Invalid manifest JSON: {ex.Message}";
            return false;
        }

        if (parsed is null)
        {
            error = "Manifest deserialized to null.";
            return false;
        }

        if (parsed.SchemaVersion != 1)
        {
            error = $"Unsupported manifest schemaVersion '{parsed.SchemaVersion}'.";
            return false;
        }

        if (!SemanticVersion.TryParse(parsed.Version, out _))
        {
            error = $"Invalid manifest version '{parsed.Version}'.";
            return false;
        }

        if (!string.IsNullOrWhiteSpace(expectedSlug)
            && !string.Equals(parsed.Brand, expectedSlug, StringComparison.OrdinalIgnoreCase))
        {
            error = $"Manifest brand '{parsed.Brand}' does not match '{expectedSlug}'.";
            return false;
        }

        if (!string.IsNullOrWhiteSpace(parsed.ReleaseNotesUrl) && !IsHttpsUrl(parsed.ReleaseNotesUrl))
        {
            error = "ReleaseNotesUrl must use HTTPS.";
            return false;
        }

        if (parsed.Artifacts is null || parsed.Artifacts.Count == 0)
        {
            error = "Manifest contains no artifacts.";
            return false;
        }

        foreach (KeyValuePair<string, ChannelArchiveEntry> pair in parsed.Artifacts)
        {
            ChannelArchiveEntry entry = pair.Value;
            if (entry is null || !IsHttpsUrl(entry.Url))
            {
                error = $"Artifact '{pair.Key}' must have an HTTPS URL.";
                return false;
            }

            if (entry.SizeBytes <= 0)
            {
                error = $"Artifact '{pair.Key}' has invalid sizeBytes.";
                return false;
            }

            if (!IsValidSha256(entry.Sha256))
            {
                error = $"Artifact '{pair.Key}' has invalid sha256.";
                return false;
            }
        }

        if (!string.IsNullOrWhiteSpace(publicKeySpkiBase64))
        {
            if (string.IsNullOrWhiteSpace(parsed.Signature))
            {
                error = "Manifest signature is missing.";
                return false;
            }

            if (!VerifySignature(parsed, publicKeySpkiBase64))
            {
                error = "Manifest signature verification failed.";
                return false;
            }
        }

        manifest = parsed;
        return true;
    }

    /// <summary>Produces the deterministic UTF-8 canonical JSON payload signed by the release pipeline.</summary>
    public static byte[] BuildCanonicalPayload(ChannelManifestDocument manifest)
    {
        ArgumentNullException.ThrowIfNull(manifest);

        using MemoryStream ms = new();
        using (Utf8JsonWriter writer = new(ms, new JsonWriterOptions { Indented = false }))
        {
            writer.WriteStartObject();

            writer.WritePropertyName("artifacts");
            writer.WriteStartObject();
            if (manifest.Artifacts is not null)
            {
                List<string> keys = [.. manifest.Artifacts.Keys];
                keys.Sort(StringComparer.Ordinal);
                foreach (string key in keys)
                {
                    ChannelArchiveEntry entry = manifest.Artifacts[key];
                    writer.WritePropertyName(key);
                    writer.WriteStartObject();
                    writer.WriteString("fileName", entry.FileName ?? string.Empty);
                    writer.WriteString("sha256", entry.Sha256 ?? string.Empty);
                    writer.WriteNumber("sizeBytes", entry.SizeBytes);
                    writer.WriteString("url", entry.Url ?? string.Empty);
                    writer.WriteEndObject();
                }
            }

            writer.WriteEndObject();

            writer.WriteString("brand", manifest.Brand ?? string.Empty);
            writer.WriteString("channel", manifest.Channel ?? string.Empty);
            writer.WriteString("minimumSupportedVersion", manifest.MinimumSupportedVersion ?? string.Empty);
            writer.WriteString("publishedAtUtc", manifest.PublishedAtUtc ?? string.Empty);
            writer.WriteString("releaseNotesUrl", manifest.ReleaseNotesUrl ?? string.Empty);
            writer.WriteNumber("schemaVersion", manifest.SchemaVersion);
            writer.WriteString("version", manifest.Version ?? string.Empty);

            writer.WriteEndObject();
        }

        return ms.ToArray();
    }

    /// <summary>Parses a <c>SHA256SUMS.txt</c> file into a case-insensitive filename-to-digest dictionary.</summary>
    public static Dictionary<string, string> ParseChecksumsFile(string content)
    {
        Dictionary<string, string> map = new(StringComparer.OrdinalIgnoreCase);
        if (string.IsNullOrWhiteSpace(content))
        {
            return map;
        }

        using StringReader reader = new(content);
        string? line;
        while ((line = reader.ReadLine()) is not null)
        {
            string trimmed = line.Trim();
            if (trimmed.Length < 66)
            {
                continue;
            }

            int spaceIndex = trimmed.IndexOf(' ', StringComparison.Ordinal);
            if (spaceIndex <= 0)
            {
                continue;
            }

            string hash = trimmed[..spaceIndex].Trim();
            string filePart = trimmed[(spaceIndex + 1)..].Trim().TrimStart('*');
            string fileName = Path.GetFileName(filePart);
            if (IsValidSha256(hash) && !string.IsNullOrWhiteSpace(fileName))
            {
                map[fileName] = hash.ToLowerInvariant();
            }
        }

        return map;
    }

    /// <summary>Computes the lowercase hex SHA-256 digest of a stream.</summary>
    public static async Task<string> ComputeSha256Async(Stream stream, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(stream);
        byte[] hash = await SHA256.HashDataAsync(stream, cancellationToken).ConfigureAwait(false);
        return Convert.ToHexStringLower(hash);
    }

    /// <summary>Checks whether a string is a valid 64-character hex SHA-256 digest.</summary>
    public static bool IsValidSha256(string? value)
    {
        if (string.IsNullOrWhiteSpace(value) || value.Length != 64)
        {
            return false;
        }

        for (int i = 0; i < value.Length; i++)
        {
            char c = value[i];
            bool isHex = (c >= '0' && c <= '9') || (c >= 'a' && c <= 'f') || (c >= 'A' && c <= 'F');
            if (!isHex)
            {
                return false;
            }
        }

        return true;
    }

    /// <summary>Checks whether a string is an absolute HTTPS URL.</summary>
    public static bool IsHttpsUrl(string? url)
    {
        return Uri.TryCreate(url, UriKind.Absolute, out Uri? uri)
            && string.Equals(uri.Scheme, Uri.UriSchemeHttps, StringComparison.OrdinalIgnoreCase);
    }

    private static bool VerifySignature(ChannelManifestDocument manifest, string publicKeySpkiBase64)
    {
        try
        {
            byte[] keyBytes = Convert.FromBase64String(publicKeySpkiBase64.Trim());
            byte[] signatureBytes = Convert.FromBase64String(manifest.Signature.Trim());
            byte[] payloadBytes = BuildCanonicalPayload(manifest);

            using ECDsa ecdsa = ECDsa.Create();
            ecdsa.ImportSubjectPublicKeyInfo(keyBytes, out _);
            return ecdsa.VerifyData(
                payloadBytes,
                signatureBytes,
                HashAlgorithmName.SHA256,
                DSASignatureFormat.Rfc3279DerSequence);
        }
        catch (FormatException)
        {
            return false;
        }
        catch (CryptographicException)
        {
            return false;
        }
    }
}
