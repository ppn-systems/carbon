// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.IO;
using Carbon.Desktop.Abstractions.Configuration;
using Carbon.Desktop.Abstractions.Identity;
using FluentAssertions;
using Nalix.Abstractions.Primitives;
using Xunit;
using Carbon.Desktop.Abstractions.Configuration.Servers;
using Carbon.Desktop.Abstractions.Configuration.Ini;

namespace Carbon.Desktop.Tests;

/// <summary>User multiplayer server storage and per-server remembered token isolation tests (ADR-064).</summary>
public sealed class UserServerStoreTests : IDisposable
{
    private readonly string _dir = Path.Combine(Path.GetTempPath(), $"carbon-servers-{Guid.NewGuid():N}");

    public void Dispose()
    {
        if (Directory.Exists(_dir))
        {
            Directory.Delete(_dir, recursive: true);
        }
    }

    [Fact]
    public void ServerDirectory_AddUpdateRemoveUserServers_PersistsToUserServersIniAndKeepsShippedServersReadOnly()
    {
        string userFile = Path.Combine(_dir, "user_servers.ini");
        FileUserServerStore userStore = new(userFile);
        IniDocument shipped = IniDocument.Parse("[server.home]\nname = Home Realm\nhost = 127.0.0.1\nport = 57207\n");

        ServerDirectory directory = ServerDirectory.FromIni(shipped, "127.0.0.1", 57207, userStore.Load(), userStore);
        GameServer added = directory.AddUserServer("Friends Realm", "play.friends.net", 57210);
        added.IsUserAdded.Should().BeTrue();

        ServerDirectory reloaded = ServerDirectory.FromIni(shipped, "127.0.0.1", 57207, new FileUserServerStore(userFile).Load(), userStore);
        reloaded.Servers.Should().HaveCount(2);
        reloaded.Servers[1].Name.Should().Be("Friends Realm");
        reloaded.Servers[1].IsUserAdded.Should().BeTrue();

        GameServer updated = reloaded.UpdateUserServer(reloaded.Servers[1], "Friends Reloaded", "play.friends.net", 57211);
        updated.Port.Should().Be(57211);
        new FileUserServerStore(userFile).Load().Should().ContainSingle().Which.Name.Should().Be("Friends Reloaded");

        reloaded.RemoveUserServer(reloaded.Servers[0]).Should().BeFalse("shipped servers cannot be deleted by user");
        reloaded.RemoveUserServer(updated).Should().BeTrue();
        new FileUserServerStore(userFile).Load().Should().BeEmpty();
    }

    [Fact]
    public void FileRememberedAccountStore_StoresMultipleServersIndependentlyAndSupportsLegacyFormat()
    {
        string accountFile = Path.Combine(_dir, "account.ini");
        FileRememberedAccountStore store = new(accountFile);
        RememberedAccount alpha = new("ayla", "alpha.example.com", 57207, RandomToken(), DateTimeOffset.UtcNow.AddDays(10));
        RememberedAccount beta = new("bram", "beta.example.com", 57208, RandomToken(), DateTimeOffset.UtcNow.AddDays(10));

        store.Save(alpha);
        store.Save(beta);

        store.LoadForServer("alpha.example.com", 57207)!.Username.Should().Be("ayla");
        store.LoadForServer("beta.example.com", 57208)!.Username.Should().Be("bram");
        store.Load()!.Username.Should().Be("bram", "most recently saved server is returned by Load()");

        store.Clear("alpha.example.com", 57207);
        store.LoadForServer("alpha.example.com", 57207).Should().BeNull();
        store.LoadForServer("beta.example.com", 57208)!.Username.Should().Be("bram", "clearing one server preserves others");

        string legacyPath = Path.Combine(_dir, "legacy_account.ini");
        File.WriteAllText(
            legacyPath,
            $"[account]\nusername = legacy_hero\nhost = 127.0.0.1\nport = 57207\ntoken = {alpha.Token}\nexpires = 1893456000\n");
        new FileRememberedAccountStore(legacyPath).LoadForServer("127.0.0.1", 57207)!.Username.Should().Be("legacy_hero");
    }

