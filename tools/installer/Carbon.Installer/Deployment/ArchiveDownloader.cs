// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Diagnostics;
using System.IO;
using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Installer.Catalog;
using Carbon.Installer.Localization;

namespace Carbon.Installer.Deployment;

/// <summary>Downloads release archives with HTTP <c>Range</c> resume and SHA-256 verification.</summary>
public sealed class ArchiveDownloader : IArchiveDownloader
{
    private const int MaxDownloadAttempts = 3;
    private readonly HttpClient _httpClient;
    private readonly string? _githubToken;

    /// <summary>Initializes a new <see cref="ArchiveDownloader"/>.</summary>
    public ArchiveDownloader(HttpClient httpClient, string? githubToken = null)
    {
        ArgumentNullException.ThrowIfNull(httpClient);
        _httpClient = httpClient;
        _githubToken = string.IsNullOrWhiteSpace(githubToken) ? null : githubToken.Trim();
    }

    /// <inheritdoc />
    public async Task DownloadAsync(
        ReleaseArchive archive,
        string destinationPath,
        UiLanguage language,
        IProgress<DeploymentProgress>? progress,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(archive);
        ArgumentException.ThrowIfNullOrWhiteSpace(destinationPath);

        string partPath = destinationPath + ".part";
        Exception? lastFailure = null;

        for (int attempt = 1; attempt <= MaxDownloadAttempts; attempt++)
        {
            try
            {
                await this.DownloadAttemptAsync(archive, partPath, language, progress, cancellationToken).ConfigureAwait(false);
                lastFailure = null;
                break;
            }
            catch (Exception ex) when (attempt < MaxDownloadAttempts && (ex is HttpRequestException or IOException))
            {
                lastFailure = ex;
                progress?.Report(new DeploymentProgress(
                    DeploymentStage.Downloading,
                    LocalizedText.RetryingDownload(language, attempt + 1, MaxDownloadAttempts),
                    0.15));
                await Task.Delay(400 * attempt, cancellationToken).ConfigureAwait(false);
            }
        }

        if (lastFailure is not null)
        {
            throw lastFailure;
        }

        FileInfo info = new(partPath);
        if (archive.SizeBytes > 0 && info.Length != archive.SizeBytes)
        {
            TryDeleteFile(partPath);
            throw new InvalidOperationException(
                $"Downloaded archive size ({info.Length}) does not match expected size ({archive.SizeBytes}).");
        }

        if (!string.IsNullOrWhiteSpace(archive.Sha256))
        {
            FileStream verifyStream = new(partPath, FileMode.Open, FileAccess.Read, FileShare.Read, 81920, useAsync: true);
            await using (verifyStream.ConfigureAwait(false))
            {
                string actualSha = await ManifestValidator.ComputeSha256Async(verifyStream, cancellationToken).ConfigureAwait(false);
                if (!string.Equals(actualSha, archive.Sha256, StringComparison.OrdinalIgnoreCase))
                {
                    TryDeleteFile(partPath);
                    throw new InvalidOperationException("Downloaded archive SHA-256 verification failed.");
                }
            }
        }

        File.Move(partPath, destinationPath, overwrite: true);
    }

    private async Task DownloadAttemptAsync(
        ReleaseArchive archive,
        string partPath,
        UiLanguage language,
        IProgress<DeploymentProgress>? progress,
        CancellationToken cancellationToken)
    {
        long existingBytes = File.Exists(partPath) ? new FileInfo(partPath).Length : 0;
        if (archive.SizeBytes > 0 && existingBytes > archive.SizeBytes)
        {
            TryDeleteFile(partPath);
            existingBytes = 0;
        }

        using HttpRequestMessage request = new(HttpMethod.Get, archive.Url);
        request.Headers.UserAgent.Add(new ProductInfoHeaderValue("Carbon-Installer", "1.0"));
        if (archive.RequiresApiStreamAccept)
        {
            request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/octet-stream"));
        }

        if (!string.IsNullOrWhiteSpace(_githubToken)
            && request.RequestUri is { Host: string host }
            && string.Equals(host, "api.github.com", StringComparison.OrdinalIgnoreCase))
        {
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", _githubToken);
        }

        if (existingBytes > 0 && (archive.SizeBytes <= 0 || existingBytes < archive.SizeBytes))
        {
            request.Headers.Range = new RangeHeaderValue(existingBytes, to: null);
        }

        using HttpResponseMessage response = await _httpClient
            .SendAsync(request, HttpCompletionOption.ResponseHeadersRead, cancellationToken)
            .ConfigureAwait(false);
        _ = response.EnsureSuccessStatusCode();

        bool append = response.StatusCode == HttpStatusCode.PartialContent && existingBytes > 0;
        long downloaded = append ? existingBytes : 0;
        long totalBytes = archive.SizeBytes > 0
            ? archive.SizeBytes
            : (response.Content.Headers.ContentLength ?? 0) + downloaded;

        Stream remote = await response.Content.ReadAsStreamAsync(cancellationToken).ConfigureAwait(false);
        await using (remote.ConfigureAwait(false))
        {
            FileMode mode = append ? FileMode.Append : FileMode.Create;
            FileStream local = new(partPath, mode, FileAccess.Write, FileShare.None, 81920, useAsync: true);
            await using (local.ConfigureAwait(false))
            {
                byte[] buffer = new byte[81920];
                long startTimestamp = Stopwatch.GetTimestamp();
                long sessionBytes = 0;
                int read;
                while ((read = await remote.ReadAsync(buffer, cancellationToken).ConfigureAwait(false)) > 0)
                {
                    await local.WriteAsync(buffer.AsMemory(0, read), cancellationToken).ConfigureAwait(false);
                    downloaded += read;
                    sessionBytes += read;
                    if (totalBytes > 0)
                    {
                        double elapsedSec = Math.Max(Stopwatch.GetElapsedTime(startTimestamp).TotalSeconds, 0.05d);
                        double speedMb = sessionBytes / (1024d * 1024d) / elapsedSec;
                        double fraction = 0.15 + (0.65 * Math.Clamp((double)downloaded / totalBytes, 0d, 1d));
                        string detail = LocalizedText.DownloadDetail(
                            downloaded / (1024d * 1024d),
                            totalBytes / (1024d * 1024d),
                            speedMb);
                        progress?.Report(new DeploymentProgress(
                            DeploymentStage.Downloading,
                            LocalizedText.Downloading(language, string.Empty).Trim(),
                            fraction,
                            detail));
                    }
                }
            }
        }
    }

    private static void TryDeleteFile(string path)
    {
        try
        {
            if (File.Exists(path))
            {
                File.Delete(path);
            }
        }
        catch (IOException)
        {
        }
        catch (UnauthorizedAccessException)
        {
        }
    }
}
