// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Configuration.Modding;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Numerics;
using Carbon.Contracts.Common;
using Carbon.Contracts.Entities;
using Carbon.Contracts.Social;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Abstractions.Singleplayer;
using Carbon.Desktop.Abstractions.World;
using Carbon.Desktop.Abstractions.World.GuildWars;
using Carbon.Desktop.Hud;
using Carbon.Desktop.Hud.Banners;
using Carbon.Desktop.Hud.Elements;
using Carbon.Desktop.Hud.Settings;
using Carbon.Desktop.Hud.Windows;
using Carbon.Desktop.Scenes;
using Carbon.Desktop.Hud.GuildWars;
using Carbon.Graphics.Batching.Common;
using FluentAssertions;
using NSubstitute;
using Silk.NET.Input;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>A HUD hidden with F1 takes no click.</summary>
public sealed partial class WorldGameplaySceneInputTests
{
    [Fact]
    public void HiddenHud_ClickOnTheGuildWarButton_ReachesTheWorldInstead()
    {
        GuildWarView war = new(
            GuildWarPhase.SignUp, default, "Wolves", "WLF", false, false, default, 0, 0, 0, 0, default, default, default, 0,
            DateTimeOffset.MaxValue, null, DateTimeOffset.MaxValue);
        _session.GuildWars.Current.Returns(war);
        RectangleF button = GuildWarWidget.ButtonRect(1280, war);
        Vector2 at = new(button.X + (button.Width * 0.5f), button.Y + (button.Height * 0.5f));
        this.Press(Key.F1);
        this.Hud.IsVisible.Should().BeFalse();

        this.Click(MouseButton.Left, at);

        _session.GuildWars.DidNotReceiveWithAnyArgs().TrySend(default, default!);
        _session.ReceivedWithAnyArgs().TryTriggerPrimaryAction(default, out _);
    }

    [Fact]
    public void HiddenHud_OnDeath_ShowsTheDeathScreenAndItsButtonWorks()
    {
        this.Press(Key.F1);
        _session.LocalDeath.Returns(new DeathView(DeathCause.Drowning, 0));
        RectangleF respawn = DeathScreenWidget.GetRespawnButtonRect(1280, 720);
        this.Watch(0.6);

        this.Click(MouseButton.Left, new Vector2(respawn.X + (respawn.Width * 0.5f), respawn.Y + (respawn.Height * 0.5f)));

        this.Hud.IsVisible.Should().BeTrue();
        _session.Received().TryRequestRespawn(RespawnMode.Sanctuary);
    }

