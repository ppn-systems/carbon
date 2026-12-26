// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Numerics;
using Carbon.Contracts.Entities;
using Carbon.Contracts.Maps;
using Carbon.Desktop.Abstractions.Session;
using Carbon.Desktop.Abstractions.World;
using Carbon.Desktop.Abstractions.World.Farming;
using Carbon.Desktop.Abstractions.World.Interaction;
using Carbon.Items.Catalog;
using Carbon.Items.Containers;
using Carbon.Maps.Building;
using Carbon.Maps.Building.Structures;
using Carbon.Desktop.Hud.Storage;
using Carbon.Desktop.Hud.Targeting;
using Carbon.Graphics.Batching.Common;

namespace Carbon.Desktop.Gameplay.Interaction;

/// <summary>
/// The interact key (E). Once per frame <see cref="Refresh"/> collects everything the key could use (loot drops, traders,
/// doors, forges) and keeps the nearest one as <see cref="Current"/>. <see cref="BuildPrompt"/> draws the prompt for
/// <see cref="Current"/> and <see cref="TryInteract"/> acts on <see cref="Current"/>, so the two can never disagree. The
/// server validates every request. Allocation-free per frame.
/// </summary>
/// <param name="session">World session.</param>
internal sealed class InteractionController(IWorldSession session)
{
    /// <summary>Most candidates looked at in one frame (entities and structures together).</summary>
    public const int MaxCandidates = 96;

    /// <summary>UI: distance in world pixels within which a ground drop is picked up (the server re-checks).</summary>
    private const float PickupRadius = 84f;

    /// <summary>UI: distance in world pixels within which a trader can be talked to (the server re-checks <see cref="StationReach.NpcPx"/>).</summary>
    private const float TalkRadius = StationReach.NpcPx;

    /// <summary>UI: distance in world pixels within which a forge anvil can be used.</summary>
    private const float ForgeRadius = StationReach.NpcPx;

    private readonly IWorldSession _session = session ?? throw new ArgumentNullException(nameof(session));
    private FarmRepeat? _farmRepeat;
    private Vector2? _aim;

    /// <summary>Gets the target of the interact key this frame (also what the prompt shows).</summary>
    public InteractionTarget Current { get; private set; }

    /// <summary>Collects the candidates around the player and keeps the nearest usable one as <see cref="Current"/>.</summary>
    /// <returns>The new <see cref="Current"/>.</returns>
    public InteractionTarget Refresh()
    {
        if (!_session.IsReady)
        {
            this.Current = InteractionTarget.None;
            return this.Current;
        }

        Span<InteractionCandidate> buffer = stackalloc InteractionCandidate[MaxCandidates];
        int count = this.Collect(buffer, doorsOnly: false);
        this.Current = InteractionTargeting.SelectNearest(_session.LocalPlayerInterpolatedPosition, buffer[..count]);
        return this.Current;
    }

    /// <summary>
    /// Builds the prompt for <see cref="Current"/> from the box of the thing it names; the widget puts it where it covers
    /// neither that nor the hero. <see langword="null"/> when nothing is in reach.
    /// </summary>
    /// <param name="worldToScreen">Projects a world position to the screen (the scene's camera).</param>
    /// <param name="hero">The box of the hero in world units, from the feet to the hat.</param>
    /// <param name="textBox">The box of the plate or loot name of an entity on screen, which the prompt stands clear of.</param>
    /// <param name="heroPlate">The box of the hero's own name plate on screen, which the prompt stays off.</param>
    /// <returns>The prompt, or <see langword="null"/>.</returns>
    public InteractionPrompt? BuildPrompt(Func<Vector2, Vector2> worldToScreen, RectangleF hero, Func<ulong, RectangleF>? textBox = null, RectangleF heroPlate = default)
    {
        ArgumentNullException.ThrowIfNull(worldToScreen);

        // A journey being prepared has the cast bar where the prompt would stand (ADR-187 D5).
        if (_session.Travel.Journey.Preparing)
        {
            return null;
        }

        InteractionTarget target = this.Current;
        bool farm = target.Kind is InteractionKind.FarmPlant or InteractionKind.FarmWater or InteractionKind.FarmHarvest or InteractionKind.FarmClear;

        // A plot's state shows when the key is on it or has nothing else to do: the plot under the cursor, else the nearest.
        FarmPlotView? plot = null;
        if (farm || !target.Exists)
        {
            plot = FarmInteraction.Shown(_session, _aim, in target);
        }

        if (plot is { } shown && (!target.Exists || shown.TileX != target.TileX || shown.TileY != target.TileY))
        {
            float size = _session.ChunkWorld.TileSize;
            Vector2 centre = new((shown.TileX + 0.5f) * size, (shown.TileY + 0.5f) * size);
            return new InteractionPrompt(InteractionKind.None, OnScreen(worldToScreen, PlotBox(centre, size)), OnScreen(worldToScreen, hero), shown);
        }

        if (!target.Exists)
        {
            return null;
        }

        float tile = _session.ChunkWorld.TileSize;
        RectangleF thing = OnScreen(worldToScreen, ThingBox(in target, tile));
        RectangleF text = target.NetworkId != 0UL && textBox is not null ? textBox(target.NetworkId) : default;
        if (text.Width > 0f && text.Y < thing.Y)
        {
            thing = new RectangleF(thing.X, text.Y, thing.Width, thing.Y + thing.Height - text.Y);
        }

        return new InteractionPrompt(target.Kind, thing, OnScreen(worldToScreen, hero), plot)
        {
            HeroPlate = heroPlate,
            ThingText = text,
            FliesBack = target.Kind == InteractionKind.Portal && string.Equals(_session.WorldId, WorldPortalTargets.Skyhaven, StringComparison.OrdinalIgnoreCase),
        };
    }

