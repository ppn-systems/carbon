// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;
using Carbon.Desktop.Abstractions.Configuration.Input;
using Carbon.Desktop.Input;
using Carbon.Graphics.Windowing.Input;
using FluentAssertions;
using Silk.NET.Input;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>Whose a mouse press is: decided when the button goes down, and kept until it is let go.</summary>
public sealed class PressOwnersTests
{
    private readonly KeyBindings _keys = new();
    private readonly PressOwners _owners = new();

    [Theory]
    [InlineData((int)PointerPlace.Open, true, true)]
    [InlineData((int)PointerPlace.BesideWindow, true, true)]
    [InlineData((int)PointerPlace.Plate, true, false)]
    [InlineData((int)PointerPlace.Window, true, false)]
    public void Decide_AttackOnTheLeftButton_IsAClickAsWellOnlyInTheWorld(int place, bool click, bool action)
    {
        PressShare share = this.Down(MouseButton.Left, (PointerPlace)place);

        share.Clicks(InputButton.Left).Should().Be(click);
        share.Acts(InputButton.Left).Should().Be(action);
    }

    [Theory]
    [InlineData((int)PointerPlace.Open, false, true)]
    [InlineData((int)PointerPlace.Window, false, true)]
    [InlineData((int)PointerPlace.MapWindow, true, false)]
    [InlineData((int)PointerPlace.Plate, true, false)]
    public void Decide_AnActionOnTheMiddleButton_IsKeptWhereNothingUsesTheButton(int place, bool click, bool action)
    {
        _ = _keys.Assign(GameAction.Codex, InputBinding.Of(InputButton.Middle));

        PressShare share = this.Down(MouseButton.Middle, (PointerPlace)place);

        share.Clicks(InputButton.Middle).Should().Be(click);
        share.Acts(InputButton.Middle).Should().Be(action);
    }

    [Theory]
    [InlineData((int)PointerPlace.Radar, false)]
    [InlineData((int)PointerPlace.MapWindow, true)]
    public void Decide_APingOnAMouseButton_ReachesTheRadarAndTheWorldMap(int place, bool clickToo)
    {
        _ = _keys.Assign(GameAction.Ping, InputBinding.Of(InputButton.Right));

        PressShare share = this.Down(MouseButton.Right, (PointerPlace)place);

        share.Acts(InputButton.Right).Should().BeTrue();
        share.Clicks(InputButton.Right).Should().Be(clickToo);
    }

    [Theory]
    [InlineData((int)PointerPlace.Plate, false)]
    [InlineData((int)PointerPlace.Slots, true)]
    public void Decide_ARightPressWithAnAction_IsOnlyTheHotbarsOnAPlate(int place, bool click)
    {
        _ = _keys.Assign(GameAction.Codex, InputBinding.Of(InputButton.Right));

        PressShare share = this.Down(MouseButton.Right, (PointerPlace)place);

        share.Clicks(InputButton.Right).Should().Be(click);
        share.Acts(InputButton.Right).Should().BeFalse();
    }

    [Fact]
    public void Decide_AHeldButton_KeepsItsOwnerWhereverThePointerGoes()
    {
        _ = this.Down(MouseButton.Left, PointerPlace.Window);

        PressShare held = this.Held(MouseButton.Left, PointerPlace.Open);

        held.Clicks(InputButton.Left).Should().BeTrue("a drag that left the window is still the window's");
        held.Acts(InputButton.Left).Should().BeFalse("and it does not strike out there");
    }

    [Fact]
    public void Decide_TheNextPress_IsDecidedAfresh()
    {
        _ = this.Down(MouseButton.Left, PointerPlace.Window);

        PressShare next = this.Down(MouseButton.Left, PointerPlace.Open);

        next.Acts(InputButton.Left).Should().BeTrue();
    }

    [Theory]
    [InlineData((int)PointerPlace.Open)]
    [InlineData((int)PointerPlace.Plate)]
    [InlineData((int)PointerPlace.Window)]
    public void Decide_ASideButton_IsNeverThePointers(int place)
    {
        _ = _keys.Assign(GameAction.Codex, InputBinding.Of(InputButton.Button4));

        this.Down(MouseButton.Button4, (PointerPlace)place).Acts(InputButton.Button4).Should().BeTrue();
    }

    [Fact]
    public void Decide_ALeftPressThatOnlyFiresAnAction_StillClosesWhatIsOpenOnTheHud()
    {
        _ = _keys.Assign(GameAction.Codex, InputBinding.Of(InputButton.Left));

        this.Down(MouseButton.Left, PointerPlace.Open).DismissesMenus.Should().BeTrue();
        this.Held(MouseButton.Left, PointerPlace.Open).DismissesMenus.Should().BeFalse("only the press does");
        this.Down(MouseButton.Left, PointerPlace.Plate).DismissesMenus.Should().BeFalse();
    }

    [Fact]
    public void Decide_APingOnTheLeftButtonOverTheRadar_StillClosesWhatIsOpenOnTheHud()
    {
        _ = _keys.Assign(GameAction.Ping, InputBinding.Of(InputButton.Left));

        this.Down(MouseButton.Left, PointerPlace.Radar).DismissesMenus.Should().BeTrue();
    }

    private PressShare Down(MouseButton button, PointerPlace place) => this.Decide(button, pressed: true, place);

    private PressShare Held(MouseButton button, PointerPlace place) => this.Decide(button, pressed: false, place);

    private PressShare Decide(MouseButton button, bool pressed, PointerPlace place)
    {
        bool[] down = new bool[8];
        bool[] before = new bool[8];
        down[(int)button] = true;
        before[(int)button] = !pressed;
        return _owners.Decide(new MouseSnapshot(Vector2.Zero, Vector2.Zero, Vector2.Zero, down, before), _keys, place);
    }
}
