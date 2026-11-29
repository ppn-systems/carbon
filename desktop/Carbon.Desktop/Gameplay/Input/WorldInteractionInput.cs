// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Numerics;
using System.Runtime.InteropServices;
using Carbon.Contracts.Entities;
using Carbon.Desktop.Abstractions.Session;
using Carbon.Desktop.Abstractions.World;
using Carbon.Desktop.Abstractions.World.Construction;
using Carbon.Desktop.Gameplay.Interaction;
using Carbon.Desktop.Gameplay.Trade;
using Carbon.Desktop.Input;
using Carbon.Desktop.Rendering.Hud;
using Carbon.Graphics.Batching.Camera;
using Carbon.Items.Catalog;
using Carbon.Items.Containers;
using Carbon.Items.Definitions;
using Carbon.Maps.Building.Structures;

namespace Carbon.Desktop.Gameplay.Input;

/// <summary>
/// The world scene's input while no window is open (moved out of <c>WorldGameplayScene.Update</c>): clicks on the status
/// strip, hotbar and skill bar; a left click that talks to a trader or forge artisan, locks a monster and strikes; holding
/// the button to repeat strikes; right click to quick-move a hotbar slot or demolish; skill keys; the space strike ahead
/// of the player or at the locked target; and the interact, harvest, door, place and demolish keys.
/// </summary>
internal sealed class WorldInteractionInput
{
    private readonly IWorldSession _session;
    private readonly HudOverlayRenderer _hud;
    private readonly InventoryInputController _inventoryInput;
    private readonly InteractionController _interaction;
    private readonly TradeInteraction _trade;
    private readonly Camera2D _camera;
    private readonly Func<bool> _openForge;
    private readonly List<(int X, int Y)> _dragTiles = new(32);
    private Vector2 _lastMoveDirection = Vector2.UnitX;

    /// <summary>Initializes a new instance of the <see cref="WorldInteractionInput"/> class.</summary>
    /// <param name="session">World session.</param>
    /// <param name="hud">HUD renderer (hit tests).</param>
    /// <param name="inventoryInput">Inventory input, whose drag ends outside the inventory.</param>
    /// <param name="interaction">Interact and door keys.</param>
    /// <param name="trade">Trader clicks.</param>
    /// <param name="camera">World camera (cursor to world).</param>
    /// <param name="openForge">Opens the forge window; returns whether it opened.</param>
    public WorldInteractionInput(IWorldSession session, HudOverlayRenderer hud, InventoryInputController inventoryInput, InteractionController interaction, TradeInteraction trade, Camera2D camera, Func<bool> openForge)
    {
        _session = session ?? throw new ArgumentNullException(nameof(session));
        _hud = hud ?? throw new ArgumentNullException(nameof(hud));
        _inventoryInput = inventoryInput ?? throw new ArgumentNullException(nameof(inventoryInput));
        _interaction = interaction ?? throw new ArgumentNullException(nameof(interaction));
        _trade = trade ?? throw new ArgumentNullException(nameof(trade));
        _camera = camera ?? throw new ArgumentNullException(nameof(camera));
        _openForge = openForge ?? throw new ArgumentNullException(nameof(openForge));
    }

    /// <summary>Remembers the last walking direction, which the space strike aims along.</summary>
    /// <param name="move">This frame's movement input.</param>
    public void TrackMoveDirection(Vector2 move)
    {
        if (move.LengthSquared() > 1e-4f)
        {
            _lastMoveDirection = Vector2.Normalize(move);
        }
    }

