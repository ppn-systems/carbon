// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.IO;
using System.Text;
using Carbon.Configuration.Catalog;
using Carbon.Runtime.Configuration;
using FluentAssertions;
using Xunit;

namespace Carbon.Host.Tests.Configuration;

/// <summary>What a public server leaves out of the documents it reads and serves (ADR-201).</summary>
public sealed class SingleplayerOnlyConfigTests : IDisposable
{
    private const string Items = "{\"items\":[{\"id\":1},{\"id\":2,\"singleplayerOnly\":true},{\"id\":3,\"singleplayerOnly\":false}]}";

    private readonly TempConfigDirectory _dir = new();

    public void Dispose() => _dir.Dispose();

    [Fact]
    public void PublicStore_HasNoEntryOfASingleplayerWorld_AlsoAfterAReload()
    {
        _dir.Write("items.json", Items);
        GameConfigStore store = this.Public();

        Served(store).Should().Be("{\"items\":[{\"id\":1},{\"id\":3,\"singleplayerOnly\":false}]}");

        _dir.Write("items.json", "{\"items\":[{\"id\":4,\"singleplayerOnly\":true},{\"id\":5}]}");
        _ = store.Reload();

        Served(store).Should().Be("{\"items\":[{\"id\":5}]}");
    }

    [Fact]
    public void LocalStore_KeepsThem()
    {
        _dir.Write("items.json", Items);

        Served(GameConfigStore.Load(_dir.Path)).Should().Be(Items);
    }

    [Theory]
    [InlineData("{\"items\":[{\"id\":2,\"singleplayerOnly\":false,\"name\":\"mine\"}]}")]
    [InlineData("{\"items\":[{\"id\":2,\"code\":\"renamed\",\"singleplayerOnly\":false}]}")]
    public void Mod_CannotBringAMarkedEntryBackOntoAPublicServer(string overlay)
    {
        _dir.Write("items.json", Items);
        string mods = Path.Combine(_dir.Path, "mods");
        _ = Directory.CreateDirectory(Path.Combine(mods, "pack", "config"));
        File.WriteAllText(Path.Combine(mods, "pack", "mod.json"), """{"id":"pack","name":"Pack","version":"1.0.0"}""");
        File.WriteAllText(Path.Combine(mods, "pack", "config", "items.json"), overlay);

        GameConfigStore store = this.Public(mods);

        store.LoadedMods.Should().ContainSingle();
        Served(store).Should().Be("{\"items\":[{\"id\":1},{\"id\":3,\"singleplayerOnly\":false}]}");
    }

    private GameConfigStore Public(string? mods = null) =>
        GameConfigStore.Load(_dir.Path, modsDirectory: mods, rewrite: documents => SingleplayerOnlyEntries.OmitFrom(documents, _dir.Path));

    private static string Served(GameConfigStore store) => Encoding.UTF8.GetString(store.Catalog.GetUtf8("items"));
}
