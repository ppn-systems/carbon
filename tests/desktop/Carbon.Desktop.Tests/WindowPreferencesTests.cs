// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.IO;
using System.Linq;
using System.Numerics;
using Carbon.Desktop.Abstractions.Configuration.Settings;
using Carbon.Desktop.Hud.Settings;
using Carbon.Desktop.Tests.Fakes;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Windowing.Abstractions;
using Carbon.Graphics.Windowing.Configuration;
using FluentAssertions;
using NSubstitute;
using Xunit;

namespace Carbon.Desktop.Tests;

public sealed class WindowPreferencesTests : IDisposable
{
    private readonly string _path = Path.Combine(Path.GetTempPath(), $"carbon_window_{Guid.NewGuid():N}.ini");

    public void Dispose()
    {
        File.Delete(_path);
        File.Delete(_path + ".bak");
    }

    [Fact]
    public void LoadOrDefault_NoFile_IsAWindowedDefault() =>
        new WindowPreferenceFile(_path).Load()
            .Should().Be(new WindowPreferences("windowed", "borderless", 1280, 720, true, 0));

    [Fact]
    public void Save_ThenLoad_RoundTrips()
    {
        WindowPreferences saved = new("fullscreen", "fullscreen", 1600, 900, false, 144);

        new WindowPreferenceFile(_path).Save(saved);

        new WindowPreferenceFile(_path).Load().Should().Be(saved);
    }

    [Fact]
    public void Binding_SizesBelowTheMinimum_AreRaisedOnSaveAndOnStart()
    {
        new WindowPreferenceBinding(forcedSize: null, _path).Save(Window(WindowDisplayMode.Windowed, (320, 200)));
        new WindowPreferenceFile(_path).Load().Should().Be(new WindowPreferences(Width: 960, Height: 540));

        new WindowPreferenceFile(_path).Save(new WindowPreferences(Width: 100, Height: 100));
        WindowSettings settings = new();
        new WindowPreferenceBinding(forcedSize: null, _path).Configure(settings);

        (settings.Width, settings.Height).Should().Be((960, 540));
    }

    [Theory]
    [InlineData("mode = maximised\nfull_mode = windowed\nsize = big\nvsync = maybe\nframe_cap = 75")]
    [InlineData("size = 1x")]
    public void LoadOrDefault_UnusableValues_AreDefaults(string lines)
    {
        ArgumentNullException.ThrowIfNull(lines);
        File.WriteAllLines(_path, lines.Split('\n').Select(static line => "window." + line));

        new WindowPreferenceFile(_path).Load().Should().Be(new WindowPreferences());
    }

    [Fact]
    public void Save_KeepsTheOtherSettings()
    {
        SettingsFiles.Write(_path, static s => s.Audio.MasterVolume = 33);

        new WindowPreferenceFile(_path).Save(new WindowPreferences("borderless"));

        SettingsFiles.Load(_path).Audio.MasterVolume.Should().Be(33);
    }

    [Fact]
    public void UiSettingsSave_LoadedBeforeTheWindowChanged_KeepsTheNewWindowSection()
    {
        UiSettingsStore older = new(_path);
        WindowPreferences window = new("fullscreen", "fullscreen", 1600, 900, false, 60);
        new WindowPreferenceFile(_path).Save(window);

        older.Settings.Audio.MasterVolume = 10;
        older.SaveAll();

        new WindowPreferenceFile(_path).Load().Should().Be(window);
    }

    [Fact]
    public void Binding_Save_LeavesAFileItCannotOpenUntouched()
    {
        const string content = "general.language = vi\n";
        File.WriteAllText(_path, content);

        using (new FileStream(_path, FileMode.Open, FileAccess.ReadWrite, FileShare.None))
        {
            new WindowPreferenceBinding(forcedSize: null, _path).Save(Window(WindowDisplayMode.Borderless, (1440, 810)));
        }

        File.ReadAllText(_path).Should().Be(content);
    }

    [Fact]
    public void Binding_Save_KeepsACopyOfAFileWithABadLine()
    {
        const string malformed = "[general\ngeneral.language = vi\n";
        File.WriteAllText(_path, malformed);

        new WindowPreferenceBinding(forcedSize: null, _path).Save(Window(WindowDisplayMode.Borderless, (1440, 810)));

        File.ReadAllText(_path + ".bak").Should().Be(malformed);
        new WindowPreferenceFile(_path).Load().Mode.Should().Be("borderless");
    }

    [Theory]
    [InlineData(60, 120)]
    [InlineData(120, 144)]
    [InlineData(144, 0)]
    [InlineData(0, 60)]
    public void NextFrameCap_CyclesTheChoices(int current, int expected) =>
        WindowPreferences.NextFrameCap(current).Should().Be(expected);

    [Fact]
    public void Binding_Configure_AppliesTheSavedWindow()
    {
        new WindowPreferenceFile(_path).Save(new WindowPreferences("fullscreen", "fullscreen", 1600, 900, false, 60));
        WindowSettings settings = new();

        new WindowPreferenceBinding(forcedSize: null, _path).Configure(settings);

        settings.Should().BeEquivalentTo(new
        {
            DisplayMode = WindowDisplayMode.Fullscreen,
            LastFullMode = WindowDisplayMode.Fullscreen,
            Width = 1600,
            Height = 900,
            ClampSizeToMonitor = true,
            IsVSyncEnabled = false,
            FrameCap = 60,
        });
    }

