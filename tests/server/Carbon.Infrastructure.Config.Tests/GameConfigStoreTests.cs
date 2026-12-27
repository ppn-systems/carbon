// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Abstractions.Configuration;
using Carbon.Configuration;
using Carbon.Contracts.Config.Documents;
using Carbon.Contracts.Config.Documents.C2S;
using Carbon.Contracts.Config.Documents.S2C;
using FluentAssertions;
using Xunit;

namespace Carbon.Infrastructure.Config.Tests;

public sealed class GameConfigStoreTests : IDisposable
{
    private readonly TempConfigDirectory _dir = new();

    [Fact]
    public void Load_Directory_BuildsManifestOrderedByNameFromCanonicalBytes()
    {
        _dir.Write("monsters.json", "[ { \"id\": 7 } ]");
        _dir.Write("items.json", "[\n  {\"id\": 1, \"name\": \"stick\"}\n]\n");
        _dir.Write("README.md", "not config");

        GameConfigStore store = GameConfigStore.Load(_dir.Path);
        using ConfigManifestChangedEvent manifest = store.CreateManifest();

        manifest.ManifestVersion.Should().Be(1u);
        manifest.Documents.Select(static d => d.Name).Should().Equal("items", "monsters");
        manifest.Documents.Select(static d => d.Version).Should().Equal(1u, 1u);
        string canonical = Encoding.UTF8.GetString(store.Catalog.GetUtf8("items"));
        canonical.Should().Be("[{\"id\":1,\"name\":\"stick\"}]");
        manifest.Documents[0].ContentHash.Should().Be(ConfigContentHash.Compute(Encoding.UTF8.GetBytes(canonical)));
        manifest.Documents[0].ByteLength.Should().Be(canonical.Length);
    }

    [Fact]
    public void Reload_WhitespaceOnlyEdit_KeepsHashAndManifestVersion()
    {
        _dir.Write("items.json", "[{\"id\":1}]");
        GameConfigStore store = GameConfigStore.Load(_dir.Path);
        ulong before = store.Entries[0].ContentHash;

        _dir.Write("items.json", "[\n    { \"id\" : 1 }\n]");
        ConfigReloadOutcome result = store.Reload().Outcome;

        result.HasChanges.Should().BeFalse();
        store.ManifestVersion.Should().Be(1u);
        store.Entries[0].ContentHash.Should().Be(before);
    }

    [Fact]
    public void Reload_ChangedDocument_BumpsVersionsChangesHashAndRaisesManifestChanged()
    {
        _dir.Write("items.json", "[{\"id\":1}]");
        _dir.Write("monsters.json", "[{\"id\":7}]");
        _dir.Write("loot.json", "[]");
        GameConfigStore store = GameConfigStore.Load(_dir.Path);
        ConfigManifestEntry oldItems = store.Entries.Single(static e => e.Name == "items");
        ConfigReloadOutcome? raised = null;
        store.ManifestChanged += r => raised = r;

        _dir.Write("items.json", "[{\"id\":1},{\"id\":2}]");
        _dir.Delete("loot.json");
        _dir.Write("needs.json", "{\"hunger\":1}");
        ConfigReloadOutcome result = store.Reload().Outcome;

        result.HasChanges.Should().BeTrue();
        result.Changed.Should().BeEquivalentTo("items", "needs");
        result.Removed.Should().Equal("loot");
        raised.Should().BeSameAs(result);
        store.ManifestVersion.Should().Be(2u);
        ConfigManifestEntry newItems = store.Entries.Single(static e => e.Name == "items");
        newItems.ContentHash.Should().NotBe(oldItems.ContentHash);
        newItems.Version.Should().Be(2u);
        store.Entries.Single(static e => e.Name == "monsters").Version.Should().Be(1u);
        store.Entries.Single(static e => e.Name == "needs").Version.Should().Be(1u);
    }

