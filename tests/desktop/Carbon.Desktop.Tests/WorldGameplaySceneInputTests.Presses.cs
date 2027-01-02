// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Linq;
using System.Numerics;
using Carbon.App.Abstractions.Chat;
using Carbon.App.Abstractions.Configuration.Input;
using Carbon.App.Hud.Chat;
using Carbon.Contracts.Maps.Building;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Windowing.Input;
using Carbon.Maps.Building.Structures;
using FluentAssertions;
using NSubstitute;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>A press has one owner: whoever takes it keeps it until the button is up.</summary>
public sealed partial class WorldGameplaySceneInputTests
{
    private static readonly Vector2 s_ground = new(640f, 250f);

    /// <summary>What the press starts on.</summary>
    public enum PressedOn
    {
        /// <summary>The world.</summary>
        World,

        /// <summary>The close cross of the inventory.</summary>
        WindowCross,

        /// <summary>A hotbar slot.</summary>
        HudButton,

        /// <summary>A chat tab.</summary>
        ChatTab,
    }

    [Theory]
    [InlineData(PressedOn.World, true)]
    [InlineData(PressedOn.WindowCross, false)]
    [InlineData(PressedOn.HudButton, false)]
    [InlineData(PressedOn.ChatTab, false)]
    public void HeldButton_RepeatsOnlyAPressThatStruckInTheWorld(PressedOn on, bool strikes)
    {
        Vector2 at = this.Prepare(on);

        this.Hold(at, wasDown: false);
        _session.ClearReceivedCalls();
        _session.Bag.ClearReceivedCalls();
        _session.Building.ClearReceivedCalls();
        for (int frame = 0; frame < 3; frame++)
        {
            this.Hold(s_ground);
        }

        this.Strikes().Should().Be(strikes ? 3 : 0);
        if (on == PressedOn.ChatTab)
        {
            this.Hud.Chat.View.Tab.Should().Be(ChatTab.Whisper, "the chat took the press");
        }
    }

    [Fact]
    public void HeldBlow_AFallLetsGoOfIt_AndItDoesNotResumeWhenTheHeroStands()
    {
        this.Hold(s_ground, wasDown: false);
        this.Hold(s_ground);
        this.Strikes().Should().Be(2);
        _session.ClearReceivedCalls();

        _session.Death.IsDown.Returns(true);
        this.Hold(s_ground);
        this.Hold(s_ground);
        _session.Death.IsDown.Returns(false);
        this.Hold(s_ground);

        this.Strikes().Should().Be(0);
    }

    [Fact]
    public void Down_ANewPressAndTheWorldKeys_DoNothing()
    {
        _session.Death.IsDown.Returns(true);

        this.Hold(s_ground, wasDown: false);
        this.Hold(s_ground, key: Key.F);

        this.Strikes().Should().Be(0);
        _session.DidNotReceiveWithAnyArgs().TryHarvestNearbyProp();
    }