    // The room a thing takes as it is drawn, in world units around its position: a drop lies low, a person stands tall,
    // and what is built on a tile rises a little over it.
    private static RectangleF ThingBox(in InteractionTarget target, float tile)
    {
        Vector2 at = target.Position;
        if (target.Kind is InteractionKind.PickUp or InteractionKind.PickUpFull)
        {
            return new RectangleF(at.X - 10f, at.Y - 14f, 20f, 20f);
        }

        if (target.NetworkId != 0UL)
        {
            return new RectangleF(at.X - 12f, at.Y - 30f, 24f, 40f);
        }

        return target.Kind is InteractionKind.FarmPlant or InteractionKind.FarmWater or InteractionKind.FarmFill
            or InteractionKind.FarmHarvest or InteractionKind.FarmClear
            ? PlotBox(at, tile)
            : new RectangleF(at.X - (tile * 0.5f), at.Y - (tile * 0.75f), tile, tile * 1.25f);
    }

    private static RectangleF PlotBox(Vector2 centre, float tile) => new(centre.X - (tile * 0.5f), centre.Y - (tile * 0.5f), tile, tile);

    private static RectangleF OnScreen(Func<Vector2, Vector2> worldToScreen, RectangleF box)
    {
        Vector2 min = worldToScreen(new Vector2(box.X, box.Y));
        Vector2 max = worldToScreen(new Vector2(box.X + box.Width, box.Y + box.Height));
        return new RectangleF(min.X, min.Y, max.X - min.X, max.Y - min.Y);
    }

    /// <summary>Takes the cursor in world units: the plot under it is the one whose state shows.</summary>
    public void Aim(Vector2 world) => _aim = world;

    /// <summary>Acts on <see cref="Current"/>.</summary>
    /// <param name="windows">Opens the window of a target that has one.</param>
    /// <returns><see langword="true"/> when a request was sent or a window opened.</returns>
    public bool TryInteract(IWindowOpener windows)
    {
        ArgumentNullException.ThrowIfNull(windows);
        InteractionTarget target = this.Current;
        (_farmRepeat ??= new FarmRepeat(_session)).Begin(in target);
        return target.Kind switch
        {
            InteractionKind.PickUp or InteractionKind.PickUpFull => _session.TryPickupLoot(target.NetworkId),
            InteractionKind.Trade => _session.Trading.TryOpen(target.NetworkId),
            InteractionKind.OpenDoor or InteractionKind.CloseDoor => _session.Building.TryToggleDoor(target.TileX, target.TileY),
            InteractionKind.Forge or InteractionKind.SkillMaster or InteractionKind.LuckyWheel or InteractionKind.Tower
                or InteractionKind.Quest or InteractionKind.Festival or InteractionKind.Rift or InteractionKind.Waystone
                or InteractionKind.BountyBoard or InteractionKind.Auction => windows.TryOpen(in target),
            InteractionKind.Portal => this.TriggerPortalInteract(target.TileX, target.TileY),
            InteractionKind.EnterCave => this.RequestPortalTransfer(WorldPortalTargets.Caverns, target.TileX, target.TileY),
            InteractionKind.ExitCave => this.RequestPortalTransfer(WorldPortalTargets.Overworld, target.TileX, target.TileY),
            InteractionKind.Shrine => _session.Travel.TryPray(target.TileX, target.TileY),
            InteractionKind.Furnace => _session.Smelting.TryOpen(target.TileX, target.TileY),
            InteractionKind.Chest => _session.Storage.TryOpen(target.TileX, target.TileY),
            InteractionKind.GuildVault => _session.Social.Vault.TryOpen(),
            InteractionKind.FarmPlant => _session.Farming.TryFarm(FarmActionKind.Plant, target.TileX, target.TileY),
            InteractionKind.FarmWater or InteractionKind.FarmFill => _session.Farming.TryFarm(FarmActionKind.Water, target.TileX, target.TileY),
            InteractionKind.FarmHarvest => _session.Farming.TryFarm(FarmActionKind.Harvest, target.TileX, target.TileY),
            InteractionKind.FarmClear => _session.Farming.TryFarm(FarmActionKind.Clear, target.TileX, target.TileY),
            InteractionKind.Mailbox => _session.Mail.TryOpen(),
            InteractionKind.None => false,
            _ => false,
        };
    }

