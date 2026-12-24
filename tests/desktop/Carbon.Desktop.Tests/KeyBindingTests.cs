// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.IO;
using System.Linq;
using System.Numerics;
using Carbon.Desktop.Abstractions.Configuration;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Hud.Settings;
using Carbon.Desktop.Input;
using Carbon.Graphics.Windowing.Abstractions;
using Carbon.Graphics.Windowing.Configuration;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Windowing.Input;
using FluentAssertions;
using NSubstitute;
using Silk.NET.Input;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>The binding table, its file, the Controls page that edits it and the hints that name its keys.</summary>
[Collection(GameTextGroup.Name)]
public sealed class KeyBindingTests : IDisposable
{
    private const int Width = 1280;
    private const int Height = 720;

    private readonly ILocalizer _previous = GameText.Current;
    private readonly Localizer _localizer = new(LocaleCatalog.Load(LocaleCatalog.TryFindDirectory()!));
    private readonly string _path = Path.Combine(Path.GetTempPath(), $"carbon-keys-{Guid.NewGuid():N}.ini");

    public KeyBindingTests() => GameText.Current = _localizer;

    public void Dispose()
    {
        GameText.Current = _previous;
        File.Delete(_path);
    }

    [Fact]
    public void Defaults_NoTwoActionsShareABindingAndNoneIsFixedOrUnset()
    {
        InputBinding[] all = [.. Enum.GetValues<GameAction>().Select(KeyBindings.Default)];

        all.Should().HaveCount(KeyBindings.ActionCount).And.OnlyHaveUniqueItems();
        all.Should().NotContain(InputBinding.None);
        KeyBindings.Default(GameAction.Skill9).Should().Be(InputBinding.Of(InputKey.Number9, ctrl: true));
    }

    [Theory]
    [InlineData(InputKey.Escape)]
    [InlineData(InputKey.Delete)]
    [InlineData(InputKey.Enter)]
    [InlineData(InputKey.Up)]
    [InlineData(InputKey.F3)]
    [InlineData(InputKey.PageUp)]
    public void Of_FixedKey_BindsNothing(InputKey key) => InputBinding.Of(key).Should().Be(InputBinding.None);

    [Fact]
    public void InputKeyAndButton_NameAndValueMatchTheWindowingLibrary()
    {
        foreach (InputKey key in Enum.GetValues<InputKey>())
        {
            ((Key)key).ToString().Should().Be(key.ToString());
        }

        Enum.GetValues<InputKey>().Should().HaveCount(Enum.GetValues<Key>().Distinct().Count());
        foreach (InputButton button in Enum.GetValues<InputButton>())
        {
            ((MouseButton)button).ToString().Should().Be(button.ToString());
        }
    }

    [Fact]
    public void Assign_KeyInUse_SwapsTheTwo()
    {
        KeyBindings keys = new();

        GameAction? swapped = keys.Assign(GameAction.Craft, InputBinding.Of(InputKey.E));

        swapped.Should().Be(GameAction.Inventory);
        keys[GameAction.Craft].Should().Be(InputBinding.Of(InputKey.E));
        keys[GameAction.Inventory].Should().Be(InputBinding.Of(InputKey.C));
    }

    [Fact]
    public void Save_OnlyChangedBindingsAreStoredAndReadBack()
    {
        UiSettings settings = UiSettings.LoadOrDefault(_path);
        _ = settings.Keys.Assign(GameAction.Jump, InputBinding.Of(InputButton.Button4));
        _ = settings.Keys.Assign(GameAction.Skill1, InputBinding.Of(InputKey.I, ctrl: true));
        _ = settings.Keys.Assign(GameAction.Drop, InputBinding.None);
        settings.Save();

        string[] section = [.. File.ReadAllLines(_path).SkipWhile(l => l != "[keybinds]").Skip(1).TakeWhile(l => l.Length > 0)];
        section.Should().BeEquivalentTo("jump = mouse_button4", "skill_slot_1 = ctrl_i", "drop = none");
        UiSettings.LoadOrDefault(_path).Keys.SameAs(settings.Keys).Should().BeTrue();
    }

