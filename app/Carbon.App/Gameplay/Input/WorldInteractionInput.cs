// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.App.Abstractions.Session;
using Carbon.App.Hud.Composition;
using Carbon.App.Rendering.Composition.Passes;
using Carbon.App.Gameplay.Input.WorldPresses;
using Carbon.App.Gameplay.Interaction;
using Carbon.App.Gameplay.Trade;
using Carbon.App.Input;

namespace Carbon.App.Gameplay.Input;

/// <summary>
/// One frame of the world scene's input while no window is open, run in order. What a mouse button means stands in
/// <see cref="PressOrder"/>; building, striking and casting are their own classes.
/// </summary>
internal sealed class WorldInteractionInput
{
    private readonly IWorldSession _session;
    private readonly HudOverlay _hud;
    private readonly InteractionKeys _keys;
    private readonly PointerOverHud _pointer;
    private readonly ChargeAiming _charges;
    private readonly BuildGesture _building;
    private readonly SkillCasting _skills;
    private readonly Striking _striking;
    private readonly DemolishPress _demolish;
    private readonly PressList _left;
    private readonly PressList _right;
    private readonly PressList _middle;
    private readonly PressList _downLeft;
    private readonly PressList _downMiddle;
    private bool _hadTheFrame;
    private bool _attackHeld;

    /// <summary>Initializes a new instance of the <see cref="WorldInteractionInput"/> class.</summary>
    /// <param name="session">World session.</param>
    /// <param name="hud">The HUD (hit tests).</param>
    /// <param name="interaction">Interact and door keys.</param>
    /// <param name="traders">Trader clicks.</param>
    /// <param name="windows">Opens the window an NPC or a structure offers.</param>
    public WorldInteractionInput(IWorldSession session, HudOverlay hud, InteractionController interaction, TraderSearch traders, IWindowOpener windows)
    {
        _session = session ?? throw new ArgumentNullException(nameof(session));
        _hud = hud ?? throw new ArgumentNullException(nameof(hud));
        ArgumentNullException.ThrowIfNull(interaction);
        ArgumentNullException.ThrowIfNull(traders);
        ArgumentNullException.ThrowIfNull(windows);
        _keys = new InteractionKeys(session, session, interaction, windows);
        _pointer = new PointerOverHud(session, hud);
        _building = new BuildGesture(session.Building, session, session, hud);
        _skills = new SkillCasting(session, session, session);
        _charges = new ChargeAiming(session, session, session, session.Duels);
        _striking = new Striking(session, session, session, session, session.Duels, hud, _pointer, _charges);
        _demolish = new DemolishPress(session.Building);
        _left = PressOrder.Left(session, hud, _pointer, traders, windows, _skills, _striking);
        _right = PressOrder.Right(session, hud, _pointer, _demolish);
        _middle = PressOrder.Middle(session, hud, _pointer);
        _downLeft = PressOrder.LeftWhileDown(session, hud, _pointer);
        _downMiddle = PressOrder.MiddleWhileDown(session, hud);
    }

    /// <summary>Gets the charge to show on the aimed tile: none with the pointer over the HUD or a build tool chosen.</summary>
    public ChargeAim ChargeAimAt(Vector2 mouseScreen, Vector2 cursor, int width, int height) =>
        _hud.State.BuildPalette.HasActiveTool || _pointer.PlaceOf(mouseScreen, width, height) != PointerPlace.Open
            ? default
            : _charges.Look(cursor);

    /// <summary>Remembers the last walking direction, which the skill bar aims along.</summary>
    /// <param name="move">This frame's movement input.</param>
    public void TrackMoveDirection(Vector2 move) => _skills.TrackMoveDirection(move);

    /// <summary>
    /// Hears of every frame's input, whoever takes it (<see cref="Striking"/>). A build drag whose last frame the world did
    /// not get ends here, without building.
    /// </summary>
    /// <param name="input">This frame's input.</param>
    public void Hear(in DesktopInputFrame input)
    {
        _striking.Hear(input.AttackPressed, input.AttackDown);
        if (!_hadTheFrame)
        {
            _building.Cancel();
        }

        _hadTheFrame = false;
    }

    /// <summary>Takes whether the attack was held in this frame's world input; a frame the world did not get holds nothing.</summary>
    public bool TakeAttackHeld()
    {
        bool held = _attackHeld;
        _attackHeld = false;
        return held;
    }

    /// <summary>Handles one frame of world input; call only while no window is open.</summary>
    /// <param name="input">This frame's input.</param>
    /// <param name="cursor">The cursor in world units.</param>
    /// <param name="width">Viewport width.</param>
    /// <param name="height">Viewport height.</param>
    public void Handle(in DesktopInputFrame input, Vector2 cursor, int width, int height)
    {
        _hadTheFrame = true;
        _attackHeld = input.AttackDown;
        _hud.PlayerWindow.PutDown();
        float tileSize = _session.ChunkWorld.TileSize;
        WorldPress press = new(input, cursor, (int)MathF.Floor(cursor.X / tileSize), (int)MathF.Floor(cursor.Y / tileSize), width, height, _hud.State.IsVisible);
        if (_session.Death.IsDown)
        {
            this.HandleWhileDown(in press);
            return;
        }

        _building.Rotate(input.RotateBlueprintPressed);
        _building.EndDrag(in press);
        _building.Wheel(in press);

        if (input.LeftClickPressed)
        {
            _ = _left.Offer(in press);
        }
        else
        {
            _striking.Repeat(in press);
        }

        // An attack bound away from the left button strikes on its own press; the click above is then only a click.
        if (input.AttackPressed && !input.LeftClickPressed && !_hud.State.BuildPalette.HasActiveTool)
        {
            _striking.Press(cursor);
        }

        if (input.SkillSlotPressed is byte slot)
        {
            _skills.CastSlot(slot, cursor);
        }

        _keys.Handle(in input, cursor);
        this.HandleButtons(in press);
    }

    // A fall lets go of what was held, so it does not go on by itself when the hero stands up.
    private void HandleWhileDown(in WorldPress press)
    {
        _attackHeld = false;
        _striking.LetGo();
        _building.Cancel();
        _keys.LetGo();
        if (press.Input.LeftClickPressed)
        {
            _ = _downLeft.Offer(in press);
        }

        if (press.Input.MiddleClickPressed || press.Input.PingPressed)
        {
            _ = _downMiddle.Offer(in press);
        }
    }

    private void HandleButtons(in WorldPress press)
    {
        bool rightPress = press.Input.RightClickPressed;
        if (rightPress)
        {
            _ = _right.Offer(in press);
        }

        // The demolish key pulls down on its own; a right press in the world with it does that once, above.
        if (press.Input.DemolishStructurePressed && (!rightPress || _pointer.IsOver(in press)))
        {
            _ = _demolish.TryHandle(in press);
        }

        if (press.Input.MiddleClickPressed || press.Input.PingPressed)
        {
            _ = _middle.Offer(in press);
        }
    }
}
