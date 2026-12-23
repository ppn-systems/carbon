// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using System.Threading.Tasks;
using Carbon.Abstractions.World;
using Carbon.Application.World.Actors;
using Carbon.Application.World.Commands;
using Carbon.Application.World.Commerce;
using Carbon.Application.World.Loot;
using Carbon.Application.World.Players;
using Carbon.Application.World.Replication.Messages;
using Carbon.Application.World.Seasons;
using Carbon.Contracts.Common;
using Carbon.Economy.Seasons;
using Carbon.Items.Catalog;
using Carbon.Items.Containers;
using Carbon.Items.Definitions;
using Carbon.Primitives.Random;
using Carbon.Simulation.ECS;

namespace Carbon.Application.World;

/// <summary>The seasonal events (ADR-109): tokens from kills, the keeper's exchange and the administrator's switch.</summary>
public sealed partial class AuthoritativeWorld
{
    /// <summary>The most of one offer a request may take.</summary>
    private const int SeasonExchangeLimit = 99;

    private const byte SeasonFollowsCalendar = byte.MaxValue;

    internal SeasonService Seasons => _seasons;

    /// <inheritdoc/>
    public ValueTask<WorldMutationOutcome> SubmitSeasonExchangeAsync(ulong connectionId, ulong keeperNetworkId, ushort itemId, ushort quantity) =>
        _commands.SubmitEntityCommandAsync(WorldCommandKind.SeasonExchange, connectionId, keeperNetworkId, itemId, quantity);

    /// <inheritdoc/>
    public ValueTask<WorldMutationOutcome> SubmitSeasonSwitchAsync(ulong connectionId, SeasonKind? season) =>
        _commands.SubmitAsync(WorldCommandKind.SeasonSwitch, connectionId, arg0: season is { } forced ? (ushort)forced : SeasonFollowsCalendar);

    /// <summary>Runs on the tick. A forced season applies to every world at its next second.</summary>
    public OpStatus TrySeasonSwitch(ushort season)
    {
        if (season != SeasonFollowsCalendar && season > (ushort)SeasonKind.Christmas)
        {
            return OpStatus.Invalid;
        }

        _seasons.Switch.Force(season == SeasonFollowsCalendar ? null : (SeasonKind)season);
        return OpStatus.Ok;
    }

    /// <summary>
    /// Trades tokens for goods at the keeper (ADR-109 D3): everything is checked first and the bag changes all at once,
    /// so a refused request changes nothing. Runs on the tick.
    /// </summary>
    public OpStatus TrySeasonExchange(ulong connectionId, ulong keeperNetworkId, ushort itemId, ushort quantity)
    {
        lock (_gate)
        {
            if (!_players.TryGetByConnection(connectionId, out PlayerState? state) || state.IsDead)
            {
                return OpStatus.Forbidden;
            }

            if (quantity is 0 or > SeasonExchangeLimit)
            {
                return OpStatus.Invalid;
            }

            SeasonKind season = _seasons.Current();
            if (season == SeasonKind.None || _economy?.Festivals?.Get(season) is not { } festival ||
                !festival.TryGetOffer(itemId, out FestivalOffer offer))
            {
                return OpStatus.NotFound;
            }

            if (keeperNetworkId != _seasons.KeeperNetworkId || keeperNetworkId == 0UL ||
                !_simulation.TryGetEntityByNetworkId(keeperNetworkId, out Entity keeper) ||
                !_simulation.Entities.HasTransform(keeper) || !_simulation.Entities.HasTransform(state.Entity) ||
                Vector2.DistanceSquared(
                    _simulation.Entities.GetTransform(state.Entity).Position,
                    _simulation.Entities.GetTransform(keeper).Position) > EconomyService.VendorRangeSq)
            {
                return OpStatus.OutOfRange;
            }

            int price = offer.Tokens * quantity;
            ReadOnlySpan<ItemSlot> slots = state.Inventory.Slots;
            int bag = Math.Min(PlayerInventoryLayout.BagLimit, slots.Length);
            InventoryContainer draft = new(bag);
            for (int i = 0; i < bag; i++)
            {
                draft.SetSlot(i, slots[i]);
            }

            if (draft.TryRemove(festival.TokenItemId, price) != price ||
                draft.TryAdd(new ItemSlot(offer.ItemId, quantity), _itemRules.Items) != 0)
            {
                return OpStatus.Conflict;
            }

            for (int i = 0; i < bag; i++)
            {
                ItemSlot after = draft.GetSlot(i);
                if (after != state.Inventory.GetSlot(i))
                {
                    state.Inventory.SetSlot(i, after);
                    _outbound.Pending.SlotChanges.Add(new OutboundSlotChange(connectionId, (ushort)i, after));
                }
            }

            _codex.RecordItemDiscoveredLocked(state, offer.ItemId);
            this.MarkCharacterDirtyLocked(state, inventoryChanged: true);
            return OpStatus.Ok;
        }
    }

    // ADR-109 D2: a same-level kill during an event may also drop that event's token, rolled from the secret key.
    internal void TryDropSeasonTokenLocked(PlayerState attacker, int attackerStage, in NpcActorProfile meta, ulong monsterNetworkId, Vector2 position)
    {
        SeasonKind season = _seasons.Current();
        if (season == SeasonKind.None || _economy is not { Seasons: { } calendar, Festivals: { } festivals } ||
            festivals.Get(season) is not { } festival || meta.Level + calendar.TokenLevelGap < attackerStage)
        {
            return;
        }

        DeterministicRandom random = _entropy.KeyAt(_currentTick).CreateRandom(GameplayDomain.SeasonToken, _currentTick, monsterNetworkId);
        if (random.NextFloat() >= calendar.TokenDropChance)
        {
            return;
        }

        LootClaim claim = LootClaim.FromRules(
            _economy.Config.GroundLoot,
            attacker.SourceCharacter.Id,
            attacker.Session.PlayerNetworkId,
            _currentTick,
            this.TickRate);
        ItemSlot token = new(festival.TokenItemId, 1);
        _groundLoot.SpawnClaimed(position + new Vector2(10f, 8f), in token, in claim);
    }

    // ADR-109 D5: a town refuses every blow, but a firework is only for the eyes and the festival is held in one.
    private bool IsHoldingFireworkLocked(PlayerState state, byte hotbarSlot) =>
        hotbarSlot < 9 && hotbarSlot < state.Inventory.Capacity &&
        _itemRules.Items.TryGet(state.Inventory.GetSlot(hotbarSlot).ItemId, out ItemArchetype? held) && held.Firework > 0;
}