    [Theory]
    [InlineData("jump = Escape")]
    [InlineData("jump = 5")]
    [InlineData("jump = mouse_button9")]
    [InlineData("jump = nonsense")]
    [InlineData("skill_1 = Q")]
    [InlineData("jump = tab")]
    public void Load_ValueThatCannotBeBound_LeavesTheDefaults(string line)
    {
        File.WriteAllText(_path, "[keybinds]\n" + line + "\n");

        UiSettings.LoadOrDefault(_path).Keys.SameAs(new KeyBindings()).Should().BeTrue();
    }

    [Fact]
    public void UseKeys_HintsNameTheBoundKeyAndCachedTextIsFormattedAgain()
    {
        _localizer.Text("build.needs_materials").Should().Contain("[Z]");
        int version = _localizer.Version;
        KeyBindings keys = new();
        _ = keys.Assign(GameAction.Demolish, InputBinding.Of(InputButton.Right));

        _localizer.UseKeys(keys);

        _localizer.Text("build.needs_materials").Should().Contain("[RMB]");
        _localizer.Version.Should().BeGreaterThan(version);
        _ = _localizer.SetLanguage("vi");
        _localizer.Text("build.needs_materials").Should().Contain("[Chuột phải]");
    }

    [Fact]
    public void ControlsPage_ClickARowThenPressAKey_BindsAndSaves()
    {
        UiSettings settings = UiSettings.LoadOrDefault(_path);
        SettingsModalWidget widget = OpenControls();

        this.ClickRow(widget, settings, GameAction.Inventory);
        widget.CapturingAction.Should().Be(GameAction.Inventory);
        Poll(widget, settings, Key.C).Should().BeTrue("the frame belongs to the row");

        widget.IsCapturingKey.Should().BeFalse();
        settings.Keys[GameAction.Inventory].Should().Be(InputBinding.Of(InputKey.C));
        settings.Keys[GameAction.Craft].Should().Be(InputBinding.Of(InputKey.E), "a key in use swaps");
        UiSettings.LoadOrDefault(_path).Keys.SameAs(settings.Keys).Should().BeTrue();
        GameText.KeyName(GameAction.Inventory).Should().Be("C");
    }

    [Fact]
    public void ControlsPage_Escape_CancelsAndStaysOnThePage()
    {
        UiSettings settings = UiSettings.LoadOrDefault(_path);
        SettingsModalWidget widget = OpenControls();
        this.ClickRow(widget, settings, GameAction.Jump);

        Poll(widget, settings, Key.Escape).Should().BeTrue("Escape is the row's, not the menu's");

        widget.IsCapturingKey.Should().BeFalse();
        widget.CurrentPage.Should().Be(SettingsPage.Controls);
        settings.Keys.SameAs(new KeyBindings()).Should().BeTrue();
    }

    [Fact]
    public void ControlsPage_Delete_Clears()
    {
        UiSettings settings = UiSettings.LoadOrDefault(_path);
        SettingsModalWidget widget = OpenControls();
        this.ClickRow(widget, settings, GameAction.Jump);

        _ = Poll(widget, settings, Key.Delete);

        settings.Keys[GameAction.Jump].Should().Be(InputBinding.None);
        GameText.KeyName(GameAction.Jump).Should().Be("—");
    }

    [Fact]
    public void ControlsPage_CtrlWithAKey_BindsBothAndAModifierAloneBindsOnRelease()
    {
        UiSettings settings = UiSettings.LoadOrDefault(_path);
        SettingsModalWidget widget = OpenControls();

        this.ClickRow(widget, settings, GameAction.Jump);
        _ = Poll(widget, settings, Key.ControlLeft);
        widget.IsCapturingKey.Should().BeTrue("a held Ctrl waits for the key");
        _ = Poll(widget, settings, Key.ControlLeft, Key.I);
        settings.Keys[GameAction.Jump].Should().Be(InputBinding.Of(InputKey.I, ctrl: true));

        this.ClickRow(widget, settings, GameAction.Jump);
        _ = Poll(widget, settings, Key.ControlRight);
        _ = Poll(widget, settings);
        settings.Keys[GameAction.Jump].Should().Be(InputBinding.Of(InputKey.ControlLeft));
    }