    /// <summary>Handles one frame of world input; call only while no window is open.</summary>
    /// <param name="input">This frame's input.</param>
    /// <param name="mouseWorld">The cursor in world units.</param>
    /// <param name="width">Viewport width.</param>
    /// <param name="height">Viewport height.</param>
    public void Handle(in DesktopInputFrame input, Vector2 mouseWorld, int width, int height)
    {
        _inventoryInput.ResetDragState();
        BuildPaletteState palette = _hud.State.BuildPalette;
        float tileSize = _session.ChunkWorld.TileSize;
        int aimTileX = (int)MathF.Floor(mouseWorld.X / tileSize);
        int aimTileY = (int)MathF.Floor(mouseWorld.Y / tileSize);

        bool rotatedThisFrame = false;
        if (input.RotateBlueprintPressed && IsPlacingBlueprint(_session, palette))
        {
            palette.RotateClockwise();
            rotatedThisFrame = true;
        }

        if (palette.IsDragging && !input.LeftMouseDown)
        {
            if (palette.ToolMode == BuildToolMode.Place && palette.SelectedStructure != StructureType.None)
            {
                BuildDragPlanner.CollectTiles(palette.DrawMode, palette.DragStartTileX, palette.DragStartTileY, aimTileX, aimTileY, _dragTiles);
                if (_dragTiles.Count == 1)
                {
                    _ = _session.TryPlaceStructure(_dragTiles[0].X, _dragTiles[0].Y, palette.SelectedStructure, palette.Rotation);
                }
                else if (_dragTiles.Count > 1)
                {
                    _ = _session.TryPlaceStructureBatch(CollectionsMarshal.AsSpan(_dragTiles), palette.SelectedStructure, palette.Rotation);
                }
            }

            palette.CancelDrag();
        }

        if (input.LeftClickPressed)
        {
            Vector2 mouseScreen = input.MouseScreenPosition;
            if (_hud.TryHandleMinimapNavigationBannerClick(_session, mouseScreen, width))
            {
                // Navigation banner consumed the click.
            }
            else if (_hud.TryHitTestMinimap(mouseScreen, width))
            {
                _hud.OpenWorldMapModal(_session);
            }
            else if (_hud.TryHandleBuildPaletteClick(_session, mouseScreen, width, height))
            {
                // Architect palette consumed the click.
            }
            else if (_hud.TryHandleStatusStripClick(_session, mouseScreen, width))
            {
                // An icon opened its details, or a click outside closed them.
            }
            else if (_hud.TryHitTestHotbar(mouseScreen, width, height, out byte hotbarSlot))
            {
                _session.SelectHotbarSlot(hotbarSlot);
            }
            else if (_hud.TryHitTestSkill(_session, mouseScreen, width, height, out ushort skillFromClick))
            {
                _ = _session.TryCastSkill(skillFromClick, this.ResolveSmartSkillAim());
            }
            else if (palette.ToolMode == BuildToolMode.Place && palette.SelectedStructure != StructureType.None)
            {
                Vector2 aimWorld = _camera.ScreenToWorld(in mouseScreen);
                int clickTileX = (int)MathF.Floor(aimWorld.X / tileSize);
                int clickTileY = (int)MathF.Floor(aimWorld.Y / tileSize);
                if (palette.DrawMode == BuildDrawMode.SingleTile)
                {
                    _ = _session.TryPlaceStructure(clickTileX, clickTileY, palette.SelectedStructure, palette.Rotation);
                }
                else
                {
                    palette.BeginDrag(clickTileX, clickTileY);
                }
            }
            else if (palette.ToolMode is BuildToolMode.Demolish or BuildToolMode.Repair or BuildToolMode.Uninstall or BuildToolMode.NoRoof)
            {
                Vector2 aimWorld = _camera.ScreenToWorld(in mouseScreen);
                int clickTileX = (int)MathF.Floor(aimWorld.X / tileSize);
                int clickTileY = (int)MathF.Floor(aimWorld.Y / tileSize);
                _ = palette.ToolMode switch
                {
                    BuildToolMode.Demolish => _session.TryDemolishStructure(aimWorld, out _),
                    BuildToolMode.Repair => _session.TryRepairStructure(clickTileX, clickTileY),
                    BuildToolMode.Uninstall => _session.TryUninstallStructure(clickTileX, clickTileY),
                    BuildToolMode.NoRoof => _session.TryToggleNoRoof(clickTileX, clickTileY, !_session.ChunkWorld.Buildings.IsNoRoofAt(clickTileX, clickTileY)),
                    BuildToolMode.None or BuildToolMode.Place or _ => false,
                };
            }
            else
            {
                Vector2 aimWorld = _camera.ScreenToWorld(in mouseScreen);
                bool openedForgeNpc = _trade.TryClick(aimWorld);
                IReadOnlyList<RemoteEntityView> remotes = _session.RemoteEntities;
                for (int i = 0; !openedForgeNpc && i < remotes.Count; i++)
                {
                    RemoteEntityView entity = remotes[i];
                    if (entity.Kind == EntityKind.Npc &&
                        (_session.GetNpcCapabilities(entity.ArchetypeId) & NpcCapabilities.ForgeArtisan) != 0 &&
                        Vector2.DistanceSquared(aimWorld, entity.Position) <= (24f * 24f) &&
                        _session.IsNearForgeStation())
                    {
                        openedForgeNpc = _openForge();
                        break;
                    }

                    if (entity.Kind != EntityKind.Monster || entity.CurrentHealth <= 0f)
                    {
                        continue;
                    }

                    float hitR = MathF.Max(22f, entity.Radius + 12f);
                    if (Vector2.DistanceSquared(aimWorld, entity.Position) <= hitR * hitR)
                    {
                        _session.SetLockedTarget(entity.NetworkId);
                        break;
                    }
                }

                if (!openedForgeNpc)
                {
                    if (IsHoldingBuildHammer(_session) && !palette.IsOpen)
                    {
                        palette.IsOpen = true;
                    }
                    else if (TryGetHeldPlaceableType(_session, out StructureType heldStructure) && palette.Rotation != StructureRotation.North)
                    {
                        int clickTileX = (int)MathF.Floor(aimWorld.X / tileSize);
                        int clickTileY = (int)MathF.Floor(aimWorld.Y / tileSize);
                        _ = _session.TryPlaceStructure(clickTileX, clickTileY, heldStructure, palette.Rotation);
                    }
                    else
                    {
                        _ = _session.TryTriggerPrimaryAction(aimWorld, out _);
                    }
                }
            }
        }
        else if (input.LeftMouseDown && !_session.CurrentAction.IsActive && !palette.HasActiveTool)
        {
            Vector2 mouseScreen = input.MouseScreenPosition;
            if (!_hud.IsOverBuildPalette(mouseScreen, width, height) &&
                !_hud.IsOverStatusStrip(_session, mouseScreen, width) &&
                !_hud.TryHitTestHotbar(mouseScreen, width, height, out _) &&
                !_hud.TryHitTestSkill(_session, mouseScreen, width, height, out _))
            {
                Span<ItemSlot> curSlots = stackalloc ItemSlot[PlayerInventoryLayout.TotalCapacity];
                _session.CopyInventorySlots(curSlots);
                ItemSlot active = _session.SelectedHotbarSlot < curSlots.Length ? curSlots[_session.SelectedHotbarSlot] : ItemSlot.Empty;
                bool blockRepeat = !active.IsEmpty &&
                    _session.Items.Rules.Items.TryGet(active.ItemId, out ItemArchetype? activeDef) &&
                    activeDef.Category is ItemCategory.Consumable or ItemCategory.Placeable;
                if (!blockRepeat)
                {
                    Vector2 aimWorld = _camera.ScreenToWorld(in mouseScreen);
                    _ = _session.TryTriggerPrimaryAction(aimWorld, out _);
                }
            }
        }
        else if (input.RightClickPressed &&
                 _hud.TryHitTestHotbar(input.MouseScreenPosition, width, height, out byte quickSlot))
        {
            _ = _session.TryQuickMoveInventorySlot(quickSlot);
        }

        if (!rotatedThisFrame && input.SkillSlotPressed is byte slotIdx)
        {
            Span<ushort> equipped = stackalloc ushort[Carbon.Items.Progression.CharacterProgressionState.MaxEquippedSkillSlots];
            _session.CopyEquippedSkillSlots(equipped);
            if (slotIdx < equipped.Length && equipped[slotIdx] != 0)
            {
                _ = _session.TryCastSkill(equipped[slotIdx], mouseWorld);
            }
        }

        if (input.SpaceActionPressed)
        {
            Vector2 spaceAim = _session.LocalPlayerInterpolatedPosition + (_lastMoveDirection * (_session.ChunkWorld.TileSize * 1.25f));
            if (_session.LockedTargetNetworkId != 0UL)
            {
                IReadOnlyList<RemoteEntityView> remotes = _session.RemoteEntities;
                for (int i = 0; i < remotes.Count; i++)
                {
                    if (remotes[i].NetworkId == _session.LockedTargetNetworkId)
                    {
                        spaceAim = remotes[i].Position;
                        Vector2 toTarget = spaceAim - _session.LocalPlayerInterpolatedPosition;
                        if (toTarget.LengthSquared() > 1e-4f)
                        {
                            _lastMoveDirection = Vector2.Normalize(toTarget);
                        }

                        break;
                    }
                }
            }

            _ = _session.TryTriggerPrimaryAction(spaceAim, out _);
        }

        if (input.InteractOrPickupPressed)
        {
            _ = _interaction.TryInteract(_openForge);
        }

        if (input.HarvestPressed)
        {
            _ = _session.TryHarvestNearbyProp(out _);
        }

        if (input.ToggleDoorPressed)
        {
            _ = _interaction.TryToggleNearestDoor();
        }

        if (input.DemolishStructurePressed ||
            (input.RightClickPressed &&
             !_hud.TryHitTestHotbar(input.MouseScreenPosition, width, height, out _)))
        {
            if (palette.HasActiveTool && input.RightClickPressed)
            {
                palette.ClearTool();
            }
            else if (input.RightClickPressed && IsHoldingBuildHammer(_session) && !palette.IsOpen)
            {
                palette.IsOpen = true;
            }
            else
            {
                _ = _session.TryDemolishStructure(mouseWorld, out _);
            }
        }
    }

