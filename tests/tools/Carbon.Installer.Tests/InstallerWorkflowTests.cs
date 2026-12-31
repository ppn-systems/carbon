// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Installer.Catalog;
using Carbon.Installer.Deployment;
using Carbon.Installer.Localization;
using Carbon.Installer.Platform;
using Carbon.Testing;
using Xunit;

namespace Carbon.Installer.Tests;

public sealed class InstallerWorkflowTests
{
    [Fact]
    public void ZipExtractor_RejectsZipSlipTraversal()
    {
        string root = Path.Combine(Path.GetTempPath(), "carbon-zipslip-" + Guid.NewGuid().ToString("N"));
        string zipPath = Path.Combine(root, "evil.zip");
        string extractDir = Path.Combine(root, "out");
        _ = Directory.CreateDirectory(root);

        try
        {
            byte[] evilBytes = CreateZipBytes("../escaped.txt", "pwn");
            File.WriteAllBytes(zipPath, evilBytes);

            ZipExtractor extractor = new();
            _ = Assert.Throws<InvalidDataException>(() => extractor.Extract(zipPath, extractDir));
            Assert.False(File.Exists(Path.Combine(root, "escaped.txt")));
        }
        finally
        {
            if (Directory.Exists(root))
            {
                Directory.Delete(root, recursive: true);
            }
        }
    }

    [Fact]
    public async Task InstallUpdateAndUninstall_PreservesModsAndPlayerDataByDefaultAndDeletesOnExplicitPurge()
    {
        string root = Path.Combine(Path.GetTempPath(), "carbon-installer-tests-" + Guid.NewGuid().ToString("N"));
        string installDir = Path.Combine(root, "Programs", "Carbon");
        string playerDataDir = Path.Combine(root, "LocalAppData", "Carbon");
        string modsDir = InstallPaths.ModsDirectory(installDir);

        _ = Directory.CreateDirectory(playerDataDir);
        string worldSaveFile = Path.Combine(playerDataDir, "worlds", "home", "db", "wal_000001.log");
        _ = Directory.CreateDirectory(Path.GetDirectoryName(worldSaveFile)!);
        await File.WriteAllTextAsync(worldSaveFile, "nalix-world-save").ConfigureAwait(true);

        _ = Directory.CreateDirectory(modsDir);
        string userModFile = Path.Combine(modsDir, "crimson_relics.cpack");
        await File.WriteAllTextAsync(userModFile, "mod-pack-bytes").ConfigureAwait(true);

        _ = Directory.CreateDirectory(installDir);
        await File.WriteAllTextAsync(Path.Combine(installDir, "orphan-old.dll"), "stale").ConfigureAwait(true);

        try
        {
            byte[] v1Zip = CreateZipBytes("Carbon.exe", new string('A', 2048));
            string v1Sha = Convert.ToHexStringLower(SHA256.HashData(v1Zip));
            string zipUrl = "https://releases.example.com/carbon-desktop-v1.0.0-win-x64.zip";

            ChannelManifestDocument manifest = new()
            {
                SchemaVersion = 1,
                Brand = ProductIdentity.Slug,
                Channel = "stable",
                Version = "1.0.0",
                Artifacts = new Dictionary<string, ChannelArchiveEntry>(StringComparer.OrdinalIgnoreCase)
                {
                    ["win-x64"] = new ChannelArchiveEntry
                    {
                        Url = zipUrl,
                        Sha256 = v1Sha,
                        SizeBytes = v1Zip.Length,
                        FileName = "carbon-desktop-v1.0.0-win-x64.zip",
                    },
                    ["win-arm64"] = new ChannelArchiveEntry
                    {
                        Url = zipUrl,
                        Sha256 = v1Sha,
                        SizeBytes = v1Zip.Length,
                        FileName = "carbon-desktop-v1.0.0-win-x64.zip",
                    },
                },
            };

            string manifestUrl = $"{ProductIdentity.StableChannelBaseUrl.TrimEnd('/')}/{ProductIdentity.Slug}-latest.json";
            string manifestJson = JsonSerializer.Serialize(manifest, ChannelManifestJsonContext.Default.ChannelManifestDocument);

            using ResumingReleaseHandler handler = new(manifestUrl, manifestJson, zipUrl, v1Zip);
            using HttpClient httpClient = new(handler);
            InstallerWorkflow workflow = CreateTestWorkflow(httpClient);

            CommandArguments installArgs = new(
                CommandMode.Install,
                Silent: true,
                installDir,
                StagedZipPath: null,
                WaitPid: 0,
                TargetVersion: null,
                LaunchAfter: false);
            string installedVersion = await workflow
                .InstallHeadlessAsync(installArgs, UiLanguage.English, progress: null, CancellationToken.None)
                .ConfigureAwait(true);

            Assert.Equal("1.0.0", installedVersion);
            Assert.True(handler.UsedRangeResume);
            Assert.False(File.Exists(Path.Combine(installDir, "orphan-old.dll")));
            Assert.True(File.Exists(userModFile));
            Assert.Equal(new string('A', 2048), await File.ReadAllTextAsync(Path.Combine(installDir, "Carbon.exe")).ConfigureAwait(true));

            byte[] v2Zip = CreateZipBytes("Carbon.exe", "v2-binary");
            string stagedZipPath = Path.Combine(root, "staged-v2.zip");
            await File.WriteAllBytesAsync(stagedZipPath, v2Zip).ConfigureAwait(true);

            CommandArguments updateArgs = new(
                CommandMode.ApplyStaged,
                Silent: true,
                installDir,
                stagedZipPath,
                WaitPid: 0,
                TargetVersion: "1.0.1",
                LaunchAfter: false);
            await workflow.ApplyStagedUpdateAsync(updateArgs, UiLanguage.English, progress: null, CancellationToken.None).ConfigureAwait(true);

            Assert.Equal("v2-binary", await File.ReadAllTextAsync(Path.Combine(installDir, "Carbon.exe")).ConfigureAwait(true));
            Assert.True(File.Exists(userModFile));

            UninstallOptions defaultUninstall = new(installDir, PurgeMods: false, PurgePlayerData: false, PlayerDataDir: playerDataDir);
            await workflow.UninstallAsync(defaultUninstall, UiLanguage.English, progress: null, CancellationToken.None).ConfigureAwait(true);

            Assert.False(File.Exists(Path.Combine(installDir, "Carbon.exe")));
            Assert.True(File.Exists(userModFile));
            Assert.True(File.Exists(worldSaveFile));

            UninstallOptions purgeUninstall = new(installDir, PurgeMods: true, PurgePlayerData: true, PlayerDataDir: playerDataDir);
            await workflow.UninstallAsync(purgeUninstall, UiLanguage.English, progress: null, CancellationToken.None).ConfigureAwait(true);

            Assert.False(Directory.Exists(installDir));
            Assert.False(Directory.Exists(playerDataDir));
        }
        finally
        {
            if (Directory.Exists(root))
            {
                Directory.Delete(root, recursive: true);
            }
        }
    }

