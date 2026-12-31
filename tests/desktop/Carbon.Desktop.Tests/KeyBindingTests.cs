// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Numerics;
using Carbon.Desktop.Abstractions.Configuration.Input;
using Carbon.Desktop.Abstractions.Configuration.Settings;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Hud.Settings;
using Carbon.Desktop.Input;
using Carbon.Desktop.Menu;
using Carbon.Desktop.Tests.Fakes;
using Carbon.Desktop.Ui.Fonts;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Windowing.Abstractions;
using Carbon.Graphics.Windowing.Configuration;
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
    private readonly UiScaleState _ui = new(static () => null);
    private SettingsEffects? _effects;
    private const int Width = 1280;
    private const int Height = 720;

    private readonly ILocalizer _previous = GameText.Current;
    private readonly Localizer _localizer = new(LocaleCatalog.Load(LocaleCatalog.TryFindDirectory()!));
    private readonly string _path = Path.Combine(Path.GetTempPath(), $"carbon-keys-{Guid.NewGuid():N}.ini");

    public KeyBindingTests() => GameText.Current = _localizer;

    public void Dispose()
    {
        _effects?.Dispose();
        _ui.Dispose();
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
        UiSettingsStore store = new(_path);
        UiSettings settings = store.Settings;
        _ = settings.Keys.Bindings.Assign(GameAction.Jump, InputBinding.Of(InputButton.Button4));
        _ = settings.Keys.Bindings.Assign(GameAction.Skill1, InputBinding.Of(InputKey.I, ctrl: true));
        _ = settings.Keys.Bindings.Assign(GameAction.Drop, InputBinding.None);
        store.SaveAll();

        string[] section = [.. File.ReadAllLines(_path).Where(static l => l.StartsWith("keys.", StringComparison.Ordinal))];
        section.Should().BeEquivalentTo("keys.jump = mouse_button4", "keys.skill_slot_1 = ctrl_i", "keys.drop = none");
        SettingsFiles.Load(_path).Keys.Bindings.SameAs(settings.Keys.Bindings).Should().BeTrue();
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
        File.WriteAllText(_path, "keys." + line + "\n");

        SettingsFiles.Load(_path).Keys.Bindings.SameAs(new KeyBindings()).Should().BeTrue();
    }

    [Theory]
    [InlineData("keys.inventory = C\nkeys.craft = nonsense\n", GameAction.Inventory, GameAction.Craft)]
    [InlineData("keys.inventory = nonsense\nkeys.craft = E\n", GameAction.Craft, GameAction.Inventory)]
    public void Load_SwappedPairWithOneBadLine_LeavesTheOtherActionWithoutAKey(string lines, GameAction stored, GameAction bad)
    {
        File.WriteAllText(_path, lines);

        KeyBindings keys = SettingsFiles.Load(_path).Keys.Bindings;

        keys[stored].Should().Be(KeyBindings.Default(bad), "what the file holds wins over a default");
        keys[bad].Should().Be(InputBinding.None, "its default is taken");
        BoundOf(keys).Should().OnlyHaveUniqueItems();
    }

    [Fact]
    public void Load_TwoLinesWithOneKey_TheFirstCountsAndTheSecondActionKeepsItsDefault()
    {
        File.WriteAllText(_path, "keys.craft = ctrl_k\nkeys.forge = ctrl_k\n");

        KeyBindings keys = SettingsFiles.Load(_path).Keys.Bindings;

        keys[GameAction.Craft].Should().Be(InputBinding.Of(InputKey.K, ctrl: true));
        keys[GameAction.Forge].Should().Be(KeyBindings.Default(GameAction.Forge));
        BoundOf(keys).Should().OnlyHaveUniqueItems();
    }

    [Fact]
    public void Load_SwappedPair_IsReadBackAsItStands()
    {
        File.WriteAllText(_path, "keys.inventory = C\nkeys.craft = E\n");

        KeyBindings keys = SettingsFiles.Load(_path).Keys.Bindings;

        keys[GameAction.Inventory].Should().Be(InputBinding.Of(InputKey.C));
        keys[GameAction.Craft].Should().Be(InputBinding.Of(InputKey.E));
    }

    private static IEnumerable<InputBinding> BoundOf(KeyBindings keys) =>
        Enum.GetValues<GameAction>().Select(action => keys[action]).Where(static binding => binding != InputBinding.None);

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
        UiSettingsStore store = new(_path);
        UiSettings settings = store.Settings;
        SettingsModalWidget widget = this.OpenControls(store);

        this.ClickRow(widget, GameAction.Inventory);
        widget.Controls.Capturing.Should().Be(GameAction.Inventory);
        Poll(widget, Key.C).Should().BeTrue("the frame belongs to the row");

        widget.Controls.Capturing.Should().BeNull();
        settings.Keys.Bindings[GameAction.Inventory].Should().Be(InputBinding.Of(InputKey.C));
        settings.Keys.Bindings[GameAction.Craft].Should().Be(InputBinding.Of(InputKey.E), "a key in use swaps");
        SettingsFiles.Load(_path).Keys.Bindings.SameAs(settings.Keys.Bindings).Should().BeTrue();
        GameText.KeyName(GameAction.Inventory).Should().Be("C");
    }

    [Fact]
    public void ControlsPage_Escape_CancelsAndStaysOnThePage()
    {
        UiSettingsStore store = new(_path);
        UiSettings settings = store.Settings;
        SettingsModalWidget widget = this.OpenControls(store);
        this.ClickRow(widget, GameAction.Jump);

        Poll(widget, Key.Escape).Should().BeTrue("Escape is the row's, not the menu's");

        widget.Controls.Capturing.Should().BeNull();
        widget.CurrentPage.Should().Be(SettingsPage.Controls);
        settings.Keys.Bindings.SameAs(new KeyBindings()).Should().BeTrue();
    }

    [Fact]
    public void ControlsPage_Delete_Clears()
    {
        UiSettingsStore store = new(_path);
        UiSettings settings = store.Settings;
        SettingsModalWidget widget = this.OpenControls(store);
        this.ClickRow(widget, GameAction.Jump);

        _ = Poll(widget, Key.Delete);

        settings.Keys.Bindings[GameAction.Jump].Should().Be(InputBinding.None);
        GameText.KeyName(GameAction.Jump).Should().Be("—");
    }

    [Fact]
    public void ControlsPage_CtrlWithAKey_BindsBothAndAModifierAloneBindsOnRelease()
    {
        UiSettingsStore store = new(_path);
        UiSettings settings = store.Settings;
        SettingsModalWidget widget = this.OpenControls(store);

        this.ClickRow(widget, GameAction.Jump);
        _ = Poll(widget, Key.ControlLeft);
        widget.Controls.Capturing.Should().NotBeNull("a held Ctrl waits for the key");
        _ = Poll(widget, Key.ControlLeft, Key.I);
        settings.Keys.Bindings[GameAction.Jump].Should().Be(InputBinding.Of(InputKey.I, ctrl: true));

        this.ClickRow(widget, GameAction.Jump);
        _ = Poll(widget, Key.ControlRight);
        _ = Poll(widget);
        settings.Keys.Bindings[GameAction.Jump].Should().Be(InputBinding.Of(InputKey.ControlLeft));
    }

    [Theory]
    [InlineData(MouseButton.Left)]
    [InlineData(MouseButton.Right)]
    [InlineData(MouseButton.Middle)]
    [InlineData(MouseButton.Button4)]
    [InlineData(MouseButton.Button5)]
    public void ControlsPage_MouseButton_Binds(MouseButton button)
    {
        UiSettingsStore store = new(_path);
        UiSettings settings = store.Settings;
        SettingsModalWidget widget = this.OpenControls(store);
        this.ClickRow(widget, GameAction.Jump);
        bool[] down = new bool[16];
        down[(int)button] = true;

        _ = widget.Controls.Poll(
            new KeyboardSnapshot(new bool[512], new bool[512]),
            new MouseSnapshot(Vector2.Zero, Vector2.Zero, Vector2.Zero, down, new bool[16]),
            Vector2.Zero, Width, Height, inWorld: true);

        settings.Keys.Bindings[GameAction.Jump].Should().Be(InputBinding.Of((InputButton)button));
    }

    [Fact]
    public void ControlsPage_FixedKey_KeepsWaiting()
    {
        UiSettingsStore store = new(_path);
        SettingsModalWidget widget = this.OpenControls(store);
        this.ClickRow(widget, GameAction.Jump);

        _ = Poll(widget, Key.Up);

        widget.Controls.Capturing.Should().Be(GameAction.Jump);
    }

    [Fact]
    public void ControlsPage_ResetToDefaults_RestoresEveryBindingAndSaves()
    {
        UiSettingsStore store = new(_path);
        UiSettings settings = store.Settings;
        _ = settings.Keys.Bindings.Assign(GameAction.Jump, InputBinding.Of(InputKey.I));
        SettingsModalWidget widget = this.OpenControls(store);
        (float ox, float oy, _, _) = SettingsModalLayout.Frame(SettingsPage.Controls, Width, Height);

        _ = widget.HandleClick(Center(SettingsModalLayout.GetControlsResetRect(ox, oy)), Width, Height, default);

        settings.Keys.Bindings.SameAs(new KeyBindings()).Should().BeTrue();
        SettingsFiles.Load(_path).Keys.Bindings.SameAs(new KeyBindings()).Should().BeTrue();
    }

    [Theory]
    [InlineData("reset")]
    [InlineData("done")]
    [InlineData("close")]
    public void ControlsPage_LeftClickOnAButtonWhileARowWaits_CancelsAndIsAClick(string button)
    {
        UiSettingsStore store = new(_path);
        UiSettings settings = store.Settings;
        SettingsModalWidget widget = this.OpenControls(store);
        this.ClickRow(widget, GameAction.Jump);
        (float ox, float oy, float width, _) = SettingsModalLayout.Frame(SettingsPage.Controls, Width, Height);
        RectangleF target = button == "reset"
            ? SettingsModalLayout.GetControlsResetRect(ox, oy)
            : button == "done" ? SettingsModalLayout.GetDoneButtonRect(ox, oy, width, SettingsPage.Controls) : widget.CloseRect(Width, Height, isOwnWorld: false);
        bool[] down = new bool[16];
        down[(int)MouseButton.Left] = true;

        bool taken = widget.Controls.Poll(
            new KeyboardSnapshot(new bool[512], new bool[512]),
            new MouseSnapshot(Center(target), Center(target), Vector2.Zero, down, new bool[16]),
            Center(target), Width, Height, inWorld: true);

        taken.Should().BeFalse("the click goes on to the button");
        widget.Controls.Capturing.Should().BeNull();
        settings.Keys.Bindings.SameAs(new KeyBindings()).Should().BeTrue();
    }

    [Fact]
    public void ControlsPage_Tab_BindsTheTargetLockOnly()
    {
        UiSettingsStore store = new(_path);
        UiSettings settings = store.Settings;
        _ = settings.Keys.Bindings.Assign(GameAction.LockTarget, InputBinding.Of(InputKey.H));
        SettingsModalWidget widget = this.OpenControls(store);

        this.ClickRow(widget, GameAction.Jump);
        _ = Poll(widget, Key.Tab);
        widget.Controls.Capturing.Should().Be(GameAction.Jump, "Tab walks a window's controls");

        this.ClickRow(widget, GameAction.LockTarget);
        _ = Poll(widget, Key.Tab);
        settings.Keys.Bindings[GameAction.LockTarget].Should().Be(InputBinding.Of(InputKey.Tab));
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
        UiSettingsStore store = new(_path);
        UiSettings settings = store.Settings;
        SettingsModalWidget widget = this.OpenControls(store);
        this.ClickRow(widget, GameAction.Fullscreen);

        _ = Poll(widget, Key.P);
        widget.Controls.Capturing.Should().Be(GameAction.Fullscreen, "a letter would switch the window while typing");
        _ = Poll(widget, Key.F12);

        settings.Keys.Bindings[GameAction.Fullscreen].Should().Be(InputBinding.Of(InputKey.F12));
        settings.Keys.Bindings[GameAction.Screenshot].Should().Be(InputBinding.Of(InputKey.F11), "a key in use swaps");

        _ = settings.Keys.Bindings.Assign(GameAction.Jump, InputBinding.Of(InputKey.F12));
        settings.Keys.Bindings[GameAction.Fullscreen].Should().Be(InputBinding.None, "a letter would switch the window while typing, so the swap clears it");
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

    // What the program does with a changed setting is done here too.
    private SettingsModalWidget OpenControls(UiSettingsStore store)
    {
        _effects?.Dispose();
        _effects = new SettingsEffects(store, _ui, audio: null, static () => { });
        SettingsModalWidget widget = new(store);
        widget.SelectTab(SettingsPage.Controls);
        return widget;
    }

    private void ClickRow(SettingsModalWidget widget, GameAction action)
    {
        (float ox, float oy, _, _) = SettingsModalLayout.Frame(SettingsPage.Controls, Width, Height);
        _ = widget.HandleClick(Center(SettingsModalLayout.GetControlRowRect(ox, oy, action)), Width, Height, default);
    }

    private static Vector2 Center(RectangleF rect) => new(rect.X + (rect.Width * 0.5f), rect.Y + (rect.Height * 0.5f));

    private static bool Poll(SettingsModalWidget widget, params Key[] pressed)
    {
        bool[] down = new bool[512];
        foreach (Key key in pressed)
        {
            down[(int)key] = true;
        }

        return widget.Controls.Poll(
            new KeyboardSnapshot(down, new bool[512]),
            new MouseSnapshot(Vector2.Zero, Vector2.Zero, Vector2.Zero, new bool[16], new bool[16]),
            Vector2.Zero, Width, Height, inWorld: true);
    }
}
