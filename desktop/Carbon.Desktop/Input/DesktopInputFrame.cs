// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;
using Carbon.Contracts.Social;

namespace Carbon.Desktop.Input;

/// <summary>
/// Per-frame snapshot of decoded player movement, combat, hotbar/crafting, zoom, world interaction, and tool inputs.
/// </summary>
internal readonly record struct DesktopInputFrame(
    Vector2 MoveDirection,
    bool Sprint,
    float? ZoomMultiplier,
    bool JumpPressed,
    bool LeftClickPressed,
    bool LeftMouseDown,
    bool RightClickPressed,
    bool RightMouseDown,
    bool ShiftHeld,
    int ScrollSlotDelta,
    Vector2 MouseScreenPosition,
    byte? NumberSlotPressed,
    byte? SkillSlotPressed,
    bool ToggleInventoryPressed,
    bool CycleTargetPressed,
    bool InteractOrPickupPressed,
    bool DropItemPressed,
    bool ToggleCraftPressed,
    bool ToggleForgePressed,
    bool ToggleMinimapPressed,
    bool ToggleRestPressed,
    bool ToggleHudPressed,
    bool HarvestPressed,
    bool ToggleDoorPressed,
    bool DemolishStructurePressed,
    bool ToggleDebugPressed,
    bool ScreenshotPressed,
    bool EscapePressed,
    bool CtrlHeld = false,
    bool ConfirmPressed = false,
    bool ToggleRepairPressed = false,
    bool ToggleBuildPalettePressed = false,
    bool RotateBlueprintPressed = false,
    bool BackspacePressed = false,
    bool BackspaceDown = false,
    bool ToggleSocialPressed = false,
    bool ChatUpPressed = false,
    bool ChatDownPressed = false,
    bool ChatTabPressed = false,
    bool MiddleClickPressed = false,
    bool ToggleCodexPressed = false,
    bool TogglePetsPressed = false,
    bool ToggleQuestsPressed = false,
    bool InteractHeld = false,
    bool AttackPressed = false,
    bool AttackDown = false,
    bool ChatPressed = false,
    bool RightButtonBound = false,
    bool FullscreenPressed = false,
    bool AltHeld = false,
    bool PingHeld = false,
    bool PingPressed = false,
    PartyPingKind PingKind = PartyPingKind.Go);