    private static InstallerWorkflow CreateTestWorkflow(HttpClient httpClient)
    {
        ReleaseCatalog catalog = new(new ChannelManifestSource(httpClient), new GitHubReleaseSource(httpClient));
        ArchiveDownloader downloader = new(httpClient);
        ZipExtractor extractor = new();
        NullPlatformShell shell = new();

        return new InstallerWorkflow(
            catalog,
            downloader,
            extractor,
            shell,
            shell,
            shell,
            shell,
            new ManualClock());
    }

    [Fact]
    public async Task ArchiveDownloader_SendsBearerAndOctetStreamHeadersOnlyToGitHubApiForDraftAssets()
    {
        string root = Path.Combine(Path.GetTempPath(), "carbon-draft-dl-" + Guid.NewGuid().ToString("N"));
        _ = Directory.CreateDirectory(root);
        try
        {
            byte[] zipBytes = CreateZipBytes("Carbon.exe", "draft-binary");
            string sha = Convert.ToHexStringLower(SHA256.HashData(zipBytes));
            string destPath = Path.Combine(root, "draft.zip");
            ReleaseArchive draftArchive = new(
                "carbon-desktop-v0.3.0-win-x64.zip",
                "https://api.github.com/repos/ppn-systems/carbon/releases/assets/9001",
                sha,
                zipBytes.Length,
                RequiresApiStreamAccept: true);

            using DraftDownloadHandler handler = new(draftArchive.Url, zipBytes, "ghp_draft_secret");
            using HttpClient httpClient = new(handler);
            ArchiveDownloader downloader = new(httpClient, "ghp_draft_secret");

            await downloader.DownloadAsync(draftArchive, destPath, UiLanguage.English, progress: null, CancellationToken.None).ConfigureAwait(true);

            Assert.True(handler.VerifiedHeaders);
            Assert.True(File.Exists(destPath));
        }
        finally
        {
            if (Directory.Exists(root))
            {
                Directory.Delete(root, recursive: true);
            }
        }
    }

    private sealed class DraftDownloadHandler(string expectedUrl, byte[] payload, string expectedToken) : HttpMessageHandler
    {
        public bool VerifiedHeaders { get; private set; }

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            if (!string.Equals(request.RequestUri?.ToString(), expectedUrl, StringComparison.OrdinalIgnoreCase))
            {
                return Task.FromResult(new HttpResponseMessage(HttpStatusCode.NotFound));
            }

