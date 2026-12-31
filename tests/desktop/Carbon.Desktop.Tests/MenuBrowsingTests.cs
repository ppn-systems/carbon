// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.IO;
using Carbon.Contracts.Common.Sidecar;
using Carbon.Desktop.Abstractions.Configuration.Launch;
using Carbon.Desktop.Abstractions.Configuration.Servers;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Abstractions.Singleplayer;
using Carbon.Desktop.Menu;
using Carbon.Desktop.Menu.Browsing;
using Carbon.Desktop.Menu.Browsing.Servers;
using Carbon.Desktop.Menu.Browsing.Worlds;
using Carbon.Desktop.Scenes.Browsing;
using Carbon.Desktop.Scenes.Browsing.Worlds;
using Carbon.Desktop.Ui.Fonts;
using FluentAssertions;
using NSubstitute;
using NSubstitute.ExceptionExtensions;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>What the two browsers hold and decide, without a window or a scene.</summary>
public sealed class MenuBrowsingTests
{
    private static readonly LocalWorldEntry s_alpha = new("alpha", "Alpha Realm", 1111UL, default, default, "alpha", "alpha.db");
    private static readonly LocalWorldEntry s_beta = new("beta", "Beta Cavern", 2222UL, default, default, "beta", "beta.db");

    [Fact]
    public void Worlds_Filtered_KeepTheSelectionWhileItIsListed()
    {
        ILocalWorldStore store = Substitute.For<ILocalWorldStore>();
        store.List().Returns([s_alpha, s_beta]);
        LocalWorldList worlds = new(store);

        worlds.Reload().Should().BeNull();
        worlds.Selected.Should().Be(s_alpha);
        worlds.MoveSelection(-1);
        worlds.Selected.Should().Be(s_beta, "the selection goes round");
        worlds.Filter("cav");
        worlds.Items.Should().ContainSingle().Which.Should().Be(s_beta);
        worlds.Selected.Should().Be(s_beta);
        worlds.Filter("nothing like it");

        worlds.Selected.Should().BeNull();
        worlds.DeleteSelected().Should().Be(MenuStatus.None);
        _ = store.DidNotReceiveWithAnyArgs().Delete(default!);
    }

    [Fact]
    public void WorldRows_WithNoRow_TellsNoWorldFromNoMatch()
    {
        ILocalWorldStore store = Substitute.For<ILocalWorldStore>();
        store.List().Returns([]);
        LocalWorldList worlds = new(store);
        _ = worlds.Reload();
        using UiScaleState ui = new(static () => null);
        WorldRows rows = new(worlds, new MenuListView(5, 74f, 84f, sounds: null), ui);

        rows.EmptyKey.Should().Be("singleplayer.empty");
        store.List().Returns([s_alpha]);
        _ = worlds.Reload();
        worlds.Filter("nothing like it");

        rows.EmptyKey.Should().Be("singleplayer.search_empty");
    }

    [Fact]
    public void Worlds_Deleted_SayWhatHappened()
    {
        ILocalWorldStore store = Substitute.For<ILocalWorldStore>();
        store.List().Returns([s_alpha]);
        LocalWorldList worlds = new(store);
        _ = worlds.Reload();

        Exception? fault = null;
        _ = store.Delete(Arg.Any<string>()).Returns(_ => fault is { } thrown ? throw thrown : true);

        worlds.DeleteSelected().Should().Be(MenuStatus.Told("singleplayer.status.deleted"));
        fault = new LocalWorldInUseException("open");
        worlds.DeleteSelected().Should().Be(MenuStatus.Failed("singleplayer.error.world_open"));
        fault = new IOException("no");
        worlds.DeleteSelected().Should().Be(MenuStatus.Failed("singleplayer.status.delete_failed"));
        store.List().Throws(new IOException("gone"));

        worlds.DeleteSelected().Should().Be(MenuStatus.Failed("singleplayer.status.read_failed"));
        worlds.Items.Should().BeEmpty();
    }

