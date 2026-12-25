// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Numerics;
using System.Runtime.InteropServices;
using Carbon.Contracts.Entities;
using Carbon.Desktop.Abstractions.Session;
using Carbon.Desktop.Abstractions.World;
using Carbon.Desktop.Abstractions.World.Construction;
using Carbon.Desktop.Gameplay.Interaction;
using Carbon.Desktop.Gameplay.Trade;
using Carbon.Desktop.Input;
using Carbon.Desktop.Hud;
using Carbon.Graphics.Batching.Camera;
using Carbon.Items.Catalog;
using Carbon.Items.Containers;
using Carbon.Items.Definitions;
using Carbon.Maps.Building;
using Carbon.Maps.Building.Structures;
using Carbon.Maps.Props;
using Carbon.Progression.Actors;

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
    private readonly Func<int, int, bool>? _openBountyBoard;
    private readonly List<(int X, int Y)> _dragTiles = new(32);
    private readonly PressOwner _press = new();
    private bool _hadTheFrame;
    private Vector2 _lastMoveDirection = Vector2.UnitX;

    /// <summary>Initializes a new instance of the <see cref="WorldInteractionInput"/> class.</summary>
    /// <param name="session">World session.</param>
    /// <param name="hud">HUD renderer (hit tests).</param>
    /// <param name="inventoryInput">Inventory input, whose drag ends outside the inventory.</param>
    /// <param name="interaction">Interact and door keys.</param>
    /// <param name="trade">Trader clicks.</param>
    /// <param name="camera">World camera (cursor to world).</param>
    /// <param name="openForge">Opens the forge window; returns whether it opened.</param>
    /// <param name="openBountyBoard">Optional callback opening the bounty board modal at <c>(tileX, tileY)</c>.</param>
    public WorldInteractionInput(IWorldSession session, HudOverlayRenderer hud, InventoryInputController inventoryInput, InteractionController interaction, TradeInteraction trade, Camera2D camera, Func<bool> openForge, Func<int, int, bool>? openBountyBoard = null)
    {
        _session = session ?? throw new ArgumentNullException(nameof(session));
        _hud = hud ?? throw new ArgumentNullException(nameof(hud));
        _inventoryInput = inventoryInput ?? throw new ArgumentNullException(nameof(inventoryInput));
        _interaction = interaction ?? throw new ArgumentNullException(nameof(interaction));
        _trade = trade ?? throw new ArgumentNullException(nameof(trade));
        _camera = camera ?? throw new ArgumentNullException(nameof(camera));
        _openForge = openForge ?? throw new ArgumentNullException(nameof(openForge));
        _openBountyBoard = openBountyBoard;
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

    /// <summary>
    /// Hears of every frame's input, whoever takes it (<see cref="PressOwner"/>). A build drag whose last frame the world
    /// did not get ends here, without building.
    /// </summary>
    /// <param name="input">This frame's input.</param>
    public void Hear(in DesktopInputFrame input)
    {
        _press.Hear(input.AttackPressed, input.AttackDown);
        if (!_hadTheFrame)
        {
            _hud.State.BuildPalette.CancelDrag();
        }

        _hadTheFrame = false;
    }

    /// <summary>Handles one frame of world input; call only while no window is open.</summary>
    /// <param name="input">This frame's input.</param>
    /// <param name="mouseWorld">The cursor in world units.</param>
    /// <param name="width">Viewport width.</param>
    /// <param name="height">Viewport height.</param>
    public void Handle(in DesktopInputFrame input, Vector2 mouseWorld, int width, int height)
    {
        _hadTheFrame = true;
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
            if (palette.ToolMode == BuildToolMode.Place && palette.SelectedStructure != StructureKind.None)
            {
                BuildDragPlanner.CollectTiles(palette.DrawMode, palette.DragStartTileX, palette.DragStartTileY, aimTileX, aimTileY, _dragTiles);
                if (_dragTiles.Count == 1)
                {
                    _ = _session.TryPlaceStructure(_dragTiles[0].X, _dragTiles[0].Y, palette.SelectedStructure, this.RotationFor(palette, palette.SelectedStructure));
                }
                else if (_dragTiles.Count > 1)
                {
                    _ = _session.TryPlaceStructureBatch(CollectionsMarshal.AsSpan(_dragTiles), palette.SelectedStructure, this.RotationFor(palette, palette.SelectedStructure));
                }
            }

            palette.CancelDrag();
        }

        // What is not drawn takes no click: it reaches the world under it.
        bool hudShown = _hud.State.IsVisible;
        if (hudShown && input.ScrollSlotDelta != 0)
        {
            _ = _hud.BuildPalette.TryHandleBuildPaletteWheel(_session, input.MouseScreenPosition, input.ScrollSlotDelta, width, height);
        }

        if (input.LeftClickPressed)
        {
            Vector2 mouseScreen = input.MouseScreenPosition;
            if (hudShown && _hud.MinimapPanel.TryHandleMinimapNavigationBannerClick(_session, mouseScreen, width))
            {
                // Navigation banner consumed the click.
            }
            else if (hudShown && _hud.MinimapPanel.TryHitTestMinimap(mouseScreen, width))
            {
                _hud.Input.OpenWorldMapModal(_session);
            }
            else if (hudShown && _hud.BuildPalette.TryHandleBuildPaletteClick(_session, mouseScreen, width, height))
            {
                // Architect palette consumed the click.
            }
            else if (hudShown && _hud.StatusStrip.TryHandleStatusStripClick(_session, mouseScreen, width))
            {
                // An icon opened its details, or a click outside closed them.
            }
            else if (hudShown && _hud.Hotbar.TryHitTestHotbar(mouseScreen, width, height, out byte hotbarSlot))
            {
                _session.SelectHotbarSlot(hotbarSlot);
                _hud.State.PressHotbarSlot(hotbarSlot);
            }
            else if (hudShown && _hud.SkillBar.TryHitTestSkill(_session, mouseScreen, width, height, out ushort skillFromClick))
            {
                _ = _session.TryCastSkill(skillFromClick, this.ResolveSmartSkillAim());
            }
            else if (input.PingHeld)
            {
                // ADR-122: a click with the ping key held points at the ground for the party and does nothing else.
                _ = _session.Parties.TryPing(aimTileX, aimTileY, input.PingKind);
            }
            else if (palette.ToolMode == BuildToolMode.Place && palette.SelectedStructure != StructureKind.None)
            {
                Vector2 aimWorld = _camera.ScreenToWorld(in mouseScreen);
                int clickTileX = (int)MathF.Floor(aimWorld.X / tileSize);
                int clickTileY = (int)MathF.Floor(aimWorld.Y / tileSize);
                if (palette.DrawMode == BuildDrawMode.SingleTile)
                {
                    _ = _session.TryPlaceStructure(clickTileX, clickTileY, palette.SelectedStructure, this.RotationFor(palette, palette.SelectedStructure));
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
                bool targetedPlayer = false;
                IReadOnlyList<RemoteEntityView> remotes = _session.RemoteEntities;
                for (int i = 0; !openedForgeNpc && i < remotes.Count; i++)
                {
                    RemoteEntityView entity = remotes[i];
                    if (entity.Kind == EntityKind.Npc)
                    {
                        NpcCapabilities npcCaps = _session.GetNpcCapabilities(entity.ArchetypeId);
                        if ((npcCaps & NpcCapabilities.Auction) != 0 &&
                            Vector2.DistanceSquared(aimWorld, entity.Position) <= (24f * 24f) &&
                            Vector2.DistanceSquared(_session.LocalPlayerInterpolatedPosition, entity.Position) <= (StationReach.NpcPx * StationReach.NpcPx))
                        {
                            openedForgeNpc = _session.Auction.TryOpen();
                            break;
                        }

                        if ((npcCaps & NpcCapabilities.LuckyWheel) != 0 &&
                            Vector2.DistanceSquared(aimWorld, entity.Position) <= (24f * 24f) &&
                            Vector2.DistanceSquared(_session.LocalPlayerInterpolatedPosition, entity.Position) <= (StationReach.NpcPx * StationReach.NpcPx))
                        {
                            _hud.LuckyWheelWindow.Open(_session, entity.NetworkId);
                            openedForgeNpc = true;
                            break;
                        }

                        if (((npcCaps & NpcCapabilities.Quest) != 0 || _session.IsQuestGoalNpc(entity.ArchetypeId)) &&
                            Vector2.DistanceSquared(aimWorld, entity.Position) <= (24f * 24f) &&
                            Vector2.DistanceSquared(_session.LocalPlayerInterpolatedPosition, entity.Position) <= (StationReach.NpcPx * StationReach.NpcPx))
                        {
                            _hud.State.OpenQuests(entity.NetworkId);
                            openedForgeNpc = true;
                            break;
                        }

                        if ((npcCaps & NpcCapabilities.Festival) != 0 &&
                            Vector2.DistanceSquared(aimWorld, entity.Position) <= (24f * 24f) &&
                            Vector2.DistanceSquared(_session.LocalPlayerInterpolatedPosition, entity.Position) <= (StationReach.NpcPx * StationReach.NpcPx))
                        {
                            _hud.State.OpenFestival(entity.NetworkId);
                            openedForgeNpc = true;
                            break;
                        }

                        if ((npcCaps & NpcCapabilities.Rift) != 0 &&
                            Vector2.DistanceSquared(aimWorld, entity.Position) <= (24f * 24f) &&
                            Vector2.DistanceSquared(_session.LocalPlayerInterpolatedPosition, entity.Position) <= (StationReach.NpcPx * StationReach.NpcPx))
                        {
                            _hud.RiftWindow.Open(_session, entity.NetworkId);
                            openedForgeNpc = true;
                            break;
                        }

                        if ((npcCaps & NpcCapabilities.Tower) != 0 &&
                            Vector2.DistanceSquared(aimWorld, entity.Position) <= (24f * 24f) &&
                            Vector2.DistanceSquared(_session.LocalPlayerInterpolatedPosition, entity.Position) <= (StationReach.NpcPx * StationReach.NpcPx))
                        {
                            _hud.TowerWindow.Open(_session, entity.NetworkId);
                            openedForgeNpc = true;
                            break;
                        }

                        if ((npcCaps & NpcCapabilities.ForgeArtisan) != 0 &&
                            Vector2.DistanceSquared(aimWorld, entity.Position) <= (24f * 24f) &&
                            _session.IsNearForgeStation())
                        {
                            openedForgeNpc = _openForge();
                            break;
                        }
                    }

                    // ADR-084: a click on the duel opponent is a swing, not a selection.
                    if (_hud.State.Duel is { Phase: DuelPhase.Countdown or DuelPhase.Fighting } duel && duel.OpponentNetworkId == entity.NetworkId)
                    {
                        continue;
                    }

                    // ADR-059: clicking another player targets them (the player target frame), and does not swing.
                    if (entity.Kind == EntityKind.Player && Vector2.DistanceSquared(aimWorld, entity.Position) <= MathF.Max(22f, entity.Radius + 12f) * MathF.Max(22f, entity.Radius + 12f))
                    {
                        _hud.State.FocusPlayerTarget(entity.NetworkId);
                        targetedPlayer = true;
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

                if (!openedForgeNpc && !targetedPlayer)
                {
                    if (IsHoldingBuildHammer(_session) && !palette.IsOpen)
                    {
                        palette.IsOpen = true;
                    }
                    else if (TryGetHeldPlaceableType(_session, out StructureKind heldStructure) &&
                        (!_session.IsLocalPlayerCreative || this.RotationFor(palette, heldStructure) != StructureRotation.North))
                    {
                        int clickTileX = (int)MathF.Floor(aimWorld.X / tileSize);
                        int clickTileY = (int)MathF.Floor(aimWorld.Y / tileSize);
                        _ = _session.TryPlaceStructure(clickTileX, clickTileY, heldStructure, this.RotationFor(palette, heldStructure));
                    }
                    else if (input.AttackPressed)
                    {
                        this.StrikeWithThePress(aimWorld);
                    }
                }
            }
        }
        else if (_press.IsTheWorlds && input.AttackDown && !input.AttackPressed && !input.PingHeld && !_session.CurrentAction.IsActive && !palette.HasActiveTool)
        {
            Vector2 mouseScreen = input.MouseScreenPosition;
            if (!hudShown ||
                (!_hud.BuildPalette.IsOverBuildPalette(mouseScreen, width, height) &&
                !_hud.StatusStrip.IsOverStatusStrip(_session, mouseScreen, width) &&
                !_hud.Hotbar.TryHitTestHotbar(mouseScreen, width, height, out _) &&
                !_hud.SkillBar.TryHitTestSkill(_session, mouseScreen, width, height, out _)))
            {
                Span<ItemSlot> curSlots = stackalloc ItemSlot[PlayerInventoryLayout.TotalCapacity];
                _session.CopyInventorySlots(curSlots);
                ItemSlot active = _session.SelectedHotbarSlot < curSlots.Length ? curSlots[_session.SelectedHotbarSlot] : ItemSlot.Empty;
                bool blockRepeat = !active.IsEmpty &&
                    _session.Items.Rules.Items.TryGet(active.ItemId, out ItemArchetype? activeDef) &&
                    (activeDef.Category is ItemCategory.Consumable or ItemCategory.Placeable ||
                        (activeDef.Capabilities & ToolCapabilities.Fishing) != 0); // holding the button must not reel at once
                if (!blockRepeat)
                {
                    Vector2 aimWorld = _camera.ScreenToWorld(in mouseScreen);
                    this.Strike(aimWorld);
                }
            }
        }
        else if (input.RightClickPressed && !input.RightButtonBound && hudShown &&
                 _hud.Hotbar.TryHitTestHotbar(input.MouseScreenPosition, width, height, out byte quickSlot))
        {
            _ = _session.TryQuickMoveInventorySlot(quickSlot);
        }

        // An attack bound away from the left button strikes on its own press; the click above is then only a click.
        if (input.AttackPressed && !input.LeftClickPressed && !palette.HasActiveTool)
        {
            this.StrikeWithThePress(mouseWorld);
        }

        if (!rotatedThisFrame && input.SkillSlotPressed is byte slotIdx)
        {
            Span<ushort> equipped = stackalloc ushort[Carbon.Progression.Characters.CharacterProgressionState.MaxEquippedSkillSlots];
            _session.CopyEquippedSkillSlots(equipped);
            if (slotIdx < equipped.Length && equipped[slotIdx] != 0)
            {
                _ = _session.TryCastSkill(equipped[slotIdx], mouseWorld);
            }
        }

        _interaction.Aim(mouseWorld);
        _interaction.UpdateHold(input.InteractHeld, Stopwatch.GetElapsedTime(0).TotalSeconds);
        if (input.InteractOrPickupPressed)
        {
            _ = _interaction.TryInteract(
                _openForge,
                _openBountyBoard,
                npcId =>
                {
                    _hud.State.SkillMasterNpcNetworkId = npcId;
                    _hud.State.ShowSkillMasterModal = true;
                    return true;
                },
                npcId =>
                {
                    _hud.LuckyWheelWindow.Open(_session, npcId);
                    return true;
                },
                npcId =>
                {
                    _hud.TowerWindow.Open(_session, npcId);
                    return true;
                },
                npcId =>
                {
                    _hud.State.OpenQuests(npcId);
                    return true;
                },
                npcId =>
                {
                    _hud.State.OpenFestival(npcId);
                    return true;
                },
                npcId =>
                {
                    _hud.RiftWindow.Open(_session, npcId);
                    return true;
                },
                (tileX, tileY) =>
                {
                    _hud.WaystoneWindow.Open(_session, _session.WorldId, tileX, tileY);
                    return true;
                });
        }

        if (input.HarvestPressed)
        {
            _ = _session.TryHarvestNearbyProp(out _);
        }

        if (input.ToggleDoorPressed)
        {
            _ = _interaction.TryToggleNearestDoor();
        }

        // The right button demolishes on its own unless an action is bound to it.
        bool rightClick = input.RightClickPressed && !input.RightButtonBound;
        if (input.DemolishStructurePressed ||
            (rightClick &&
             !(hudShown && _hud.Hotbar.TryHitTestHotbar(input.MouseScreenPosition, width, height, out _))))
        {
            if (palette.HasActiveTool && rightClick)
            {
                palette.ClearTool();
            }
            else if (rightClick && IsHoldingBuildHammer(_session) && !palette.IsOpen)
            {
                palette.IsOpen = true;
            }
            else
            {
                _ = _session.TryDemolishStructure(mouseWorld, out _);
            }
        }

        if ((input.MiddleClickPressed || input.PingPressed) && hudShown &&
            _hud.MinimapPanel.TryGetMinimapTile(input.MouseScreenPosition, width, out int pingX, out int pingY))
        {
            _ = _session.Parties.TryPing(pingX, pingY, input.PingKind);
        }
        else if (input.PingPressed)
        {
            // A ping bound to a mouse button needs no click.
            _ = _session.Parties.TryPing(aimTileX, aimTileY, input.PingKind);
        }
        else if (input.MiddleClickPressed && _session.IsLocalPlayerCreative)
        {
            this.TryPickCreativeBlock(mouseWorld, palette);
        }
    }

    // A press that strikes is the world's until it is let go, so holding it strikes again.
    private void StrikeWithThePress(Vector2 aimWorld)
    {
        _press.TakeForTheWorld();
        this.Strike(aimWorld);
    }

    // The server says nothing when it will not use an item, so the reason is said here and nothing is sent or played.
    private void Strike(Vector2 aimWorld)
    {
        ItemSlot held = _session.GetInventorySlot(_session.SelectedHotbarSlot);
        if (ItemUseRules.Refusal(_session, in held) is { } refusal)
        {
            _hud.PushNotification(refusal.Text, refusal.Tone);
            return;
        }

        _ = _session.TryTriggerPrimaryAction(aimWorld, out _);
    }

    private void TryPickCreativeBlock(Vector2 mouseWorld, BuildPaletteState palette)
    {
        float tileSize = MathF.Max(1f, _session.ChunkWorld.TileSize);
        int aimTileX = (int)MathF.Floor(mouseWorld.X / tileSize);
        int aimTileY = (int)MathF.Floor(mouseWorld.Y / tileSize);

        if (_session.ChunkWorld.Buildings.TryGetStructure(aimTileX, aimTileY, out StructureTile pickedStruct) &&
            !pickedStruct.IsDestroyed &&
            pickedStruct.Type != StructureKind.None)
        {
            ReadOnlySpan<ItemCatalogEntry> items = _session.Items.Rules.ItemCatalog.All;
            for (int i = 0; i < items.Length; i++)
            {
                ItemCatalogEntry item = items[i];
                if (item.Category == ItemCategory.Placeable && item.PlaceableStructureType == (byte)pickedStruct.Type)
                {
                    ushort targetSlot = (ushort)Math.Clamp((int)_session.SelectedHotbarSlot, 0, PlayerInventoryLayout.HotbarCount - 1);
                    _ = _session.TryCreativeSpawnItem((ushort)item.Id, 1, targetSlot, Carbon.Contracts.Items.CreativeInventoryOp.SetSlot);
                    return;
                }
            }

            palette.IsOpen = true;
            palette.ToolMode = BuildToolMode.Place;
            palette.SelectedStructure = pickedStruct.Type;
            return;
        }

        if (_session.ChunkWorld.TryPeekPropAt(aimTileX, aimTileY, out MapProp pickedProp) &&
            !pickedProp.Destructibility.IsDestroyed)
        {
            string? propItemCode = ResolveCreativePickCode(pickedProp.Type);
            if (propItemCode is not null &&
                _session.Items.Rules.ItemCatalog.TryGetByCode(propItemCode, out ItemCatalogEntry? propItem) &&
                propItem is not null)
            {
                ushort targetSlot = (ushort)Math.Clamp((int)_session.SelectedHotbarSlot, 0, PlayerInventoryLayout.HotbarCount - 1);
                _ = _session.TryCreativeSpawnItem((ushort)propItem.Id, 1, targetSlot, Carbon.Contracts.Items.CreativeInventoryOp.SetSlot);
            }
        }
    }

    private static string? ResolveCreativePickCode(MapPropKind kind) => kind switch
    {
        MapPropKind.OakTree or MapPropKind.PineTree or MapPropKind.SnowPine or MapPropKind.PalmTree
            or MapPropKind.BirchTree or MapPropKind.WillowTree or MapPropKind.DeadTree
            or MapPropKind.AcaciaTree or MapPropKind.CherryBlossomTree or MapPropKind.FallenBranch => "oak_log",
        MapPropKind.Boulder or MapPropKind.BasaltPillar or MapPropKind.LooseStones or MapPropKind.StalagmiteSpire => "stone",
        MapPropKind.CopperVein => "copper_ore",
        MapPropKind.IronVein => "iron_ore",
        MapPropKind.GoldVein => "gold_ore",
        MapPropKind.CoalDeposit => "coal",
        MapPropKind.SilverVein => "silverthorn_ore",
        MapPropKind.EmberiteVein => "emberite_ore",
        MapPropKind.StarfallVein => "starfall_ore",
        MapPropKind.CrystalCluster or MapPropKind.GlacialCrystal => "mana_crystal",
        MapPropKind.MushroomCluster => "glow_mushroom",
        MapPropKind.Cactus or MapPropKind.Bush or MapPropKind.DryBush or MapPropKind.DuneGrass
            or MapPropKind.AncientShrine or MapPropKind.BonePile or MapPropKind.CobwebCluster
            or MapPropKind.SoulBrazier or MapPropKind.FloorSpikeTrap or MapPropKind.ToxicSporeVent
            or MapPropKind.None => null,
        _ => null,
    };

    private StructureRotation RotationFor(BuildPaletteState palette, StructureKind type) =>
        palette.RotationFor(_session.StructureDefinitions, type);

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
        (palette.ToolMode == BuildToolMode.Place && palette.SelectedStructure != StructureKind.None) ||
        TryGetHeldPlaceableType(session, out _);

    private static bool TryGetHeldPlaceableType(IWorldSession session, out StructureKind structureType)
    {
        Span<ItemSlot> slots = stackalloc ItemSlot[PlayerInventoryLayout.TotalCapacity];
        session.CopyInventorySlots(slots);
        ItemSlot active = session.SelectedHotbarSlot < slots.Length ? slots[session.SelectedHotbarSlot] : ItemSlot.Empty;
        if (!active.IsEmpty &&
            session.Items.Rules.Items.TryGet(active.ItemId, out ItemArchetype? def) &&
            def.Category == ItemCategory.Placeable &&
            def.PlaceableStructureType != 0)
        {
            structureType = (StructureKind)def.PlaceableStructureType;
            return true;
        }

        structureType = StructureKind.None;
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