    [Fact]
    public void FileRememberedAccountStore_HandlesCollidingSectionNamesAndSkipsSingleCorruptToken()
    {
        string accountFile = Path.Combine(_dir, "collide_account.ini");
        FileRememberedAccountStore store = new(accountFile);
        RememberedAccount dashHost = new("dash_user", "play-1.example.com", 57207, RandomToken(), DateTimeOffset.UtcNow.AddDays(5));
        RememberedAccount underHost = new("under_user", "play_1.example.com", 57207, RandomToken(), DateTimeOffset.UtcNow.AddDays(5));

        store.Save(dashHost);
        store.Save(underHost);

        FileRememberedAccountStore reloaded = new(accountFile);
        reloaded.LoadForServer("play-1.example.com", 57207)!.Username.Should().Be("dash_user");
        reloaded.LoadForServer("play_1.example.com", 57207)!.Username.Should().Be("under_user");

        string corruptPath = Path.Combine(_dir, "corrupt_entry.ini");
        File.WriteAllText(
            corruptPath,
            $"[meta]\nlast = account.good_57207\n[account.bad_57207]\nusername = broken\nhost = bad.example.com\nport = 57207\ntoken = NOT_HEX\nexpires = 1893456000\n[account.good_57207]\nusername = healthy\nhost = good.example.com\nport = 57207\ntoken = {dashHost.Token}\nexpires = 1893456000\n");
        FileRememberedAccountStore partial = new(corruptPath);
        partial.LoadForServer("bad.example.com", 57207).Should().BeNull();
        partial.LoadForServer("good.example.com", 57207)!.Username.Should().Be("healthy");
    }

    [Fact]
    public void ServerDirectory_WorksWithCustomIUserServerStoreAbstraction()
    {
        InMemoryUserServerStore fakeStore = new();
        IniDocument shipped = IniDocument.Parse("[server.home]\nname = Home Realm\nhost = 127.0.0.1\nport = 57207\n");
        DesktopOptions options = new() { ServerHost = "127.0.0.1", ServerTcpPort = 57207 };

        ServerDirectory directory = ServerDirectory.Load(options, fakeStore);
        _ = directory;

        ServerDirectory merged = ServerDirectory.FromIni(shipped, "127.0.0.1", 57207, fakeStore.Load(), fakeStore);
        GameServer added = merged.AddUserServer("Test Realm", "test.carbon.gg", 57299);
        fakeStore.Load().Should().ContainSingle(s => s.Id == added.Id && s.Port == 57299);

        merged.RemoveUserServer(added).Should().BeTrue();
        fakeStore.Load().Should().BeEmpty();
    }

    [Theory]
    [InlineData("play.carbon.gg", true, "play.carbon.gg", 57207)]
    [InlineData("198.51.100.8:58000", true, "198.51.100.8", 58000)]
    [InlineData("[::1]:57209", true, "::1", 57209)]
    [InlineData("[2001:db8::1]", true, "2001:db8::1", 57207)]
    [InlineData("::1", true, "::1", 57207)]
    [InlineData("play.carbon.gg:0", false, "", 0)]
    [InlineData("play.carbon.gg:99999", false, "", 0)]
    [InlineData("play.carbon.gg:abc", false, "", 0)]
    [InlineData("has space.example.com", false, "", 0)]
    [InlineData("", false, "", 0)]
    public void ServerAddress_TryParse_HandlesHostPortAndIpv6Formats(string raw, bool expectedOk, string expectedHost, int expectedPort)
    {
        bool ok = ServerAddress.TryParse(raw, out ServerAddress parsed);
        ok.Should().Be(expectedOk);
        if (expectedOk)
        {
            parsed.Host.Should().Be(expectedHost);
            parsed.Port.Should().Be((ushort)expectedPort);
        }
    }

    private static Bytes32 RandomToken() =>
        new(System.Security.Cryptography.RandomNumberGenerator.GetBytes(Bytes32.Size));

    private sealed class InMemoryUserServerStore : IUserServerStore
    {
        private GameServer[] _saved = [];

        public System.Collections.Generic.IReadOnlyList<GameServer> Load() => _saved;

        public void Save(System.Collections.Generic.IReadOnlyList<GameServer> servers) =>
            _saved = [.. servers];
    }
}