    [Theory]
    [InlineData(MouseButton.Left)]
    [InlineData(MouseButton.Right)]
    [InlineData(MouseButton.Middle)]
    [InlineData(MouseButton.Button4)]
    [InlineData(MouseButton.Button5)]
    public void ControlsPage_MouseButton_Binds(MouseButton button)
    {
        UiSettings settings = UiSettings.LoadOrDefault(_path);
        SettingsModalWidget widget = OpenControls();
        this.ClickRow(widget, settings, GameAction.Jump);
        bool[] down = new bool[16];
        down[(int)button] = true;

        _ = widget.PollKeyCapture(
            new KeyboardSnapshot(new bool[512], new bool[512]),
            new MouseSnapshot(Vector2.Zero, Vector2.Zero, Vector2.Zero, down, new bool[16]),
            settings, Vector2.Zero, Width, Height, inWorld: true);

        settings.Keys[GameAction.Jump].Should().Be(InputBinding.Of((InputButton)button));
    }

    [Fact]
    public void ControlsPage_FixedKey_KeepsWaiting()
    {
        UiSettings settings = UiSettings.LoadOrDefault(_path);
        SettingsModalWidget widget = OpenControls();
        this.ClickRow(widget, settings, GameAction.Jump);

        _ = Poll(widget, settings, Key.Up);

        widget.CapturingAction.Should().Be(GameAction.Jump);
    }

    [Fact]
    public void ControlsPage_ResetToDefaults_RestoresEveryBindingAndSaves()
    {
        UiSettings settings = UiSettings.LoadOrDefault(_path);
        _ = settings.Keys.Assign(GameAction.Jump, InputBinding.Of(InputKey.I));
        SettingsModalWidget widget = OpenControls();
        (float ox, float oy, _, _) = SettingsModalLayout.Frame(SettingsPage.Controls, Width, Height);

        _ = widget.HandleClick(Center(SettingsModalLayout.GetControlsResetRect(ox, oy)), settings, Width, Height);

        settings.Keys.SameAs(new KeyBindings()).Should().BeTrue();
        UiSettings.LoadOrDefault(_path).Keys.SameAs(new KeyBindings()).Should().BeTrue();
    }

    [Theory]
    [InlineData("reset")]
    [InlineData("done")]
    [InlineData("close")]
    public void ControlsPage_LeftClickOnAButtonWhileARowWaits_CancelsAndIsAClick(string button)
    {
        UiSettings settings = UiSettings.LoadOrDefault(_path);
        SettingsModalWidget widget = OpenControls();
        this.ClickRow(widget, settings, GameAction.Jump);
        (float ox, float oy, float width, _) = SettingsModalLayout.Frame(SettingsPage.Controls, Width, Height);
        RectangleF target = button == "reset"
            ? SettingsModalLayout.GetControlsResetRect(ox, oy)
            : button == "done" ? SettingsModalLayout.GetDoneButtonRect(ox, oy, width, SettingsPage.Controls) : widget.CloseRect(Width, Height, isSingleplayer: false);
        bool[] down = new bool[16];
        down[(int)MouseButton.Left] = true;

        bool taken = widget.PollKeyCapture(
            new KeyboardSnapshot(new bool[512], new bool[512]),
            new MouseSnapshot(Center(target), Center(target), Vector2.Zero, down, new bool[16]),
            settings, Center(target), Width, Height, inWorld: true);

        taken.Should().BeFalse("the click goes on to the button");
        widget.IsCapturingKey.Should().BeFalse();
        settings.Keys.SameAs(new KeyBindings()).Should().BeTrue();
    }

    [Fact]
    public void ControlsPage_Tab_BindsTheTargetLockOnly()
    {
        UiSettings settings = UiSettings.LoadOrDefault(_path);
        _ = settings.Keys.Assign(GameAction.LockTarget, InputBinding.Of(InputKey.H));
        SettingsModalWidget widget = OpenControls();

        this.ClickRow(widget, settings, GameAction.Jump);
        _ = Poll(widget, settings, Key.Tab);
        widget.CapturingAction.Should().Be(GameAction.Jump, "Tab walks a window's controls");

        this.ClickRow(widget, settings, GameAction.LockTarget);
        _ = Poll(widget, settings, Key.Tab);
        settings.Keys[GameAction.LockTarget].Should().Be(InputBinding.Of(InputKey.Tab));
    }

    [Fact]
    public void Assign_SwapThatWouldHandTabToAnotherAction_ClearsItInstead()
    {
        KeyBindings keys = new();

        _ = keys.Assign(GameAction.LockTarget, InputBinding.Of(InputKey.Space));

        keys[GameAction.LockTarget].Should().Be(InputBinding.Of(InputKey.Space));
        keys[GameAction.Jump].Should().Be(InputBinding.None);
    }