    [Fact]
    public void World_Submitted_IsRefusedSavedOrCreatedAndSelected()
    {
        ILocalWorldStore store = Substitute.For<ILocalWorldStore>();
        LocalWorldEntry made = new("made", "Made", 7UL, default, default, "made", "made.db");
        Exception? fault = new IOException("full");
        _ = store.Create(default!, default, default, default).ReturnsForAnyArgs(_ => fault is { } thrown ? throw thrown : made);
        _ = store.Update(default!, default!, default, default, default).ReturnsForAnyArgs(s_beta);
        store.List().Returns([made, s_alpha, s_beta]);
        LocalWorldList worlds = new(store);
        WorldDraft draft = new();
        _ = worlds.Reload();

        draft.OpenCreate();
        worlds.Submit(draft, "Made", "7").Should().Be((WorldSubmit.Refused, MenuStatus.Failed("singleplayer.status.save_failed"), null));
        fault = null;
        worlds.Filter("cav");
        worlds.Submit(draft, "Made", "7").Should().Be((WorldSubmit.Created, MenuStatus.None, made));
        worlds.Items.Should().HaveCount(3, "a new world is listed with the filter cleared");
        worlds.Selected.Should().Be(made);

        draft.OpenEdit(s_beta);
        worlds.Submit(draft, "Beta Cavern", string.Empty).Should().Be((WorldSubmit.Saved, MenuStatus.None, s_beta));
        worlds.Selected.Should().Be(s_beta);
        store.List().Throws(new IOException("gone"));

        worlds.Submit(draft, "Beta Cavern", string.Empty)
            .Should().Be((WorldSubmit.Saved, MenuStatus.Failed("singleplayer.status.read_failed"), s_beta));
        worlds.Items.Should().BeEmpty();
    }

    [Fact]
    public void WorldDraft_OfAWorldWithoutCheats_KeepsItsGameMode()
    {
        WorldDraft draft = new();
        draft.OpenEdit(s_alpha with { DefaultGameMode = GameMode.Survival, AllowCheats = false });

        draft.Mode = GameMode.Creative;
        draft.Mode.Should().Be(GameMode.Survival);
        draft.AllowCheats = true;
        draft.Mode = GameMode.Creative;
        draft.Mode.Should().Be(GameMode.Creative);
        draft.AllowCheats = false;

        draft.Mode.Should().Be(GameMode.Survival, "the world goes back to its own mode");
    }

    [Fact]
    public void WorldDraft_Saved_CreatesANewWorldAndUpdatesAnEditedOne()
    {
        ILocalWorldStore store = Substitute.For<ILocalWorldStore>();
        WorldDraft draft = new();
        draft.OpenRecreate(s_alpha);
        draft.Seed.Should().Be("1111");

        _ = draft.Save(store, "  ", draft.Seed);
        _ = store.Received(1).Create(GameText.Get("singleplayer.default_name"), 1111UL, s_alpha.AllowCheats, s_alpha.DefaultGameMode, s_alpha.Rules);
        draft.OpenEdit(s_beta);
        _ = draft.Save(store, "Gamma", string.Empty);
        _ = store.Received(1).Update(s_beta.Id, "Gamma", s_beta.AllowCheats, s_beta.DefaultGameMode, s_beta.Rules);
        store.Update(default!, default!, default, default, default).ThrowsForAnyArgs(new UnauthorizedAccessException("no"));

        draft.Save(store, "Gamma", string.Empty).Should().BeNull();
    }

    [Fact]
    public void Server_Submitted_IsRefusedSavedOrJoinedAndChosen()
    {
        IUserServerStore store = Substitute.For<IUserServerStore>();
        ServerDirectory servers = ServerDirectory.FromIni(null, "10.0.0.1", 57206, [], store);
        PlayTarget target = new(new ServerOptions { ServerHost = "10.0.0.1", ServerTcpPort = 57206 }, servers);
        using ServerBrowser browser = new(servers, target, Substitute.For<IServerProbe>());
        ServerEntry entry = new();
        int listed = browser.Version;

        entry.OpenAdd();
        browser.Submit(entry, "Home", "not an address").Should().Be((ServerSubmit.Refused, MenuStatus.Failed("login.error.invalid_gateway")));
        browser.Submit(entry, "Home", "10.1.1.1:9").Should().Be((ServerSubmit.Saved, MenuStatus.None));
        browser.Selected.Name.Should().Be("Home");
        browser.Version.Should().BeGreaterThan(listed);
        ServerBrowser.MayChange(browser.Selected).Should().BeTrue();
        ServerBrowser.MayChange(browser.Servers[0]).Should().BeFalse("a shipped server stays");

        browser.Delete(browser.Selected).Should().Be(MenuStatus.None);
        browser.Selected.Should().Be(browser.Servers[0], "the choice leaves the deleted server");
        browser.Delete(browser.Servers[0]).Should().BeNull();
        entry.OpenDirect(browser.Selected);
        entry.Address.Should().Be("10.0.0.1:57206");

        browser.Submit(entry, string.Empty, "10.2.2.2:8").Should().Be((ServerSubmit.Join, MenuStatus.None));
        browser.Selected.Host.Should().Be("10.2.2.2");
        browser.Servers.Should().ContainSingle("a direct connection is not saved");
    }
}