    [Fact]
    public void Reload_InvalidJson_RefusesAndKeepsPreviousSnapshot()
    {
        _dir.Write("items.json", "[{\"id\":1}]");
        GameConfigStore store = GameConfigStore.Load(_dir.Path);
        ulong before = store.Entries[0].ContentHash;

        _dir.Write("items.json", "[{\"id\":1},]");
        ConfigReloadResult result = store.Reload();

        result.Refusal!.File.Should().Be("items.json");
        store.ManifestVersion.Should().Be(1u);
        store.Entries[0].ContentHash.Should().Be(before);
    }

    [Fact]
    public void Reload_ReloadSteps_AllPrepareBeforeAnyCommitsAndOneRejectionChangesNothing()
    {
        _dir.Write("items.json", "[1]");
        GameConfigStore store = GameConfigStore.Load(_dir.Path);
        List<string> log = [];
        bool rejectSecond = true;
        store.AddReloadStep((result, next) =>
        {
            log.Add("prepare-a");
            return () => log.Add("commit-a");
        });
        store.AddReloadStep((result, next) =>
        {
            log.Add("prepare-b");
            return rejectSecond ? throw new InvalidDataException("b rejects") : () => log.Add($"commit-b:{store.ManifestVersion}");
        });

        _dir.Write("items.json", "[2]");
        store.Reload().Refusal.Should().Be(new ConfigReloadRefusal("items.json", "b rejects"));
        log.Should().Equal("prepare-a", "prepare-b");
        store.ManifestVersion.Should().Be(1u);

        log.Clear();
        rejectSecond = false;
        store.Reload().Outcome.HasChanges.Should().BeTrue();
        log.Should().Equal("prepare-a", "prepare-b", "commit-a", "commit-b:1");
        store.ManifestVersion.Should().Be(2u, "the served snapshot switches right after the domains commit");
    }

    [Theory]
    [InlineData("""{"skills":[null]}""", "$.skills[0]")]
    [InlineData("""{"a":{"b":[[1],[null]]}}""", "$.a.b[1][0]")]
    public void Reload_NullInAList_IsRefusedWithItsPath(string json, string at)
    {
        _dir.Write("items.json", "[1]");
        GameConfigStore store = GameConfigStore.Load(_dir.Path);
        _dir.Write("items.json", json);

        ConfigReloadResult result = store.Reload();

        result.Refusal!.Reason.Should().Contain(at);
        store.ManifestVersion.Should().Be(1u);
    }

    [Fact]
    public void Reload_AStepThatFailsAsNoLoaderShould_IsRefusedAndNamesTheChangedDocument()
    {
        _dir.Write("items.json", "[1]");
        GameConfigStore store = GameConfigStore.Load(_dir.Path);
        store.AddReloadStep(static (_, _) => throw new InvalidOperationException());
        _dir.Write("items.json", "[2]");

        ConfigReloadResult result = store.Reload();

        result.Refusal!.File.Should().Be("items.json");
        store.ManifestVersion.Should().Be(1u);
    }

    [Fact]
    public void Reload_ACommitOrAListenerThatFails_IsReportedAndTheRestStillTakesOver()
    {
        _dir.Write("items.json", "[1]");
        GameConfigStore store = GameConfigStore.Load(_dir.Path);
        bool secondRan = false;
        store.AddReloadStep(static (_, _) => static () => throw new InvalidOperationException("first"));
        store.AddReloadStep((_, _) => () => secondRan = true);
        store.ManifestChanged += static _ => throw new InvalidOperationException("listener");
        _dir.Write("items.json", "[2]");

        ConfigReloadResult result = store.Reload();

        result.IsTaken.Should().BeTrue();
        secondRan.Should().BeTrue();
        result.Faults.Select(static fault => fault.Message).Should().Equal("first", "listener");
        store.ManifestVersion.Should().Be(2u);
    }

    [Theory]
    [InlineData("Items.json", "[]")]
    [InlineData("items.json", "{\"a\":1,\"a\":2}")]
    [InlineData("items.json", "// comment\n[]")]
    [InlineData("items.json", "")]
    public void Load_InvalidFile_FailsFast(string fileName, string content)
    {
        _dir.Write(fileName, content);

        Action act = () => GameConfigStore.Load(_dir.Path);

        act.Should().Throw<InvalidDataException>();
    }