            bool hasAccept = false;
            foreach (MediaTypeWithQualityHeaderValue media in request.Headers.Accept)
            {
                if (string.Equals(media.MediaType, "application/octet-stream", StringComparison.OrdinalIgnoreCase))
                {
                    hasAccept = true;
                    break;
                }
            }

            if (hasAccept && string.Equals(request.Headers.Authorization?.Parameter, expectedToken, StringComparison.Ordinal))
            {
                this.VerifiedHeaders = true;
                return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
                {
                    Content = new ByteArrayContent(payload),
                });
            }

            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.Unauthorized));
        }
    }

    private static byte[] CreateZipBytes(string entryName, string content)
    {
        using MemoryStream ms = new();
        using (ZipArchive archive = new(ms, ZipArchiveMode.Create, leaveOpen: true))
        {
            ZipArchiveEntry entry = archive.CreateEntry(entryName);
            using Stream s = entry.Open();
            byte[] bytes = Encoding.UTF8.GetBytes(content);
            s.Write(bytes, 0, bytes.Length);
        }

        return ms.ToArray();
    }

    private sealed class ResumingReleaseHandler(string manifestUrl, string manifestJson, string zipUrl, byte[] zipBytes)
        : HttpMessageHandler
    {
        private int _zipAttempts;

        public bool UsedRangeResume { get; private set; }

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            string url = request.RequestUri?.ToString() ?? string.Empty;
            if (string.Equals(url, manifestUrl, StringComparison.OrdinalIgnoreCase))
            {
                return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
                {
                    Content = new StringContent(manifestJson, Encoding.UTF8, "application/json"),
                });
            }

            if (string.Equals(url, zipUrl, StringComparison.OrdinalIgnoreCase))
            {
                int attempt = Interlocked.Increment(ref _zipAttempts);
                if (attempt == 1)
                {
                    int split = zipBytes.Length / 2;
                    return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
                    {
                        Content = new TruncatingStreamContent(zipBytes[..split]),
                    });
                }

                if (request.Headers.Range is { Ranges.Count: > 0 } rangeHeader)
                {
                    foreach (RangeItemHeaderValue range in rangeHeader.Ranges)
                    {
                        if (range.From is { } from && from >= 0 && from < zipBytes.Length)
                        {
                            this.UsedRangeResume = true;
                            byte[] remaining = zipBytes[(int)from..];
                            HttpResponseMessage partial = new(HttpStatusCode.PartialContent)
                            {
                                Content = new ByteArrayContent(remaining),
                            };
                            partial.Content.Headers.ContentRange = new ContentRangeHeaderValue(from, zipBytes.Length - 1, zipBytes.Length);
                            return Task.FromResult(partial);
                        }
                    }
                }

                return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
                {
                    Content = new ByteArrayContent(zipBytes),
                });
            }

            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.NotFound));
        }
    }

    private sealed class TruncatingStreamContent(byte[] prefix) : HttpContent
    {
        protected override Task SerializeToStreamAsync(Stream stream, TransportContext? context) =>
            Task.FromException(new IOException("Simulated mid-stream disconnect."));

        protected override Task<Stream> CreateContentReadStreamAsync() =>
            Task.FromResult<Stream>(new FailingAfterPrefixStream(prefix));

        protected override bool TryComputeLength(out long length)
        {
            length = prefix.Length * 2L;
            return true;
        }
    }

    private sealed class FailingAfterPrefixStream(byte[] prefix) : Stream
    {
        private int _offset;

        public override bool CanRead => true;
        public override bool CanSeek => false;
        public override bool CanWrite => false;
        public override long Length => prefix.Length;
        public override long Position { get => _offset; set => throw new NotSupportedException(); }

        public override int Read(byte[] buffer, int offset, int count)
        {
            if (_offset >= prefix.Length)
            {
                throw new IOException("Simulated mid-stream disconnect.");
            }

            int toCopy = Math.Min(count, prefix.Length - _offset);
            Array.Copy(prefix, _offset, buffer, offset, toCopy);
            _offset += toCopy;
            return toCopy;
        }

        public override ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default)
        {
            if (_offset >= prefix.Length)
            {
                throw new IOException("Simulated mid-stream disconnect.");
            }

            int toCopy = Math.Min(buffer.Length, prefix.Length - _offset);
            prefix.AsSpan(_offset, toCopy).CopyTo(buffer.Span);
            _offset += toCopy;
            return ValueTask.FromResult(toCopy);
        }

        public override void Flush() => throw new NotSupportedException();
        public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();
        public override void SetLength(long value) => throw new NotSupportedException();
        public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();
    }
}