    /// <summary>Repeats the farm action of a held interact key (<see cref="FarmRepeat"/>).</summary>
    /// <param name="held">Whether the key is still down.</param>
    /// <param name="now">A monotonic clock in seconds.</param>
    public void UpdateHold(bool held, double now) => _farmRepeat?.Update(held, now);

    private bool TriggerPortalInteract(int tileX, int tileY)
    {
        string targetWorldId = string.Equals(_session.WorldId, WorldPortalTargets.Skyhaven, StringComparison.OrdinalIgnoreCase)
            ? WorldPortalTargets.Overworld
            : WorldPortalTargets.Skyhaven;
        return this.RequestPortalTransfer(targetWorldId, tileX, tileY);
    }

    private bool RequestPortalTransfer(string targetWorldId, int tileX, int tileY)
    {
        _ = _session.RequestPortalInteractAsync(targetWorldId, tileX, tileY);
        return true;
    }

    /// <summary>The door key: opens or closes the nearest door in reach, whatever else is nearer.</summary>
    /// <returns><see langword="true"/> when a request was sent.</returns>
    public bool TryToggleNearestDoor()
    {
        if (!_session.IsReady)
        {
            return false;
        }

        Span<InteractionCandidate> buffer = stackalloc InteractionCandidate[MaxCandidates];
        int count = this.Collect(buffer, doorsOnly: true);
        InteractionTarget door = InteractionTargeting.SelectNearest(_session.LocalPlayerInterpolatedPosition, buffer[..count]);
        return door.Exists && _session.Building.TryToggleDoor(door.TileX, door.TileY);
    }

