// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Desktop.Abstractions.Configuration.Servers;
using Carbon.Desktop.Abstractions.Identity;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Abstractions.Singleplayer;
using Carbon.Desktop.Menu;
using Carbon.Desktop.Scenes;
using Carbon.Testing;
using FluentAssertions;
using Nalix.Abstractions.Primitives;
using NSubstitute;
using NSubstitute.ExceptionExtensions;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>A file that cannot be written or read tells the player and closes nothing.</summary>
public sealed partial class SingleplayerAndMultiplayerScenesTests
{
    [Fact]
    public void ServerList_ThatCannotBeWritten_KeepsWhatTheFileHoldsAndSaysSo()
    {
        using ServerSelectScene browser = new(_flow);
        browser.Enter(_context);
        browser.EnterAddMode();
        this.SubmitServerForm(browser, "Friends", "friends.carbon.gg:57222");
        string file = Path.Combine(_dir, "user_servers.ini");
        File.Delete(file);
        _ = Directory.CreateDirectory(file);

        browser.EnterAddMode();
        this.SubmitServerForm(browser, "Others", "others.carbon.gg:57223");
        browser.Mode.Should().Be(ServerSelectScene.BrowserMode.AddServer, "what was typed is kept");
        _flow.Servers.Servers.Should().HaveCount(2, "the new one is not in the file");
        browser.RemoveServer(_flow.Servers.Servers[^1]);

        _flow.Servers.Servers.Should().HaveCount(2).And.Contain(s => s.Name == "Friends");
        browser.CurrentStatusMessage.Should().Be(GameText.Get("multiplayer.status.save_failed"));
    }

    [Fact]
    public void Worlds_ThatCannotBeReadOrWritten_AreReported()
    {
        ILocalWorldStore worlds = Substitute.For<ILocalWorldStore>();
        worlds.List().Throws(new UnauthorizedAccessException("denied"));
        worlds.Create(default!, default, default, default).ReturnsForAnyArgs(_ => throw new IOException("full"));
        using MenuFlow flow = new(
            _session,
            new DesktopOptionsForWorlds(_dir).Value,
            _context.Camera,
            Substitute.For<IRememberedAccountStore>(),
            _servers,
            _probe,
            worlds: worlds,
            localWorld: _localWorld);

        using SingleplayerWorldScene scene = new(flow);
        scene.Enter(_context);

        scene.Worlds.Should().BeEmpty();
        scene.CurrentStatusMessage.Should().Be(GameText.Get("singleplayer.status.read_failed"));

        scene.OpenCreateMode();
        this.PressEnter(scene);

        scene.IsCreateMode.Should().BeTrue("what was typed is kept");
        scene.CurrentStatusMessage.Should().Be(GameText.Get("singleplayer.status.save_failed"));
    }

    [Fact]
    public void Worlds_ThatCannotBeReadAfterAnEdit_StayReported()
    {
        LocalWorldEntry world = new("w", "World", 1UL, default, default, "w", "w.db");
        ILocalWorldStore worlds = Substitute.For<ILocalWorldStore>();
        worlds.List().Returns(_ => [world], _ => [world], _ => throw new IOException("gone"));
        worlds.Update(default!, default!, default, default).ReturnsForAnyArgs(world);
        using MenuFlow flow = new(
            _session,
            new DesktopOptionsForWorlds(_dir).Value,
            _context.Camera,
            Substitute.For<IRememberedAccountStore>(),
            _servers,
            _probe,
            worlds: worlds,
            localWorld: _localWorld);
        using SingleplayerWorldScene scene = new(flow);
        scene.Enter(_context);
        scene.OpenEditMode(world);

        this.PressEnter(scene);

        scene.CurrentStatusMessage.Should().Be(GameText.Get("singleplayer.status.read_failed"));
    }