    [Fact]
    public void PauseMenu_PackChoicesThatCannotBeSaved_AreToldWhileItIsOpen()
    {
        string pack = Path.Combine(_modsDirectory, "off");
        _ = Directory.CreateDirectory(pack);
        File.WriteAllText(Path.Combine(pack, "mod.json"), """{"id":"off","name":"off","version":"1.0.0","enabled":false}""");
        this.Press(Key.Escape);
        this.Click(MouseButton.Left, Centre(SettingsModalWidget.GetMenuModsRectForTesting(1280, 720)));
        (float x, float y, _, _) = SettingsModalLayout.Frame(SettingsPage.Mods, 1280, 720);
        this.Click(MouseButton.Left, Centre(SettingsModsPage.GetAvailableEmblemRect(x, y, 0)));
        _ = Directory.CreateDirectory(Path.Combine(_modsDirectory, "mods.json"));

        this.Click(MouseButton.Left, Centre(SettingsModalWidget.GetModsDoneButtonRectForTesting(1280, 720)));
        this.Frame(); // the choices are written once the page is gone

        this.Hud.ShowSettingsModal.Should().BeTrue();
        this.Toasts().Should().Contain(GameText.Get("settings.mods_save_failed"));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void PauseMenu_LeavingThePackPageWithoutDone_SavesTheChoices(bool clickOutside)
    {
        string pack = Path.Combine(_modsDirectory, "off");
        _ = Directory.CreateDirectory(pack);
        File.WriteAllText(Path.Combine(pack, "mod.json"), """{"id":"off","name":"off","version":"1.0.0","enabled":false}""");
        this.Press(Key.Escape);
        this.Click(MouseButton.Left, Centre(SettingsModalWidget.GetMenuModsRectForTesting(1280, 720)));
        (float x, float y, _, _) = SettingsModalLayout.Frame(SettingsPage.Mods, 1280, 720);
        this.Click(MouseButton.Left, Centre(SettingsModsPage.GetAvailableEmblemRect(x, y, 0)));

        if (clickOutside)
        {
            this.Click(MouseButton.Left, new Vector2(4f, 4f));
            this.Hud.ShowSettingsModal.Should().BeFalse();
            this.Press(Key.F13);
        }
        else
        {
            this.Press(Key.Escape);
        }

        ModToggleStore.Read(_modsDirectory).LoadOrder.Should().Equal("off");
    }

    [Theory]
    [InlineData(Key.Enter)]
    [InlineData(Key.Space)]
    public void PauseMenu_ThePackPageAnswersTheKeyboard(Key activate)
    {
        foreach (string id in (string[])["aaa", "bbb"])
        {
            string pack = Path.Combine(_modsDirectory, id);
            _ = Directory.CreateDirectory(pack);
            File.WriteAllText(Path.Combine(pack, "mod.json"), $$"""{"id":"{{id}}","name":"{{id}}","version":"1.0.0","enabled":false}""");
        }

        this.Press(Key.Escape);
        this.Click(MouseButton.Left, Centre(SettingsModalWidget.GetMenuModsRectForTesting(1280, 720)));

        this.Press(Key.Tab); // Available, on aaa
        this.Press(Key.Down); // bbb
        this.Press(activate); // bbb is chosen, the cursor goes with it
        this.Press(Key.Left); // back to Available, on aaa
        this.Press(activate); // aaa is chosen after bbb, so below it
        this.Press(Key.Tab); // Done, the stop after the Selected column
        this.Press(activate);
        this.Frame(); // the choices are written once the page is gone

        this.Hud.ShowSettingsModal.Should().BeTrue("Done goes back to the game menu");
        ModToggleStore.Read(_modsDirectory).LoadOrder.Should().Equal("aaa", "bbb");
    }

    [Fact]
    public void PauseMenu_CheatsChoiceThatCannotBeSaved_IsToldWhileItIsOpen()
    {
        _flow.IsSingleplayer = true;
        this.Hud.IsSingleplayer = true;
        _flow.ActiveLocalWorld = new LocalWorldEntry("w", "World", 1UL, default, default, "w", "w.db");
        _localWorld.TrySetCheatsEnabled(true).Returns(true);
        _worlds.Update("w", "World", true, null).Returns(_ => throw new IOException("full"));
        this.Press(Key.Escape);
        object hud = typeof(WorldGameplayScene).GetField("_hudRenderer", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(_scene)!;
        SettingsWindow window = ((HudOverlayRenderer)hud).SettingsWindow;
        ((SettingsModalWidget)typeof(SettingsWindow).GetField("_widget", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(window)!)
            .SelectTab(SettingsPage.Options);
        this.Click(MouseButton.Left, Centre(SettingsModalWidget.GetLocalCheatsButtonRectForTesting(1280, 720)));

        this.Click(MouseButton.Left, Centre(SettingsModalWidget.GetCheatsConfirmAcceptRectForTesting(1280, 720)));

        this.Toasts().Should().Contain(GameText.Get("singleplayer.status.save_failed"));
    }

    private static Vector2 Centre(RectangleF rect) => new(rect.X + (rect.Width * 0.5f), rect.Y + (rect.Height * 0.5f));

    private List<string> Toasts()
    {
        const BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;
        object hud = typeof(WorldGameplayScene).GetField("_hudRenderer", Private)!.GetValue(_scene)!;
        ToastsElement element = (ToastsElement)typeof(HudOverlayRenderer).GetField("_toasts", Private)!.GetValue(hud)!;
        List<string> shown = [];
        for (int i = 0; i < element.Feed.Count; i++)
        {
            shown.Add(element.Feed.DisplayText(i));
        }

        return shown;
    }
}