    [Fact]
    public void Binding_ForcedSize_OverridesModeAndSizeAndWritesNothing()
    {
        WindowPreferences saved = new("fullscreen", "fullscreen", 1600, 900);
        new WindowPreferenceFile(_path).Save(saved);
        WindowPreferenceBinding binding = new((640, 360), _path);
        WindowSettings settings = new();

        binding.Configure(settings);
        binding.Save(Window(WindowDisplayMode.Windowed, (640, 360)));

        settings.DisplayMode.Should().Be(WindowDisplayMode.Windowed);
        (settings.Width, settings.Height).Should().Be((640, 360));
        settings.ClampSizeToMonitor.Should().BeFalse();
        new WindowPreferenceFile(_path).Load().Should().Be(saved);
    }

    [Fact]
    public void Binding_Save_StoresTheModeAndTheWindowedSize()
    {
        IGameWindow window = Window(WindowDisplayMode.Borderless, (1440, 810));
        window.LastFullMode.Returns(WindowDisplayMode.Borderless);
        window.IsVSyncEnabled.Returns(false);
        window.FrameCap.Returns(120);

        new WindowPreferenceBinding(forcedSize: null, _path).Save(window);

        new WindowPreferenceFile(_path).Load().Should()
            .Be(new WindowPreferences("borderless", "borderless", 1440, 810, false, 120));
    }

    [Theory]
    [InlineData(WindowDisplayMode.Windowed, WindowDisplayMode.Borderless)]
    [InlineData(WindowDisplayMode.Borderless, WindowDisplayMode.Fullscreen)]
    [InlineData(WindowDisplayMode.Fullscreen, WindowDisplayMode.Windowed)]
    public void SettingsRow_WindowMode_AsksTheWindowForTheNextMode(WindowDisplayMode current, WindowDisplayMode next)
    {
        IGameWindow window = Window(current, (1280, 720));

        this.ClickOption((int)DisplayRow.WindowMode, window);

        window.Received(1).SetDisplayMode(next);
    }

    [Fact]
    public void SettingsRows_VSyncAndFrameCap_ChangeTheWindow()
    {
        IGameWindow window = Window(WindowDisplayMode.Windowed, (1280, 720));
        window.IsVSyncEnabled.Returns(true);
        window.FrameCap.Returns(144);

        this.ClickOption((int)DisplayRow.VSync, window);
        this.ClickOption((int)DisplayRow.FrameCap, window);

        window.Received(1).IsVSyncEnabled = false;
        window.Received(1).FrameCap = 0;
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void OptionsPage_FitsTheSmallestRememberedWindow(bool singleplayer)
    {
        (_, float top, _, float height) = SettingsModalLayout.Frame(SettingsPage.Options, 960, 540, singleplayer);
        RectangleF done = SettingsModalLayout.GetDoneButtonRect(0f, top, 660f, SettingsPage.Options, singleplayer);
        int lastIndex = singleplayer ? 17 : (int)DisplayRow.FrameCap;

        top.Should().BeGreaterThanOrEqualTo(0f);
        (top + height).Should().BeLessThanOrEqualTo(540f);
        done.Bottom.Should().BeLessThanOrEqualTo(top + height);
        SettingsModalLayout.GetDisplayOptionRect(0f, top, lastIndex).Bottom.Should().BeLessThanOrEqualTo(done.Y);
    }

    [Fact]
    public void OptionsPage_ReduceMotionTile_SitsAfterReduceFlashesAndToggles()
    {
        ((int)DisplayRow.ReduceMotion).Should().Be((int)DisplayRow.ReduceFlashes + 1);
        UiSettingsStore store = new(_path);
        SettingsModalWidget widget = new(store);
        widget.SelectTab(SettingsPage.Options);
        (float ox, float oy, _, _) = SettingsModalLayout.Frame(SettingsPage.Options, 1280, 720);
        RectangleF tile = SettingsModalLayout.GetDisplayOptionRect(ox, oy, (int)DisplayRow.ReduceMotion);

        _ = widget.HandleClick(new Vector2(tile.X + 4f, tile.Y + 4f), 1280, 720, default);

        store.Settings.Display.ReduceMotion.Should().BeTrue();
    }

    private static IGameWindow Window(WindowDisplayMode mode, (int Width, int Height) windowedSize)
    {
        IGameWindow window = Substitute.For<IGameWindow>();
        window.DisplayMode.Returns(mode);
        window.LastFullMode.Returns(WindowDisplayMode.Borderless);
        window.WindowedSize.Returns(windowedSize);
        window.IsVSyncEnabled.Returns(true);
        return window;
    }

    private void ClickOption(int index, IGameWindow window)
    {
        SettingsModalWidget widget = new(new UiSettingsStore(_path));
        widget.SelectTab(SettingsPage.Options);
        (float ox, float oy, _, _) = SettingsModalLayout.Frame(SettingsPage.Options, 1280, 720);
        RectangleF row = SettingsModalLayout.GetDisplayOptionRect(ox, oy, index);
        Vector2 centre = new(row.X + (row.Width * 0.5f), row.Y + (row.Height * 0.5f));

        widget.HandleClick(centre, 1280, 720, new SettingsModalContext(Window: window))
            .Should().Be(SettingsModalAction.SettingChanged);
    }
}