    private int Collect(Span<InteractionCandidate> output, bool doorsOnly)
    {
        int count = 0;
        Vector2 player = _session.LocalPlayerInterpolatedPosition;
        float tile = _session.ChunkWorld.TileSize;
        BuildingGrid buildings = _session.ChunkWorld.Buildings;
        if (!doorsOnly)
        {
            IReadOnlyList<RemoteEntityView> remotes = _session.RemoteEntities;
            Span<ItemSlot> bag = stackalloc ItemSlot[PlayerInventoryLayout.TotalCapacity];
            _session.CopyInventorySlots(bag);
            for (int i = 0; i < remotes.Count && count < output.Length; i++)
            {
                RemoteEntityView e = remotes[i];
                (InteractionKind kind, float radius) = this.Classify(in e);
                if (kind != InteractionKind.None && StationReach.CanReachPosition(buildings, player, e.Position, tile, radius))
                {
                    if (kind == InteractionKind.PickUp && !LootRoom.Fits(bag, _session.Items.Rules.GetMaxStackSize(e.ArchetypeId), in e))
                    {
                        kind = InteractionKind.PickUpFull;
                    }

                    output[count++] = new InteractionCandidate(new InteractionTarget(kind, e.Position, e.NetworkId, 0, 0), radius);
                }
            }
        }

        ThingReach doorReach = InteractionReach.Of(StructureKind.WoodDoor);
        float doorRadius = doorReach.FarthestPx(tile);
        int span = (int)MathF.Ceiling((doorsOnly ? doorRadius : MathF.Max(doorRadius, ForgeRadius)) / tile);
        int ptx = (int)MathF.Floor(player.X / tile);
        int pty = (int)MathF.Floor(player.Y / tile);
        for (int dy = -span; dy <= span; dy++)
        {
            for (int dx = -span; dx <= span && count < output.Length; dx++)
            {
                int x = ptx + dx;
                int y = pty + dy;
                if (!doorsOnly && ShrineInteraction.TryGetCandidate(_session, buildings, player, tile, x, y, out InteractionCandidate shrine))
                {
                    output[count++] = shrine;
                    continue;
                }

                if (!buildings.TryGetStructure(x, y, out StructureTile st) || st.IsDestroyed)
                {
                    continue;
                }

                Vector2 centre = new((x + 0.5f) * tile, (y + 0.5f) * tile);
                if (st.Category == StructureCategory.Door)
                {
                    if (!StationReach.CanReachTile(buildings, player, tile, x, y, doorReach.WholeTiles + 1, allowTargetBarrier: true))
                    {
                        continue;
                    }

                    InteractionKind kind = st.DoorState == DoorState.Closed ? InteractionKind.OpenDoor : InteractionKind.CloseDoor;
                    output[count++] = new InteractionCandidate(new InteractionTarget(kind, centre, 0UL, x, y), doorRadius);
                }
                else if (!doorsOnly)
                {
                    if (!StationReach.CanReachTile(buildings, player, tile, x, y, StationReach.StructureTiles, allowTargetBarrier: false))
                    {
                        continue;
                    }

                    if (st.Type == StructureKind.ForgeAnvil)
                    {
                        output[count++] = new InteractionCandidate(new InteractionTarget(InteractionKind.Forge, centre, 0UL, x, y), ForgeRadius);
                    }
                    else if (st.Type == StructureKind.Furnace)
                    {
                        output[count++] = new InteractionCandidate(new InteractionTarget(InteractionKind.Furnace, centre, 0UL, x, y), InteractionReach.Of(st.Type).FarthestPx(tile));
                    }
                    else if (st.Type is StructureKind.WoodChest or StructureKind.CryptChest)
                    {
                        InteractionKind kind = GuildVaultChest.TryGet(_session.WorldId, out int vaultX, out int vaultY) && x == vaultX && y == vaultY
                            ? InteractionKind.GuildVault
                            : InteractionKind.Chest;
                        output[count++] = new InteractionCandidate(new InteractionTarget(kind, centre, 0UL, x, y), InteractionReach.Of(st.Type).FarthestPx(tile));
                    }
                    else if (OfferedBy(st.Type) is InteractionKind offered && offered != InteractionKind.None)
                    {
                        ThingReach reach = InteractionReach.Of(st.Type);
                        if (reach.Covers(player, tile, x, y) &&
                            StationReach.CanReachTile(buildings, player, tile, x, y, reach.WholeTiles, allowTargetBarrier: false))
                        {
                            output[count++] = new InteractionCandidate(new InteractionTarget(offered, centre, 0UL, x, y), reach.FarthestPx(tile));
                        }
                    }
                }
            }
        }

        return doorsOnly ? count : count + FarmInteraction.Collect(_session, output[count..]);
    }

    // What E does at a structure whose reach stands in InteractionReach.
    private static InteractionKind OfferedBy(StructureKind structure)
    {
        if (structure == StructureKind.AirshipBalloon)
        {
            return InteractionKind.Portal;
        }

        if (structure is StructureKind.CaveEntrance or StructureKind.CaveExit)
        {
            return structure == StructureKind.CaveEntrance ? InteractionKind.EnterCave : InteractionKind.ExitCave;
        }

        if (structure is StructureKind.Waystone or StructureKind.Mailbox)
        {
            return structure == StructureKind.Waystone ? InteractionKind.Waystone : InteractionKind.Mailbox;
        }

        return structure == StructureKind.BountyBoard ? InteractionKind.BountyBoard : InteractionKind.None;
    }

    private (InteractionKind Kind, float Radius) Classify(in RemoteEntityView e)
    {
        if (e.Kind == EntityKind.LootDrop)
        {
            return e.IsLootLocked ? (InteractionKind.None, 0f) : (InteractionKind.PickUp, PickupRadius);
        }

        if (e.Kind != EntityKind.Npc)
        {
            return (InteractionKind.None, 0f);
        }

        InteractionKind kind = WindowOpener.KindOf(_session.GetNpcCapabilities(e.ArchetypeId), _session.Quests.IsGoalNpc(e.ArchetypeId));
        return (kind, TalkRadius);
    }
}
