// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;
using System.Threading.Tasks;
using Carbon.Abstractions.Configuration;
using Carbon.Configuration.Caching;
using Carbon.Configuration.Sync;
using Carbon.Contracts.Config.Documents.C2S;
using Carbon.Contracts.Config.Documents.S2C;
using Carbon.Runtime.Configuration;
using Carbon.Testing;
using FluentAssertions;
using Xunit;

namespace Carbon.Host.Tests.Configuration;

public sealed class ConfigSyncEndToEndTests : System.IDisposable
{
    private readonly TempConfigDirectory _dir = new();
    private readonly MemoryConfigCacheStore _cache = new();

    [Fact]
    public async Task Sync_FirstConnectDownloadsAllThenCacheHitThenHotReloadDownloadsOnlyChanged()
    {
        _dir.Write("items.json", "[{\"id\":1}]");
        _dir.Write("monsters.json", "[{\"id\":7,\"hp\":30}]");
        GameConfigStore store = GameConfigStore.Load(_dir.Path);

        // First connect: empty cache, everything downloads.
        ConfigSyncClient first = new(new ConfigDocumentStore(_cache));
        (await this.RunAsync(store, first)).Should().Equal(["items", "monsters"]);
        first.State.Should().Be(ConfigSyncState.Ready);
        first.Catalog!.GetUtf8("monsters").ToArray().Should().Equal(store.Catalog.GetUtf8("monsters").ToArray());

        // Reconnect: cache matches the manifest, nothing is requested.
        ConfigSyncClient second = new(new ConfigDocumentStore(_cache));
        (await this.RunAsync(store, second)).Should().BeEmpty();
        second.State.Should().Be(ConfigSyncState.Ready);

        // Hot reload changes one document: the pushed manifest triggers a download of only that one.
        _dir.Write("monsters.json", "[{\"id\":7,\"hp\":45}]");
        store.Reload().Change.HasChanges.Should().BeTrue();
        (await this.RunAsync(store, second)).Should().Equal(["monsters"]);
        second.Catalog!.ManifestVersion.Should().Be(2u);
        second.Catalog.GetRequired("monsters").Version.Should().Be(2u);
    }

    public void Dispose() => _dir.Dispose();

    /// <summary>Runs one manifest/request/stream exchange through the wire format; returns the requested names.</summary>
    private async Task<List<string>> RunAsync(GameConfigStore store, ConfigSyncClient client)
    {
        using ConfigManifestChangedEvent sentManifest = store.CreateManifest();
        using ConfigManifestChangedEvent manifest = ConfigManifestChangedEvent.Deserialize(sentManifest.Serialize());
        string[] names = client.HandleManifest(manifest);
        List<string> requested = [.. names];
        while (names.Length > 0)
        {
            using FetchConfigDocuments request = new() { ManifestVersion = client.ManifestVersion, Names = names };
            using FetchConfigDocuments received = FetchConfigDocuments.Deserialize(request.Serialize());
            List<FetchConfigDocumentsReply> stream = [];
            (await store.HandleFetchConfigDocumentsAsync(received, GameConfigStoreTests.Collect(stream)).ConfigureAwait(false)).Should().Be(ConfigRequestStatus.Ok);

            names = [];
            foreach (FetchConfigDocumentsReply chunk in stream)
            {
                string[] retry = client.HandleDocument(chunk);
                if (retry.Length > 0)
                {
                    names = retry;
                }
            }
        }

        return requested;
    }
}
