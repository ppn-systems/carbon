// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using Carbon.Contracts.Common.Sidecar;
using Carbon.Desktop.Abstractions.Configuration.Servers;
using Carbon.Desktop.Abstractions.Configuration.Settings;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Hud.Settings;
using Carbon.Desktop.Scenes;
using Carbon.Graphics.Windowing.Input;
using FluentAssertions;
using NSubstitute;
using Silk.NET.Input;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>The server browser, the world browser and the world form driven from the keyboard.</summary>
public sealed partial class SingleplayerAndMultiplayerScenesTests
{
    [Fact]
    public void ServerBrowser_TabReachesEveryButton()
    {
        GameServer own = _servers.AddUserServer("Mine", "10.0.0.9", 57207);
        _flow.Entrance.Target.SelectedServer = own;
        using ServerSelectScene scene = new(_flow);
        scene.Enter(_context);
        HashSet<int> reached = [];

        for (int i = 0; i < 12; i++)
        {
            this.PressOn(scene, Key.Tab);
            _ = reached.Add(scene.FocusIndex);
        }

        // The list (on the chosen server), Join, Direct, Add, Edit, Delete, Refresh and Back.
        int count = _servers.Servers.Count;
        reached.Should().BeEquivalentTo(Enumerable.Range(count, 7).Append(_servers.Servers.ToList().IndexOf(own)));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ServerBrowser_DeletingAsksOnceWithCancelFocused(bool confirm)
    {
        GameServer own = _servers.AddUserServer("Mine", "10.0.0.9", 57207);
        _ = _servers.AddUserServer("Other", "10.0.0.10", 57207);
        _flow.Entrance.Target.SelectedServer = own;
        using ServerSelectScene scene = new(_flow);
        scene.Enter(_context);
        this.TabUntil(scene, () => scene.FocusIndex == _servers.Servers.Count + 5);

        this.PressOn(scene, Key.Enter);

        scene.IsConfirmingDelete.Should().BeTrue();
        _servers.Servers.Should().Contain(own, "one press only asks");

        if (confirm)
        {
            this.PressOn(scene, Key.Left);
        }

        this.PressOn(scene, Key.Enter);

        scene.IsConfirmingDelete.Should().BeFalse();
        _servers.Servers.Contains(own).Should().Be(!confirm);
    }

    [Fact]
    public void ServerBrowser_DoubleClickOnDeleteRemovesNothing()
    {
        GameServer own = _servers.AddUserServer("Mine", "10.0.0.9", 57207);
        _flow.Entrance.Target.SelectedServer = own;
        using ServerSelectScene scene = new(_flow);
        scene.Enter(_context);
        scene.Update(_context, 0.016);
        Vector2 delete = CenterOf(scene.DeleteButtonBounds);

        this.Click(delete);
        scene.Update(_context, 0.016);
        scene.IsConfirmingDelete.Should().BeTrue();
        this.ClearInput();
        scene.Update(_context, 0.016);
        this.Click(delete);
        scene.Update(_context, 0.016);

        scene.IsConfirmingDelete.Should().BeTrue("a click beside the two buttons of the question answers nothing");
        _servers.Servers.Should().Contain(own);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ServerBrowser_AfterTheDeleteQuestionEveryButtonWorksAgain(bool confirm)
    {
        GameServer own = _servers.AddUserServer("Mine", "10.0.0.9", 57207);
        _flow.Entrance.Target.SelectedServer = own;
        using ServerSelectScene scene = new(_flow);
        scene.Enter(_context);
        this.TabUntil(scene, () => scene.FocusIndex == _servers.Servers.Count + 5);
        this.PressOn(scene, Key.Enter);
        if (confirm)
        {
            this.PressOn(scene, Key.Left);
        }

        this.PressOn(scene, Key.Enter);
        this.ClearInput();
        scene.Update(_context, 0.016);

        this.TabUntil(scene, () => scene.FocusIndex == _servers.Servers.Count + 2);
        this.PressOn(scene, Key.Enter);

        scene.Page.Title.Should().Be(GameText.Get("multiplayer.direct_connect"));
    }

    [Fact]
    public void ServerBrowser_FormCancelIsReachedWithTab()
    {
        using ServerSelectScene scene = new(_flow);
        scene.Enter(_context);
        scene.EnterAddMode();

        this.PressOn(scene, Key.Tab);
        this.PressOn(scene, Key.Tab);
        this.PressOn(scene, Key.Tab);
        this.PressOn(scene, Key.Enter);

        scene.Page.Should().BeSameAs(scene.List);
        _changes.Should().BeEmpty();
    }

    [Fact]
    public void WorldBrowser_TabReachesCreateAndDeleteAsksWithCancelFocused()
    {
        _ = _worlds.Create("Alpha", 7UL, allowCheats: false, GameMode.Survival);
        using SingleplayerWorldScene scene = new(_flow);
        scene.Enter(_context);

        // From the list: Play, Create, Edit, Delete.
        for (int i = 0; i < 4; i++)
        {
            this.PressOn(scene, Key.Tab);
        }

        this.PressOn(scene, Key.Enter);
        scene.IsConfirmingDelete.Should().BeTrue();
        this.PressOn(scene, Key.Enter);
        scene.IsConfirmingDelete.Should().BeFalse();
        scene.Worlds.Should().ContainSingle("Cancel has the focus");

        this.PressOn(scene, Key.Tab);
        this.PressOn(scene, Key.Tab);
        this.PressOn(scene, Key.Enter);
        scene.IsCreateMode.Should().BeTrue();
    }

    [Fact]
    public void WorldBrowser_DoubleClickOnDeleteRemovesNothing()
    {
        _ = _worlds.Create("Alpha", 7UL, allowCheats: false, GameMode.Survival);
        using SingleplayerWorldScene scene = new(_flow);
        scene.Enter(_context);
        scene.Update(_context, 0.016);
        Vector2 delete = CenterOf(scene.DeleteButtonBounds);

        this.Click(delete);
        scene.Update(_context, 0.016);
        scene.IsConfirmingDelete.Should().BeTrue();
        this.ClearInput();
        scene.Update(_context, 0.016);
        this.Click(delete);
        scene.Update(_context, 0.016);

        scene.IsConfirmingDelete.Should().BeTrue("a click beside the two buttons of the question answers nothing");
        _worlds.List().Should().ContainSingle();
    }

    [Fact]
    public void WorldForm_TabReachesTheModeTheCheatsAndCancel()
    {
        using SingleplayerWorldScene scene = new(_flow);
        scene.Enter(_context);
        scene.OpenCreateMode();

        // Past the seed and its die.
        this.PressOn(scene, Key.Tab);
        this.PressOn(scene, Key.Tab);
        this.PressOn(scene, Key.Tab);
        this.PressOn(scene, Key.Enter);
        scene.SelectedGameMode.Should().Be(GameMode.Creative);
        scene.IsCreateMode.Should().BeTrue("Enter on the mode row changes it and stays");

        this.PressOn(scene, Key.Tab);
        this.PressOn(scene, Key.Space);
        scene.AllowCheatsChecked.Should().BeTrue();

        this.PressOn(scene, Key.Tab);
        this.PressOn(scene, Key.Tab);
        this.PressOn(scene, Key.Tab);
        this.PressOn(scene, Key.Enter);
        scene.IsCreateMode.Should().BeFalse();
        _worlds.List().Should().BeEmpty("the focus was on Cancel");
    }

    [Fact]
    public void Options_TabAndEnterOpenASubPageAndDoneReturns()
    {
        using MenuSettingsScene scene = new(_flow);
        scene.Enter(_context);

        for (int i = 0; i < 4; i++)
        {
            this.PressOn(scene, Key.Tab);
        }

        scene.HubFocus.Should().Be(3);
        this.PressOn(scene, Key.Enter);
        scene.CurrentPage.Should().Be(SettingsPage.Audio);

        // Shift is not held here, so Up from nothing lands on Done, the last stop.
        this.PressOn(scene, Key.Up);
        this.PressOn(scene, Key.Enter);
        scene.CurrentPage.Should().Be(SettingsPage.Menu);
    }

    [Fact]
    public void AudioOptions_ArrowsMoveAVolumeSlider()
    {
        UiSettings settings = _flow.Files.Settings.Settings;
        settings.Audio.MasterVolume = 50;
        using MenuSettingsScene scene = new(_flow);
        scene.Enter(_context);
        scene.SelectHubView(SettingsPage.Audio);

        this.PressOn(scene, Key.Tab);
        _input.EditingKeyTyped += Raise.Event<Action<EditingKeyPress>>(new EditingKeyPress(EditingKey.Left));

        scene.PageFocus.Should().Be(0);
        settings.Audio.MasterVolume.Should().Be(45);
    }

    private void TabUntil(ServerSelectScene scene, System.Func<bool> reached)
    {
        for (int i = 0; i < 16 && !reached(); i++)
        {
            this.PressOn(scene, Key.Tab);
        }

        reached().Should().BeTrue();
    }

    private void PressOn(Carbon.Graphics.Scenes.Abstractions.IScene scene, Key key)
    {
        this.Press(key);
        scene.Update(_context, 0.016);
        this.ClearInput();
    }
}
