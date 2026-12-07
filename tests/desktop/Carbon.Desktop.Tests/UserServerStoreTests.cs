// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.IO;
using Carbon.Desktop.Abstractions.Configuration;
using Carbon.Desktop.Abstractions.Identity;
using FluentAssertions;
using Nalix.Abstractions.Primitives;
using Xunit;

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

    private static Bytes32 RandomToken() =>
        new(System.Security.Cryptography.RandomNumberGenerator.GetBytes(Bytes32.Size));
}