    [Fact]
    public void HeldPress_FromTheWorld_GoesOnAfterAWindowOpenedAndClosed()
    {
        this.Hold(s_ground, wasDown: false);
        this.Hold(s_ground, key: Key.E);
        _scene.HudOverlay!.PlayerWindow.IsOpen.Should().BeTrue();
        this.Hold(s_ground);
        this.Hold(s_ground, key: Key.E);
        _scene.HudOverlay!.PlayerWindow.IsOpen.Should().BeFalse();
        _session.ClearReceivedCalls();
        _session.Bag.ClearReceivedCalls();
        _session.Building.ClearReceivedCalls();

        this.Hold(s_ground);

        this.Strikes().Should().Be(1);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void HeldPress_BegunWhileAWindowWasOpen_NeverStrikesAfterItClosed(bool afterAWorldPress)
    {
        if (afterAWorldPress)
        {
            this.Hold(s_ground, wasDown: false);
            this.Frame();
        }

        this.Press(Key.E);
        this.Hold(s_ground, wasDown: false);
        this.Hold(s_ground, key: Key.E);
        _scene.HudOverlay!.PlayerWindow.IsOpen.Should().BeFalse();
        _session.ClearReceivedCalls();
        _session.Bag.ClearReceivedCalls();
        _session.Building.ClearReceivedCalls();

        this.Hold(s_ground);
        this.Hold(s_ground);

        this.Strikes().Should().Be(0);
    }

    [Theory]
    [InlineData(false, 3)]
    [InlineData(true, 0)]
    public void HeldAttackKey_FollowsTheSameRule(bool pressedUnderAWindow, int expected)
    {
        _ = _scene.Settings.Keys.Bindings.Assign(GameAction.Attack, InputBinding.Of(InputKey.H));
        if (pressedUnderAWindow)
        {
            this.Press(Key.E);
        }

        this.HoldKey(Key.H, wasDown: false);
        if (pressedUnderAWindow)
        {
            this.HoldKey(Key.H, alsoPressed: Key.Escape);
        }

        _session.ClearReceivedCalls();
        _session.Bag.ClearReceivedCalls();
        _session.Building.ClearReceivedCalls();
        for (int frame = 0; frame < 3; frame++)
        {
            this.HoldKey(Key.H);
        }

        this.Strikes().Should().Be(expected);
    }

    [Fact]
    public void BuildDrag_EndsWithoutBuildingWhenAWindowTakesTheInput()
    {
        this.Hud.BuildPalette.IsOpen = true;
        this.Hud.BuildPalette.SelectStructure(StructureKind.WoodWall, StructureCategory.Wall);
        this.Hold(s_ground, wasDown: false);
        this.Hud.BuildPalette.IsDragging.Should().BeTrue();

        this.Hold(s_ground, key: Key.E);
        this.Frame();
        this.Press(Key.E);
        this.Frame();

        this.Hud.BuildPalette.IsDragging.Should().BeFalse();
        _session.ReceivedCalls().Concat(_session.Building.ReceivedCalls()).Concat(_session.Bag.ReceivedCalls()).Select(call => call.GetMethodInfo().Name)
            .Should().NotContain(name => name.StartsWith("TryPlaceStructure", StringComparison.Ordinal));
    }

    private int Strikes() => _session.ReceivedCalls().Count(call => call.GetMethodInfo().Name == nameof(_session.TryTriggerPrimaryAction));

    // Readies the screen and returns where the press lands.
    private Vector2 Prepare(PressedOn on)
    {
        this.Frame();
        switch (on)
        {
            case PressedOn.World:
                return s_ground;
            case PressedOn.WindowCross:
                this.Press(Key.E);
                return this.FindPoint(p => _scene.HudOverlay!.State.Windows.Current!.HitCloseButton(p, 1280, 720));
            case PressedOn.HudButton:
                return this.FindPoint(p => _scene.HudOverlay!.Elements.Hotbar.TryHitTestHotbar(p, 1280, 720, out _));
            case PressedOn.ChatTab:
                // The closed chat takes no click; the pointer over it brings its box and tabs.
                RectangleF full = ChatPanelLayout.GetPanelRect(1280, 720);
                RectangleF box = ChatPanelLayout.GetBoxRect(in full, 0f);
                Vector2 tab = Centre(ChatPanelLayout.GetTabRect(in box, ChatTab.Whisper));
                this.Move(new Vector2(box.X + 40f, full.Bottom - 3f));
                this.Move(tab);
                return tab;
            default:
                throw new ArgumentOutOfRangeException(nameof(on), on, null);
        }
    }

    private Vector2 FindPoint(Func<Vector2, bool> hit)
    {
        for (float y = 2f; y < 720f; y += 6f)
        {
            for (float x = 2f; x < 1280f; x += 6f)
            {
                if (hit(new Vector2(x, y)))
                {
                    return new Vector2(x + 2f, y + 2f);
                }
            }
        }

        throw new InvalidOperationException("nothing on the screen answers");
    }

    // One frame with the left button down, and optionally a key going down.
    private void Hold(Vector2 at, bool wasDown = true, Key? key = null)
    {
        bool[] down = new bool[8];
        bool[] previous = new bool[8];
        down[(int)MouseButton.Left] = true;
        previous[(int)MouseButton.Left] = wasDown;
        _mouse = new MouseSnapshot(at, at, Vector2.Zero, down, previous);
        if (key is Key pressed)
        {
            bool[] keys = new bool[512];
            keys[(int)pressed] = true;
            _keyboard = new KeyboardSnapshot(keys, new bool[512]);
        }

        this.Frame();
    }

    private void HoldKey(Key held, bool wasDown = true, Key? alsoPressed = null)
    {
        bool[] down = new bool[512];
        bool[] previous = new bool[512];
        down[(int)held] = true;
        previous[(int)held] = wasDown;
        if (alsoPressed is Key other)
        {
            down[(int)other] = true;
        }

        _keyboard = new KeyboardSnapshot(down, previous);
        this.Frame();
    }
}