    [Fact]
    public async Task HandleRequestAsync_MalformedRequests_AreRejectedWithoutSending()
    {
        _dir.Write("items.json", "[]");
        GameConfigStore store = GameConfigStore.Load(_dir.Path);
        List<FetchConfigDocumentsReply> sent = [];

        (await Handle(store, 1, sent, "nope")).Should().Be(ConfigRequestStatus.UnknownName);
        (await Handle(store, 1, sent, "../items")).Should().Be(ConfigRequestStatus.InvalidName);
        (await Handle(store, 1, sent, "items", "items")).Should().Be(ConfigRequestStatus.DuplicateName);
        (await Handle(store, 9, sent, "items")).Should().Be(ConfigRequestStatus.StaleManifest);
        string[] tooMany = [.. Enumerable.Range(0, ConfigProtocolLimits.MaxDocuments + 1).Select(static i => "items")];
        (await Handle(store, 1, sent, tooMany)).Should().Be(ConfigRequestStatus.TooManyNames);
        using FetchConfigDocuments nullNames = new() { ManifestVersion = 1, Names = null! };
        (await store.HandleFetchConfigDocumentsAsync(nullNames, Collect(sent))).Should().Be(ConfigRequestStatus.InvalidName);

        sent.Should().BeEmpty();
    }

    [Fact]
    public async Task ServerOnlyDocuments_AreLoadedForTheServerButNeverSentToClients()
    {
        _dir.Write("items.json", "[]");
        _dir.Write("loot.json", "{\"dropRate\":0.05}");
        GameConfigStore store = GameConfigStore.Load(_dir.Path, serverOnlyDocuments: ["loot"]);
        List<FetchConfigDocumentsReply> sent = [];

        using ConfigManifestChangedEvent manifest = store.CreateManifest();
        manifest.Documents.Select(static d => d.Name).Should().Equal("items");
        manifest.Documents.Should().HaveCount(1);
        store.Catalog.Contains("loot").Should().BeTrue("the server itself still uses it");
        (await Handle(store, 1, sent, "loot")).Should().Be(ConfigRequestStatus.UnknownName);
        sent.Should().BeEmpty();
    }

    [Fact]
    public async Task HandleRequestAsync_LargeDocument_IsChunkedAndEndsWithTerminator()
    {
        string big = "[" + string.Join(',', Enumerable.Range(0, 9000).Select(static i => $"{{\"id\":{i}}}")) + "]";
        _dir.Write("items.json", big);
        GameConfigStore store = GameConfigStore.Load(_dir.Path);
        List<FetchConfigDocumentsReply> sent = [];

        (await Handle(store, 1, sent, "items")).Should().Be(ConfigRequestStatus.Ok);

        int length = store.Entries[0].ByteLength;
        length.Should().BeGreaterThan(ConfigProtocolLimits.ChunkBytes * 2);
        sent.Should().HaveCount(((length + ConfigProtocolLimits.ChunkBytes - 1) / ConfigProtocolLimits.ChunkBytes) + 1);
        sent[^1].IsTerminator.Should().BeTrue();
        sent[^1].IsEndOfStream.Should().BeTrue();
        byte[] joined = [.. sent.Take(sent.Count - 1).SelectMany(static c => c.Payload.ToArray())];
        joined.Should().Equal(store.Catalog.GetUtf8("items").ToArray());
    }

    public void Dispose() => _dir.Dispose();

    private static ValueTask<ConfigRequestStatus> Handle(GameConfigStore store, uint version, List<FetchConfigDocumentsReply> sent, params string[] names)
    {
        FetchConfigDocuments request = new() { ManifestVersion = version, Names = names };
        return store.HandleFetchConfigDocumentsAsync(request, Collect(sent));
    }

    /// <summary>Copies each packet through the wire format, since the repository returns pooled packets after send.</summary>
    internal static Func<FetchConfigDocumentsReply, CancellationToken, ValueTask> Collect(List<FetchConfigDocumentsReply> sent) => (packet, _) =>
    {
        sent.Add(FetchConfigDocumentsReply.Deserialize(packet.Serialize()));
        return ValueTask.CompletedTask;
    };
}
