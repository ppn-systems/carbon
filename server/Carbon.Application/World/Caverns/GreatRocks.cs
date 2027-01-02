// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Numerics;
using Carbon.AI.Threat;
using Carbon.Application.World.Core;
using Carbon.Application.World.Loot;
using Carbon.Application.World.Players;
using Carbon.Application.World.Props;
using Carbon.Creatures;
using Carbon.Economy.Treasure;
using Carbon.Items.Containers;
using Carbon.Simulation.ECS;
using Carbon.Simulation.World;

namespace Carbon.Application.World.Caverns;

/// <summary>
/// What the great rocks hold (ADR-228 D2, D3): drawn as one breaks, with a key of gameplay entropy, so that it exists
/// nowhere before. Items lie there for anyone; a monster comes out after a short pause and goes for who broke the rock.
/// Call under the world lock.
/// </summary>
internal sealed class GreatRocks(
    GreatRockDraw draw,
    IWorldClock clock,
    GroundLootService groundLoot,
    WorldSimulation simulation,
    CreatureSystems creatures,
    GreatRockPlaces places,
    ushort tickRate) : IGreatRocks
{
    // Beside the stone, which lies at the middle of the tile.
    private static readonly Vector2 s_beside = new(-7f, 5f);

    private readonly List<GreatRockCall> _calls = new(8);

    /// <inheritdoc/>
    public void Opened(PlayerState? breaker, int tileX, int tileY)
    {
        ulong tick = clock.CurrentTick;
        if (!draw.TryDraw(tick, tileX, tileY, out GreatRockContent content, out GreatRockBand band, out float warningSeconds))
        {
            return;
        }

        if (content.IsMonster)
        {
            ulong wait = (ulong)MathF.Ceiling(warningSeconds * tickRate);
            _calls.Add(new GreatRockCall(tick + wait, tileX, tileY, breaker?.Entity ?? Entity.Null, band.Fallback));
            return;
        }

        this.Leave(tileX, tileY, in content);
    }

    /// <summary>Brings out the monsters whose pause has passed; where nobody is left to meet one, the call is dropped.</summary>
    public void StepLocked()
    {
        for (int i = _calls.Count - 1; i >= 0; i--)
        {
            GreatRockCall call = _calls[i];
            if (call.DueTick <= clock.CurrentTick)
            {
                _calls.RemoveAt(i);
                if (places.IsWatched(call.TileX, call.TileY))
                {
                    this.BringOut(in call);
                }
            }
        }
    }

    private void BringOut(in GreatRockCall call)
    {
        Span<Vector2> place = [places.Middle(call.TileX, call.TileY)];
        Span<Entity> called = stackalloc Entity[1];
        if (creatures.Spawner.CallPack(simulation, place, clock.CurrentTick, called) == 0)
        {
            GreatRockContent fallback = call.Fallback;
            this.Leave(call.TileX, call.TileY, in fallback);
            return;
        }

        FightJoining.Join(simulation.Entities, called[0], simulation.Entities.IsAlive(call.Quarry) ? call.Quarry : Entity.Null);
    }

    private void Leave(int tileX, int tileY, in GreatRockContent content)
    {
        if (content.ItemId == 0U)
        {
            return;
        }

        ItemSlot item = new(content.ItemId, content.Quantity);
        groundLoot.Spawn(places.Middle(tileX, tileY) + s_beside, in item, fromProp: true);
    }
}
