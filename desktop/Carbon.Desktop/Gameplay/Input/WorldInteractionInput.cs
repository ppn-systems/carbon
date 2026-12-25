// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Desktop.Abstractions.Session;
using Carbon.Desktop.Gameplay.Interaction;
using Carbon.Desktop.Gameplay.Trade;
using Carbon.Desktop.Hud;
using Carbon.Desktop.Input;

namespace Carbon.Desktop.Gameplay.Input;

/// <summary>
/// One frame of the world scene's input while no window is open, run in order. What a mouse button means stands in
/// <see cref="PressOrder"/>; building, striking and casting are their own classes.
/// </summary>
internal sealed class WorldInteractionInput
{
    private readonly IWorldSession _session;
    private readonly HudOverlayRenderer _hud;
    private readonly InventoryInputController _inventoryInput;
    private readonly InteractionKeys _keys;
    private readonly PointerOverHud _pointer;
    private readonly BuildGesture _building;
    private readonly SkillCasting _skills;
    private readonly Striking _striking;
    private readonly DemolishPress _demolish;
    private readonly PressList _left;
    private readonly PressList _right;
    private readonly PressList _middle;
    private bool _hadTheFrame;

    /// <summary>Initializes a new instance of the <see cref="WorldInteractionInput"/> class.</summary>
    /// <param name="session">World session.</param>
    /// <param name="hud">HUD renderer (hit tests).</param>
    /// <param name="inventoryInput">Inventory input, whose drag ends outside the inventory.</param>
    /// <param name="interaction">Interact and door keys.</param>
    /// <param name="trade">Trader clicks.</param>
    /// <param name="windows">Opens the window an NPC or a structure offers.</param>
    public WorldInteractionInput(IWorldSession session, HudOverlayRenderer hud, InventoryInputController inventoryInput, InteractionController interaction, TradeInteraction trade, IWindowOpener windows)
    {
        _session = session ?? throw new ArgumentNullException(nameof(session));
        _hud = hud ?? throw new ArgumentNullException(nameof(hud));
        _inventoryInput = inventoryInput ?? throw new ArgumentNullException(nameof(inventoryInput));
        ArgumentNullException.ThrowIfNull(interaction);
        ArgumentNullException.ThrowIfNull(trade);
        ArgumentNullException.ThrowIfNull(windows);
        _keys = new InteractionKeys(session, interaction, windows);
        _pointer = new PointerOverHud(session, hud);
        _building = new BuildGesture(session, hud);
        _skills = new SkillCasting(session);
        _striking = new Striking(session, hud, _pointer);
        _demolish = new DemolishPress(session);
        _left = PressOrder.Left(session, hud, trade, windows, _skills, _striking);
        _right = PressOrder.Right(session, hud, _pointer, _demolish);
        _middle = PressOrder.Middle(session, hud, _pointer);
    }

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

    /// <summary>Handles one frame of world input; call only while no window is open.</summary>
    /// <param name="input">This frame's input.</param>
    /// <param name="cursor">The cursor in world units.</param>
    /// <param name="width">Viewport width.</param>
    /// <param name="height">Viewport height.</param>
    public void Handle(in DesktopInputFrame input, Vector2 cursor, int width, int height)
    {
        _hadTheFrame = true;
        _inventoryInput.ResetDragState();
        float tileSize = _session.ChunkWorld.TileSize;
        WorldPress press = new(input, cursor, (int)MathF.Floor(cursor.X / tileSize), (int)MathF.Floor(cursor.Y / tileSize), width, height, _hud.State.IsVisible);

        // Rotating takes this frame's skill key, so a key bound to both only rotates.
        bool rotated = _building.TryRotate(input.RotateBlueprintPressed);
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

        if (!rotated && input.SkillSlotPressed is byte slot)
        {
            _skills.CastSlot(slot, cursor);
        }

        _keys.Handle(in input, cursor);
        this.HandleButtons(in press);
    }

    private void HandleButtons(in WorldPress press)
    {
        // The right button works on its own unless an action is bound to it.
        bool rightPress = press.Input.RightClickPressed && !press.Input.RightButtonBound;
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