    [Fact]
    public async Task SignIn_ThatCannotBeRememberedOrForgotten_IsReported()
    {
        IRememberedAccountStore accounts = Substitute.For<IRememberedAccountStore>();
        accounts.When(a => a.Save(Arg.Any<RememberedAccount>())).Throw(new IOException("full"));
        accounts.When(a => a.Clear(Arg.Any<string>(), Arg.Any<ushort>())).Throw(new UnauthorizedAccessException("denied"));
        _session.RequestRememberTokenAsync()
            .Returns(Task.FromResult<RememberTokenGrant?>(new RememberTokenGrant(new Bytes32(new byte[32]), ManualClock.DefaultStart.AddDays(1))));
        using MenuFlow flow = new(_session, new DesktopOptionsForWorlds(_dir).Value, _context.Camera, accounts, _servers, _probe);

        (await flow.RememberAsync("kestrel", _flow.SelectedServer)).Should().BeFalse();
        flow.TakeNotice().Should().Be(GameText.Get("login.status.account_not_saved"));

        flow.TryClearRemembered(new RememberedAccount("kestrel", "127.0.0.1", 57207, default, ManualClock.DefaultStart)).Should().BeFalse();
        flow.TakeNotice().Should().Be(GameText.Get("login.status.account_not_removed"));
    }

    [Fact]
    public async Task SigningOut_OfAnAccountFileThatCannotBeOpened_IsSaid()
    {
        _ = Directory.CreateDirectory(_dir);
        string file = Path.Combine(_dir, "locked_account.ini");
        FileRememberedAccountStore accounts = new(file);
        accounts.Save(new RememberedAccount("kestrel", "127.0.0.1", 57207, new Bytes32(new byte[32]), ManualClock.DefaultStart.AddDays(1)));
        using MenuFlow flow = new(_session, new DesktopOptionsForWorlds(_dir).Value, _context.Camera, accounts, _servers, _probe);

        using (new FileStream(file, FileMode.Open, FileAccess.ReadWrite, FileShare.None))
        {
            await flow.SignOutAsync().ConfigureAwait(true);
        }

        flow.TakeNotice().Should().Be(GameText.Get("login.status.account_not_removed"));
    }

    [Fact]
    public void ServerList_ThatCouldNotBeRead_IsKeptAsideBeforeItIsWrittenOver()
    {
        string file = Path.Combine(_dir, "broken_servers.ini");
        string backup = file + ".bak";
        _ = Directory.CreateDirectory(_dir);
        File.WriteAllText(file, "[unclosed");
        FileUserServerStore store = new(file);
        using (new FileStream(file, FileMode.Open, FileAccess.ReadWrite, FileShare.None))
        {
            _ = store.Load();
        }

        store.LoadFailed.Should().BeTrue();
        _ = Directory.CreateDirectory(backup);
        GameServer[] servers = [new GameServer("friends", "Friends", "friends.carbon.gg", 57222, IsUserAdded: true)];

        FluentActions.Invoking(() => store.Save(servers)).Should().Throw<Exception>().Which
            .Should().Match(ex => ex is IOException || ex is UnauthorizedAccessException, "the screen reports these");
        File.ReadAllText(file).Should().Be("[unclosed");
        Directory.Delete(backup);
        store.Save(servers);
        store.Save(servers);

        File.ReadAllText(backup).Should().Be("[unclosed");
        store.Load().Should().ContainSingle();
    }

    [Fact]
    public async Task LocalWorld_ThatCannotStartBesideABadPack_NamesThePack()
    {
        string mods = Path.Combine(_dir, "mods");
        _ = Directory.CreateDirectory(mods);
        await File.WriteAllTextAsync(Path.Combine(mods, "junk.zip"), "not a zip").ConfigureAwait(true);
        _localWorld.StartAsync(Arg.Any<LocalWorldEntry>(), Arg.Any<CancellationToken>())
            .Returns<LocalWorldEndpoint>(_ => throw new InvalidOperationException("the host stopped"));
        using MenuFlow flow = new(
            _session,
            new Abstractions.Configuration.DesktopOptions { ModsDirectory = mods },
            _context.Camera,
            Substitute.For<IRememberedAccountStore>(),
            _servers,
            _probe,
            worlds: _worlds,
            localWorld: _localWorld);
        using WorldLoadingScene loading = new(flow, _worlds.Create("Realm", 7UL));

        loading.Enter(_context);
        await loading.LaunchTask.WaitAsync(TimeSpan.FromSeconds(5)).ConfigureAwait(true);
        loading.Update(_context, 0.016);

        loading.ErrorMessage.Should().Be(GameText.Format("settings.mods_left_out_broken", new TextArg("pack", "junk.zip")));
    }

    private sealed class DesktopOptionsForWorlds(string dir)
    {
        public Abstractions.Configuration.DesktopOptions Value { get; } = new() { WorldsDirectory = Path.Combine(dir, "worlds") };
    }
}
