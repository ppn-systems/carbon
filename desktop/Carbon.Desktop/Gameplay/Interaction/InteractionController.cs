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
using Carbon.Progression.Actors;
using Carbon.Desktop.Gameplay.Storage;
using Carbon.Desktop.Hud.Targeting;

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

    /// <summary>UI: distance in world pixels within which a forge (anvil or forge artisan) can be used.</summary>
    private const float ForgeRadius = StationReach.NpcPx;

    /// <summary>UI: distance in world pixels within which a storage chest or furnace prompt appears.</summary>
    private const float ContainerRadius = 112f;

    /// <summary>UI: distance in tiles from the player to a door's centre within which it can be opened or closed.</summary>
    private const float DoorRadiusTiles = 2.5f;

    /// <summary>UI: height in screen pixels of the prompt box (it hangs below an entity target).</summary>
    private const float PromptHeightPixels = 26f;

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
    /// Builds the prompt for <see cref="Current"/>: under an NPC or a ground drop (so it never covers the name tag), just
    /// above a door or an anvil. <see langword="null"/> when nothing is in reach.
    /// </summary>
    /// <param name="worldToScreen">Projects a world position to the screen (the scene's camera).</param>
    /// <returns>The prompt, or <see langword="null"/>.</returns>
    public InteractionPrompt? BuildPrompt(Func<Vector2, Vector2> worldToScreen)
    {
        ArgumentNullException.ThrowIfNull(worldToScreen);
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
            return new InteractionPrompt(InteractionKind.None, worldToScreen(centre + new Vector2(0f, -0.6f * size)), shown);
        }

        if (!target.Exists)
        {
            return null;
        }

        float tile = _session.ChunkWorld.TileSize;
        bool entity = target.NetworkId != 0UL;
        Vector2 screen = worldToScreen(target.Position + new Vector2(0f, entity ? 0.55f * tile : -0.6f * tile));
        return new InteractionPrompt(target.Kind, entity ? screen + new Vector2(0f, PromptHeightPixels) : screen, plot);
    }

    /// <summary>Takes the cursor in world units: the plot under it is the one whose state shows.</summary>
    public void Aim(Vector2 world) => _aim = world;

    /// <summary>Acts on <see cref="Current"/>.</summary>
    /// <param name="openForge">Opens the forge window (the scene owns it).</param>
    /// <param name="openBountyBoard">Optional callback opening the bounty board modal at <c>(tileX, tileY)</c>.</param>
    /// <param name="openSkillMaster">Optional callback opening the Skill Master training modal for the target NPC network ID.</param>
    /// <param name="openLuckyWheel">Optional callback opening the Fortune Teller Lucky Wheel modal for the target NPC network ID.</param>
    /// <param name="openTower">Optional callback opening the challenge tower window for the target NPC network ID.</param>
    /// <param name="openQuests">Optional callback opening the quest book beside the target NPC network ID.</param>
    /// <param name="openFestival">Optional callback opening the festival shop for the target NPC network ID.</param>
    /// <param name="openRift">Optional callback opening the party rift window for the target NPC network ID.</param>
    /// <param name="openWaystone">Optional callback opening the waystone window at <c>(tileX, tileY)</c>.</param>
    /// <returns><see langword="true"/> when a request was sent or a window opened.</returns>
    public bool TryInteract(
        Func<bool> openForge,
        Func<int, int, bool>? openBountyBoard = null,
        Func<ulong, bool>? openSkillMaster = null,
        Func<ulong, bool>? openLuckyWheel = null,
        Func<ulong, bool>? openTower = null,
        Func<ulong, bool>? openQuests = null,
        Func<ulong, bool>? openFestival = null,
        Func<ulong, bool>? openRift = null,
        Func<int, int, bool>? openWaystone = null)
    {
        ArgumentNullException.ThrowIfNull(openForge);
        InteractionTarget target = this.Current;
        (_farmRepeat ??= new FarmRepeat(_session)).Begin(in target);
        return target.Kind switch
        {
            InteractionKind.PickUp or InteractionKind.PickUpFull => _session.TryPickupLoot(target.NetworkId),
            InteractionKind.Trade => _session.Trading.TryOpen(target.NetworkId),
            InteractionKind.SkillMaster => openSkillMaster is not null && openSkillMaster(target.NetworkId),
            InteractionKind.LuckyWheel => openLuckyWheel is not null && openLuckyWheel(target.NetworkId),
            InteractionKind.Tower => openTower is not null && openTower(target.NetworkId),
            InteractionKind.Quest => openQuests is not null && openQuests(target.NetworkId),
            InteractionKind.Festival => openFestival is not null && openFestival(target.NetworkId),
            InteractionKind.Rift => openRift is not null && openRift(target.NetworkId),
            InteractionKind.OpenDoor or InteractionKind.CloseDoor => _session.TryToggleDoor(target.TileX, target.TileY),
            InteractionKind.Forge => openForge(),
            InteractionKind.Portal => this.TriggerPortalInteract(target.TileX, target.TileY),
            InteractionKind.EnterCave => this.RequestPortalTransfer(WorldPortalTargets.Caverns, target.TileX, target.TileY),
            InteractionKind.ExitCave => this.RequestPortalTransfer(WorldPortalTargets.Overworld, target.TileX, target.TileY),
            InteractionKind.Waystone => openWaystone is not null && openWaystone(target.TileX, target.TileY),
            InteractionKind.Shrine => _session.TryPrayAtShrine(target.TileX, target.TileY),
            InteractionKind.BountyBoard => openBountyBoard is not null && openBountyBoard(target.TileX, target.TileY),
            InteractionKind.Furnace => _session.Smelting.TryOpen(target.TileX, target.TileY),
            InteractionKind.Chest => _session.Storage.TryOpen(target.TileX, target.TileY),
            InteractionKind.GuildVault => _session.Social.Vault.TryOpen(),
            InteractionKind.Auction => _session.Auction.TryOpen(),
            InteractionKind.FarmPlant => _session.TryFarm(FarmActionKind.Plant, target.TileX, target.TileY),
            InteractionKind.FarmWater or InteractionKind.FarmFill => _session.TryFarm(FarmActionKind.Water, target.TileX, target.TileY),
            InteractionKind.FarmHarvest => _session.TryFarm(FarmActionKind.Harvest, target.TileX, target.TileY),
            InteractionKind.FarmClear => _session.TryFarm(FarmActionKind.Clear, target.TileX, target.TileY),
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
        return door.Exists && _session.TryToggleDoor(door.TileX, door.TileY);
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
                    if (kind == InteractionKind.PickUp && !LootRoom.Fits(bag, _session.Items.GetMaxStackSize(e.ArchetypeId), in e))
                    {
                        kind = InteractionKind.PickUpFull;
                    }

                    output[count++] = new InteractionCandidate(new InteractionTarget(kind, e.Position, e.NetworkId, 0, 0), radius);
                }
            }
        }

        float doorRadius = DoorRadiusTiles * tile;
        int doorReachTiles = (int)MathF.Ceiling(DoorRadiusTiles) + 1;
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
                    if (!StationReach.CanReachTile(buildings, player, tile, x, y, doorReachTiles, allowTargetBarrier: true))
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
                        output[count++] = new InteractionCandidate(new InteractionTarget(InteractionKind.Furnace, centre, 0UL, x, y), ContainerRadius);
                    }
                    else if (st.Type is StructureKind.WoodChest or StructureKind.CryptChest)
                    {
                        InteractionKind kind = GuildVaultChest.TryGet(_session.WorldId, out int vaultX, out int vaultY) && x == vaultX && y == vaultY
                            ? InteractionKind.GuildVault
                            : InteractionKind.Chest;
                        output[count++] = new InteractionCandidate(new InteractionTarget(kind, centre, 0UL, x, y), ContainerRadius);
                    }
                    else if (st.Type == StructureKind.AirshipBalloon)
                    {
                        output[count++] = new InteractionCandidate(new InteractionTarget(InteractionKind.Portal, centre, 0UL, x, y), ForgeRadius);
                    }
                    else if (st.Type == StructureKind.CaveEntrance)
                    {
                        output[count++] = new InteractionCandidate(new InteractionTarget(InteractionKind.EnterCave, centre, 0UL, x, y), ForgeRadius);
                    }
                    else if (st.Type == StructureKind.CaveExit)
                    {
                        output[count++] = new InteractionCandidate(new InteractionTarget(InteractionKind.ExitCave, centre, 0UL, x, y), ForgeRadius);
                    }
                    else if (st.Type == StructureKind.Waystone)
                    {
                        output[count++] = new InteractionCandidate(new InteractionTarget(InteractionKind.Waystone, centre, 0UL, x, y), ForgeRadius);
                    }
                    else if (st.Type == StructureKind.Mailbox)
                    {
                        output[count++] = new InteractionCandidate(new InteractionTarget(InteractionKind.Mailbox, centre, 0UL, x, y), ForgeRadius);
                    }
                    else if (st.Type == StructureKind.BountyBoard)
                    {
                        output[count++] = new InteractionCandidate(new InteractionTarget(InteractionKind.BountyBoard, centre, 0UL, x, y), ForgeRadius);
                    }
                }
            }
        }

        return doorsOnly ? count : count + FarmInteraction.Collect(_session, output[count..]);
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

        // A trading blacksmith trades on E (its forge stays on U); a forge artisan who does not trade opens the forge.
        NpcCapabilities caps = _session.GetNpcCapabilities(e.ArchetypeId);
        // A talk goal wins over the NPC's own service; a quest giver has no other.
        return (caps & NpcCapabilities.Quest) != 0 || _session.IsQuestGoalNpc(e.ArchetypeId) ? (InteractionKind.Quest, TalkRadius)
            : (caps & NpcCapabilities.Auction) != 0 ? (InteractionKind.Auction, TalkRadius)
            : (caps & NpcCapabilities.Tower) != 0 ? (InteractionKind.Tower, TalkRadius)
            : (caps & NpcCapabilities.Festival) != 0 ? (InteractionKind.Festival, TalkRadius)
            : (caps & NpcCapabilities.Rift) != 0 ? (InteractionKind.Rift, TalkRadius)
            : (caps & NpcCapabilities.LuckyWheel) != 0 ? (InteractionKind.LuckyWheel, TalkRadius)
            : (caps & NpcCapabilities.SkillMaster) != 0 ? (InteractionKind.SkillMaster, TalkRadius)
            : (caps & NpcCapabilities.Trader) != 0 ? (InteractionKind.Trade, TalkRadius)
            : (caps & NpcCapabilities.ForgeArtisan) != 0 ? (InteractionKind.Forge, ForgeRadius)
            : (InteractionKind.None, 0f);
    }
}
