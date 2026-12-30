// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Numerics;
using Carbon.Contracts.Entities.Presence;
using Carbon.Contracts.Maps.Building;
using Carbon.Desktop.Abstractions.Session;
using Carbon.Desktop.Abstractions.World;
using Carbon.Desktop.Abstractions.World.Interaction;
using Carbon.Desktop.Abstractions.World.Views;
using Carbon.Items.Containers;
using Carbon.Maps.Building;
using Carbon.Maps.Building.Structures;
using Carbon.Maps.Streaming;

namespace Carbon.Desktop.Gameplay.Interaction;

/// <summary>
/// Everything around the player that the interact key could use: loot drops and people, shrines, doors and other
/// structures, and plots. Allocation-free.
/// </summary>
/// <param name="session">World session.</param>
internal sealed class InteractionCollector(IWorldSession session)
{
    /// <summary>Most candidates looked at in one frame (entities and structures together).</summary>
    public const int MaxCandidates = 96;

    private readonly IWorldSession _session = session ?? throw new ArgumentNullException(nameof(session));

    /// <summary>Fills <paramref name="output"/> and returns how many were found.</summary>
    /// <param name="output">Receives the candidates.</param>
    /// <param name="doorsOnly">Whether only doors are looked for.</param>
    public int Collect(Span<InteractionCandidate> output, bool doorsOnly)
    {
        int count = doorsOnly ? 0 : this.CollectEntities(output);
        Vector2 player = _session.LocalPlayerInterpolatedPosition;
        float tile = _session.ChunkWorld.TileSize;
        float doorRadius = InteractionReach.Of(StructureKind.WoodDoor).FarthestPx(tile);
        float stationRadius = InteractionReach.Station.FarthestPx(tile);
        int span = (int)MathF.Ceiling((doorsOnly ? doorRadius : MathF.Max(doorRadius, stationRadius)) / tile);
        int ptx = (int)MathF.Floor(player.X / tile);
        int pty = (int)MathF.Floor(player.Y / tile);
        for (int dy = -span; dy <= span; dy++)
        {
            for (int dx = -span; dx <= span && count < output.Length; dx++)
            {
                int x = ptx + dx;
                int y = pty + dy;
                if (!doorsOnly && ShrineInteraction.TryGetCandidate(_session, player, x, y, out InteractionCandidate shrine))
                {
                    output[count++] = shrine;
                }
                else if (this.TryStructure(player, x, y, doorsOnly, out InteractionCandidate structure))
                {
                    output[count++] = structure;
                }
            }
        }

        return doorsOnly ? count : count + FarmInteraction.Collect(_session, output[count..]);
    }

    private int CollectEntities(Span<InteractionCandidate> output)
    {
        int count = 0;
        Vector2 player = _session.LocalPlayerInterpolatedPosition;
        HandRule hand = _session.ChunkWorld.Hand;
        IReadOnlyList<RemoteEntityView> remotes = _session.RemoteEntities;
        Span<ItemSlot> bag = stackalloc ItemSlot[PlayerInventoryLayout.TotalCapacity];
        _session.CopyInventorySlots(bag);
        for (int i = 0; i < remotes.Count && count < output.Length; i++)
        {
            RemoteEntityView e = remotes[i];
            (InteractionKind kind, float radius) = this.Classify(in e);
            if (kind != InteractionKind.None && hand.ReachesPoint(player, e.Position, radius))
            {
                if (kind == InteractionKind.PickUp && !LootRoom.Fits(bag, _session.Items.Rules.GetMaxStackSize(e.ArchetypeId), in e))
                {
                    kind = InteractionKind.PickUpFull;
                }

                output[count++] = new InteractionCandidate(new InteractionTarget(kind, e.Position, e.NetworkId, 0, 0), radius);
            }
        }

        return count;
    }

    private bool TryStructure(Vector2 player, int x, int y, bool doorsOnly, out InteractionCandidate candidate)
    {
        candidate = default;
        ChunkWorld2D world = _session.ChunkWorld;
        if (!world.Buildings.TryGetStructure(x, y, out StructureTile st) || st.IsDestroyed)
        {
            return false;
        }

        InteractionKind kind;
        ThingReach asked;
        ThingReach offered;
        if (st.Category == StructureCategory.Door)
        {
            kind = st.DoorState == DoorState.Closed ? InteractionKind.OpenDoor : InteractionKind.CloseDoor;
            asked = offered = InteractionReach.Of(StructureKind.WoodDoor);
        }
        else
        {
            kind = doorsOnly ? InteractionKind.None : StructureAct.Of(st.Type, _session.WorldId, x, y);
            if (kind == InteractionKind.None)
            {
                return false;
            }

            (asked, offered) = StructureAct.ReachOf(st.Type, kind);
        }

        if (!world.Hand.ReachesTile(player, x, y, asked))
        {
            return false;
        }

        float tile = world.TileSize;
        Vector2 centre = new((x + 0.5f) * tile, (y + 0.5f) * tile);
        candidate = new InteractionCandidate(new InteractionTarget(kind, centre, 0UL, x, y), offered.FarthestPx(tile));
        return true;
    }

    private (InteractionKind Kind, float Radius) Classify(in RemoteEntityView e)
    {
        if (e.Kind == EntityKind.LootDrop)
        {
            // The server re-checks the pickup.
            return e.IsLootLocked ? (InteractionKind.None, 0f) : (InteractionKind.PickUp, InteractionReach.PickupPx);
        }

        if (e.Kind != EntityKind.Npc)
        {
            return (InteractionKind.None, 0f);
        }

        InteractionKind kind = WindowOpener.KindOf(_session.GetNpcCapabilities(e.ArchetypeId), _session.Quests.IsGoalNpc(e.ArchetypeId));
        return (kind, InteractionReach.TalkPx);
    }
}