    [Theory]
    [InlineData(InputKey.F11)]
    [InlineData(InputKey.F9)]
    public void FullscreenShortcut_ItsKey_TogglesTheWindow(InputKey key)
    {
        KeyBindings keys = new();
        _ = keys.Assign(GameAction.Fullscreen, InputBinding.Of(key));

        Press((Key)key, keys, capturing: false).Received(1).SetDisplayMode(WindowDisplayMode.Borderless);
    }

    [Fact]
    public void FullscreenShortcut_WhileARowWaitsOrOnItsOldKey_DoesNothing()
    {
        KeyBindings keys = new();

        Press(Key.F11, keys, capturing: true).DidNotReceive().SetDisplayMode(Arg.Any<WindowDisplayMode>());
        _ = keys.Assign(GameAction.Fullscreen, InputBinding.Of(InputKey.F9));
        Press(Key.F11, keys, capturing: false).DidNotReceive().SetDisplayMode(Arg.Any<WindowDisplayMode>());
    }

    [Fact]
    public void Fullscreen_TakesOnlyAKeyThatTypesNothing()
    {
        UiSettings settings = UiSettings.LoadOrDefault(_path);
        SettingsModalWidget widget = OpenControls();
        this.ClickRow(widget, settings, GameAction.Fullscreen);

        _ = Poll(widget, settings, Key.P);
        widget.CapturingAction.Should().Be(GameAction.Fullscreen, "a letter would switch the window while typing");
        _ = Poll(widget, settings, Key.F12);

        settings.Keys[GameAction.Fullscreen].Should().Be(InputBinding.Of(InputKey.F12));
        settings.Keys[GameAction.Screenshot].Should().Be(InputBinding.Of(InputKey.F11), "a key in use swaps");

        _ = settings.Keys.Assign(GameAction.Jump, InputBinding.Of(InputKey.F12));
        settings.Keys[GameAction.Fullscreen].Should().Be(InputBinding.None, "a letter would switch the window while typing, so the swap clears it");
    }

    private static IGameWindow Press(Key key, KeyBindings keys, bool capturing)
    {
        bool[] down = new bool[512];
        down[(int)key] = true;
        IInputState input = Substitute.For<IInputState>();
        input.Keyboard.Returns(new KeyboardSnapshot(down, new bool[512]));
        input.Mouse.Returns(new MouseSnapshot(Vector2.Zero, Vector2.Zero, Vector2.Zero, new bool[16], new bool[16]));
        IGameWindow window = Substitute.For<IGameWindow>();
        window.Input.Returns(input);
        window.DisplayMode.Returns(WindowDisplayMode.Windowed);
        window.LastFullMode.Returns(WindowDisplayMode.Borderless);
        FullscreenShortcut.Apply(window, new Scene(capturing), keys);
        return window;
    }

    private sealed record Scene(bool IsCapturingKey) : IKeyCaptureHost;

    private static SettingsModalWidget OpenControls()
    {
        SettingsModalWidget widget = new();
        widget.SelectTab(SettingsPage.Controls);
        return widget;
    }

    private void ClickRow(SettingsModalWidget widget, UiSettings settings, GameAction action)
    {
        (float ox, float oy, _, _) = SettingsModalLayout.Frame(SettingsPage.Controls, Width, Height);
        _ = widget.HandleClick(Center(SettingsModalLayout.GetControlRowRect(ox, oy, action)), settings, Width, Height);
    }

    private static Vector2 Center(RectangleF rect) => new(rect.X + (rect.Width * 0.5f), rect.Y + (rect.Height * 0.5f));

    private static bool Poll(SettingsModalWidget widget, UiSettings settings, params Key[] pressed)
    {
        bool[] down = new bool[512];
        foreach (Key key in pressed)
        {
            down[(int)key] = true;
        }

        return widget.PollKeyCapture(
            new KeyboardSnapshot(down, new bool[512]),
            new MouseSnapshot(Vector2.Zero, Vector2.Zero, Vector2.Zero, new bool[16], new bool[16]),
            settings, Vector2.Zero, Width, Height, inWorld: true);
    }
}