    private Vector2 ResolveSmartSkillAim()
    {
        Vector2 playerPos = _session.LocalPlayerInterpolatedPosition;
        IReadOnlyList<RemoteEntityView> remotes = _session.RemoteEntities;

        if (_session.LockedTargetNetworkId != 0UL)
        {
            for (int i = 0; i < remotes.Count; i++)
            {
                if (remotes[i].NetworkId == _session.LockedTargetNetworkId && remotes[i].CurrentHealth > 0f)
                {
                    return remotes[i].Position;
                }
            }
        }

        float bestDistSq = 250f * 250f;
        Vector2 bestPos = playerPos + (_lastMoveDirection * 96f);
        for (int i = 0; i < remotes.Count; i++)
        {
            RemoteEntityView r = remotes[i];
            if (r.Kind != EntityKind.Monster || r.CurrentHealth <= 0f)
            {
                continue;
            }

            float dSq = Vector2.DistanceSquared(playerPos, r.Position);
            if (dSq < bestDistSq)
            {
                bestDistSq = dSq;
                bestPos = r.Position;
            }
        }

        return bestPos;
    }

    private static bool IsPlacingBlueprint(IWorldSession session, BuildPaletteState palette) =>
        (palette.ToolMode == BuildToolMode.Place && palette.SelectedStructure != StructureType.None) ||
        TryGetHeldPlaceableType(session, out _);

