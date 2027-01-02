// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.App.Abstractions.World.Activities.Runs;
using Carbon.App.Abstractions.World.Exploration;
using Carbon.App.Abstractions.World.Ports;
using Carbon.App.Hud.Status.Targeting;
using Carbon.Contracts.Maps.Travel;
using Carbon.Graphics.Batching.Common;

namespace Carbon.App.Gameplay.Interaction;

/// <summary>
/// The interact key (E). Once per frame <see cref="Refresh"/> collects everything the key could use
/// (<see cref="InteractionCollector"/>) and keeps the nearest one as <see cref="Current"/>. <see cref="BuildPrompt"/> draws
/// the prompt for <see cref="Current"/> and <see cref="TryInteract"/> acts on <see cref="Current"/>, so the two can never
/// disagree. The server validates every request. Allocation-free per frame.
/// </summary>
/// <param name="terrain">The world around the hero.</param>
/// <param name="travel">Shrines and journeys.</param>
/// <param name="inventory">What the hero carries.</param>
/// <param name="construction">What may be built.</param>
/// <param name="npcs">Who offers what.</param>
/// <param name="quests">Whom a quest points at.</param>
/// <param name="requests">What the key asks of the server.</param>
internal sealed class InteractionController(
    IWorldTerrainView terrain,
    ITravelSession travel,
    IWorldInventoryView inventory,
    IWorldConstructionView construction,
    INpcCapabilityLookup npcs,
    IQuestSession quests,
    InteractionRequests requests)
{
    private readonly IWorldTerrainView _terrain = terrain ?? throw new ArgumentNullException(nameof(terrain));
    private readonly InteractionCollector _collector = new(terrain, travel, inventory, construction, npcs, quests);
    private readonly PromptFrame _prompt = new(terrain, travel, construction);
    private FarmRepeat? _farmRepeat;

    /// <summary>Gets the target of the interact key this frame (also what the prompt shows).</summary>
    public InteractionTarget Current { get; private set; }

    /// <summary>Collects the candidates around the player and keeps the nearest usable one as <see cref="Current"/>.</summary>
    /// <returns>The new <see cref="Current"/>.</returns>
    public InteractionTarget Refresh()
    {
        if (!_terrain.IsReady)
        {
            this.Current = InteractionTarget.None;
            return this.Current;
        }

        Span<InteractionCandidate> buffer = stackalloc InteractionCandidate[InteractionCollector.MaxCandidates];
        int count = _collector.Collect(buffer, doorsOnly: false);
        this.Current = InteractionTargeting.SelectNearest(_terrain.LocalPlayerInterpolatedPosition, buffer[..count]);
        return this.Current;
    }

    /// <summary>Builds the prompt for <see cref="Current"/> (<see cref="PromptFrame.BuildPrompt"/>).</summary>
    /// <param name="worldToScreen">Projects a world position to the screen (the scene's camera).</param>
    /// <param name="hero">The box of the hero in world units, from the feet to the hat.</param>
    /// <param name="textBox">The box of the plate or loot name of an entity on screen, which the prompt stands clear of.</param>
    /// <param name="heroPlate">The box of the hero's own name plate on screen, which the prompt stays off.</param>
    /// <returns>The prompt, or <see langword="null"/>.</returns>
    public InteractionPrompt? BuildPrompt(Func<Vector2, Vector2> worldToScreen, RectangleF hero, Func<ulong, RectangleF>? textBox = null, RectangleF heroPlate = default) =>
        _prompt.BuildPrompt(this.Current, worldToScreen, hero, textBox, heroPlate);

    /// <summary>Takes the cursor in world units: the plot under it is the one whose state shows.</summary>
    public void Aim(Vector2 world) => _prompt.Aim(world);

    /// <summary>Acts on <see cref="Current"/>.</summary>
    /// <param name="windows">Opens the window of a target that has one.</param>
    /// <returns><see langword="true"/> when a request was sent or a window opened.</returns>
    public bool TryInteract(IWindowOpener windows)
    {
        ArgumentNullException.ThrowIfNull(windows);
        InteractionTarget target = this.Current;
        (_farmRepeat ??= new FarmRepeat(_terrain, construction, inventory)).Begin(in target);
        return target.Kind switch
        {
            InteractionKind.PickUp or InteractionKind.PickUpFull => requests.TryPickUp(target.NetworkId),
            InteractionKind.Trade => requests.TryTrade(target.NetworkId),
            InteractionKind.OpenDoor or InteractionKind.CloseDoor => requests.TryToggleDoor(target.TileX, target.TileY),
            InteractionKind.Forge or InteractionKind.SkillMaster or InteractionKind.LuckyWheel or InteractionKind.Tower
                or InteractionKind.Quest or InteractionKind.Festival or InteractionKind.Rift or InteractionKind.Waystone
                or InteractionKind.BountyBoard or InteractionKind.InnBoard or InteractionKind.Auction
                or InteractionKind.Craft or InteractionKind.Cook or InteractionKind.Brew => windows.TryOpen(in target),
            InteractionKind.Portal => this.TriggerPortalInteract(target.TileX, target.TileY),
            InteractionKind.EnterCave => this.RequestPortalTransfer(WorldPortalTargets.Caverns, target.TileX, target.TileY),
            InteractionKind.ExitCave => this.RequestPortalTransfer(WorldPortalTargets.Overworld, target.TileX, target.TileY),
            InteractionKind.DescendShaft => this.RequestPortalTransfer(WorldPortalTargets.Underworld, target.TileX, target.TileY),
            InteractionKind.ClimbAscent => this.RequestPortalTransfer(WorldPortalTargets.Caverns, target.TileX, target.TileY),
            InteractionKind.Shrine => travel.TryPray(target.TileX, target.TileY),
            InteractionKind.FarmPlant => _terrain.Farming.TryPlant(target.TileX, target.TileY),
            InteractionKind.FarmWater or InteractionKind.FarmFill => _terrain.Farming.TryWater(target.TileX, target.TileY),
            InteractionKind.FarmHarvest => _terrain.Farming.TryHarvest(target.TileX, target.TileY),
            InteractionKind.FarmClear => _terrain.Farming.TryClearPlot(target.TileX, target.TileY),
            InteractionKind.Furnace => requests.TryOpenFurnace(target.TileX, target.TileY),
            InteractionKind.Chest => requests.TryOpenChest(target.TileX, target.TileY),
            InteractionKind.GuildVault => requests.TryOpenGuildVault(),
            InteractionKind.Mailbox => requests.TryOpenMail(),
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
        string targetWorldId = string.Equals(_terrain.WorldId, WorldPortalTargets.Skyhaven, StringComparison.OrdinalIgnoreCase)
            ? WorldPortalTargets.Overworld
            : WorldPortalTargets.Skyhaven;
        return this.RequestPortalTransfer(targetWorldId, tileX, tileY);
    }

    private bool RequestPortalTransfer(string targetWorldId, int tileX, int tileY)
    {
        requests.RequestPortal(targetWorldId, tileX, tileY);
        return true;
    }

    /// <summary>The door key: opens or closes the nearest door in reach, whatever else is nearer.</summary>
    /// <returns><see langword="true"/> when a request was sent.</returns>
    public bool TryToggleNearestDoor()
    {
        if (!_terrain.IsReady)
        {
            return false;
        }

        Span<InteractionCandidate> buffer = stackalloc InteractionCandidate[InteractionCollector.MaxCandidates];
        int count = _collector.Collect(buffer, doorsOnly: true);
        InteractionTarget door = InteractionTargeting.SelectNearest(_terrain.LocalPlayerInterpolatedPosition, buffer[..count]);
        return door.Exists && requests.TryToggleDoor(door.TileX, door.TileY);
    }
}
