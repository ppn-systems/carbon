// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Numerics;
using Carbon.Contracts.Entities.Duels;
using Carbon.Contracts.Entities.Presence;
using Carbon.Desktop.Abstractions.World.Activities.Runs;
using Carbon.Desktop.Abstractions.World.Exploration;
using Carbon.Desktop.Abstractions.World.Ports;
using Carbon.Desktop.Abstractions.World.Views;
using Carbon.Desktop.Gameplay.Interaction;
using Carbon.Desktop.Hud.Composition;
using Carbon.Progression.Actors;

namespace Carbon.Desktop.Gameplay.Input.WorldPresses;

/// <summary>
/// One pass over the entities around the player, in list order: the first under the cursor that means something decides.
/// An NPC with a window opens it; another player becomes the target; a monster is locked.
/// </summary>
internal sealed class EntityPress(
    IWorldTerrainView terrain,
    INpcCapabilityLookup npcs,
    IWorldEconomyView economy,
    IQuestSession quests,
    IHeroRequests hero,
    HudOverlayRenderer hud,
    IWindowOpener windows) : IPressHandler
{
    /// <summary>UI: a click on an NPC within this many world pixels of it talks to it.</summary>
    private const float NpcClickRadius = 24f;

    /// <summary>
    /// Takes the press when a window opened or a player was targeted. A locked monster does <b>not</b> take it: the same
    /// press goes on to the hammer, the kit or the strike. Neither does an NPC whose window does not open, but it ends
    /// the pass.
    /// </summary>
    public bool TryHandle(in WorldPress press)
    {
        Vector2 aim = press.Cursor;
        IReadOnlyList<RemoteEntityView> remotes = terrain.RemoteEntities;
        for (int i = 0; i < remotes.Count; i++)
        {
            RemoteEntityView entity = remotes[i];
            if (entity.Kind == EntityKind.Npc && this.TryReachWindow(in entity, aim, out InteractionKind window))
            {
                return windows.TryOpen(new InteractionTarget(window, entity.Position, entity.NetworkId, 0, 0));
            }

            // ADR-084: a click on the duel opponent is a swing, not a selection.
            if (hud.State.Duel is { Phase: DuelPhase.Countdown or DuelPhase.Fighting } duel && duel.OpponentNetworkId == entity.NetworkId)
            {
                continue;
            }

            // ADR-059: clicking another player targets them (the player target frame), and does not swing.
            if (entity.Kind == EntityKind.Player && IsUnder(aim, in entity))
            {
                hud.State.FocusPlayerTarget(entity.NetworkId);
                return true;
            }

            if (entity.Kind == EntityKind.Monster && entity.CurrentHealth > 0f && IsUnder(aim, in entity))
            {
                hero.SetLockedTarget(entity.NetworkId);
                return false;
            }
        }

        return false;
    }

    private static bool IsUnder(Vector2 aim, in RemoteEntityView entity)
    {
        float radius = MathF.Max(22f, entity.Radius + 12f);
        return Vector2.DistanceSquared(aim, entity.Position) <= radius * radius;
    }

    // A forge artisan needs its forge in reach; every other NPC the player near it.
    private bool TryReachWindow(in RemoteEntityView npc, Vector2 aim, out InteractionKind window)
    {
        // The trader press was asked before this one: a trader that reaches here gives no trade, so its next offer answers.
        NpcCapabilities capabilities = npcs.GetNpcCapabilities(npc.ArchetypeId) & ~NpcCapabilities.Trader;
        window = WindowOpener.KindOf(capabilities, quests.IsGoalNpc(npc.ArchetypeId));
        if (window == InteractionKind.None || Vector2.DistanceSquared(aim, npc.Position) > NpcClickRadius * NpcClickRadius)
        {
            return false;
        }

        return window == InteractionKind.Forge
            ? economy.IsNearForgeStation()
            : WindowOpener.IsInClickReach(terrain.ChunkWorld.Hand, terrain.LocalPlayerInterpolatedPosition, npc.Position);
    }
}