    private static bool TryGetHeldPlaceableType(IWorldSession session, out StructureType structureType)
    {
        Span<ItemSlot> slots = stackalloc ItemSlot[PlayerInventoryLayout.TotalCapacity];
        session.CopyInventorySlots(slots);
        ItemSlot active = session.SelectedHotbarSlot < slots.Length ? slots[session.SelectedHotbarSlot] : ItemSlot.Empty;
        if (!active.IsEmpty &&
            session.Items.Rules.Items.TryGet(active.ItemId, out ItemArchetype? def) &&
            def.Category == ItemCategory.Placeable &&
            def.PlaceableStructureType != 0)
        {
            structureType = (StructureType)def.PlaceableStructureType;
            return true;
        }

        structureType = StructureType.None;
        return false;
    }

    private static bool IsHoldingBuildHammer(IWorldSession session)
    {
        Span<ItemSlot> slots = stackalloc ItemSlot[PlayerInventoryLayout.TotalCapacity];
        session.CopyInventorySlots(slots);
        ItemSlot active = session.SelectedHotbarSlot < slots.Length ? slots[session.SelectedHotbarSlot] : ItemSlot.Empty;
        return !active.IsEmpty &&
            session.Items.Rules.Items.TryGet(active.ItemId, out ItemArchetype? def) &&
            def.Category == ItemCategory.Tool &&
            (def.Capabilities & ToolCapabilities.Build) != 0;
    }
}
