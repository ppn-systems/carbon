// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.IO;
using System.Threading.Tasks;
using Carbon.Desktop.Abstractions.Identity;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Abstractions.Singleplayer;
using Carbon.Desktop.Menu;
using Carbon.Desktop.Scenes;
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
        browser.TrySubmitForm(_context, "Friends", "friends.carbon.gg:57222").Should().BeTrue();
        string file = Path.Combine(_dir, "user_servers.ini");
        File.Delete(file);
        _ = Directory.CreateDirectory(file);

        browser.EnterAddMode();
        browser.TrySubmitForm(_context, "Others", "others.carbon.gg:57223").Should().BeFalse();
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
        scene.SubmitCreateWorld();

        scene.IsCreateMode.Should().BeTrue("what was typed is kept");
        scene.CurrentStatusMessage.Should().Be(GameText.Get("singleplayer.status.save_failed"));
    }

    [Fact]
    public async Task SignIn_ThatCannotBeRememberedOrForgotten_IsReported()
    {
        IRememberedAccountStore accounts = Substitute.For<IRememberedAccountStore>();
        accounts.When(a => a.Save(Arg.Any<RememberedAccount>())).Throw(new IOException("full"));
        accounts.When(a => a.Clear(Arg.Any<string>(), Arg.Any<ushort>())).Throw(new UnauthorizedAccessException("denied"));
        _session.RequestRememberTokenAsync()
            .Returns(Task.FromResult<RememberTokenGrant?>(new RememberTokenGrant(new Bytes32(new byte[32]), DateTimeOffset.UtcNow.AddDays(1))));
        using MenuFlow flow = new(_session, new DesktopOptionsForWorlds(_dir).Value, _context.Camera, accounts, _servers, _probe);

        (await flow.RememberAsync("kestrel", _flow.SelectedServer)).Should().BeFalse();
        flow.TakeNotice().Should().Be(GameText.Get("login.status.account_not_saved"));

        flow.TryClearRemembered(new RememberedAccount("kestrel", "127.0.0.1", 57207, default, DateTimeOffset.UtcNow)).Should().BeFalse();
        flow.TakeNotice().Should().Be(GameText.Get("login.status.account_not_removed"));
    }

    private sealed class DesktopOptionsForWorlds(string dir)
    {
        public Abstractions.Configuration.DesktopOptions Value { get; } = new() { WorldsDirectory = Path.Combine(dir, "worlds") };
    }
}
