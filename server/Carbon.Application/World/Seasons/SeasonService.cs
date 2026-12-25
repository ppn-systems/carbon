// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Numerics;
using System.Threading;
using Carbon.Application.World.Actors;
using Carbon.Application.World.Codex;
using Carbon.Application.World.Commerce;
using Carbon.Application.World.Entropy;
using Carbon.Application.World.Hosting;
using Carbon.Application.World.Loot;
using Carbon.Application.World.Players;
using Carbon.Application.World.Replication;
using Carbon.Application.World.Replication.Messages;
using Carbon.Contracts.Common;
using Carbon.Contracts.Social;
using Carbon.Economy;
using Carbon.Economy.Seasons;
using Carbon.Items.Catalog;
using Carbon.Items.Containers;
using Carbon.Items.Definitions;
using Carbon.Primitives.Random;
using Carbon.Simulation.ECS;
using Carbon.Simulation.World;

namespace Carbon.Application.World.Seasons;

/// <summary>
/// The seasonal events of one world (ADR-109): once a second it reads the calendar and the switch, keeps the festival
/// keeper in Skyhaven while an event runs, and tells each player what runs. A second with nothing new allocates nothing.
/// It also trades the tokens at the keeper, drops them from kills and takes the administrator's switch. Call under the
/// world lock, except <see cref="TryExchange"/>, which takes it.
/// </summary>
internal sealed class SeasonService
{
    private static readonly string[][] s_args =
        [["none"], ["tet"], ["hung_kings"], ["mid_autumn"], ["halloween"], ["christmas"]];

    private readonly PlayerRegistry _players;
    private readonly WorldSimulation _simulation;
    private readonly SettlementNpcSpawner _spawner;
    private readonly Dictionary<ulong, NpcActorProfile> _actors;
    private readonly bool _hub;
    private readonly Func<GameEconomy?> _economy;
    private readonly OutboundTickBuffer _outbound;
    private readonly TimeProvider _time;
    private readonly SeasonSwitch _switch;
    private readonly Lock _gate;
    private readonly GameplayEntropy _entropy;
    private readonly GroundLootService _groundLoot;
    private readonly WorldCodexCoordinator _codex;
    private readonly Func<ItemRules> _itemRules;
    private readonly ushort _tickRate;
    private readonly IWorldClock _clock;
    private readonly ICharacterChanges _characters;
    private ulong _keeper;

    /// <summary>The most of one offer a request may take.</summary>
    private const int ExchangeLimit = 99;

    /// <summary>The switch value that hands the season back to the calendar.</summary>
    public const byte FollowsCalendar = byte.MaxValue;

    public SeasonService(
        PlayerRegistry players,
        WorldSimulation simulation,
        SettlementNpcSpawner spawner,
        Dictionary<ulong, NpcActorProfile> actors,
        bool hub,
        Func<GameEconomy?> economy,
        OutboundTickBuffer outbound,
        TimeProvider time,
        SeasonSwitch seasonSwitch,
        Lock gate,
        GameplayEntropy entropy,
        GroundLootService groundLoot,
        WorldCodexCoordinator codex,
        Func<ItemRules> itemRules,
        ushort tickRate,
        IWorldClock clock,
        ICharacterChanges characters)
    {
        _gate = gate;
        _entropy = entropy;
        _groundLoot = groundLoot;
        _codex = codex;
        _itemRules = itemRules;
        _tickRate = tickRate;
        _clock = clock;
        _characters = characters;
        _players = players;
        _simulation = simulation;
        _spawner = spawner;
        _actors = actors;
        _hub = hub;
        _economy = economy;
        _outbound = outbound;
        _time = time;
        _switch = seasonSwitch;
    }

    /// <summary>Gets the network id of the keeper standing in this world, or 0.</summary>
    internal ulong KeeperNetworkId => _keeper;

    public SeasonSwitch Switch => _switch;

    /// <summary>Gets the event running now, by the switch and then the calendar.</summary>
    public SeasonKind Current() => this.Current(out _);

    public SeasonKind Current(out long endsAtUnixSeconds)
    {
        endsAtUnixSeconds = 0L;
        if (_economy() is not { Seasons: { } calendar, Festivals: not null })
        {
            return SeasonKind.None;
        }

        if (_switch.Forced is { } forced)
        {
            return forced;
        }

        if (!calendar.TryGetActive(_time.GetUtcNow().ToUnixTimeSeconds(), out SeasonWindow window))
        {
            return SeasonKind.None;
        }

        endsAtUnixSeconds = window.EndUnix;
        return window.Season;
    }

    /// <summary>Brings the keeper and the players up to date. Run about once a second.</summary>
    public void UpdateLocked(ulong tick)
    {
        SeasonKind season = this.Current(out long endsAt);
        if (_hub)
        {
            this.KeepKeeper(season);
        }

        foreach (KeyValuePair<ulong, PlayerState> pair in _players)
        {
            // A client that does not know its world yet is told by ShowLocked.
            PlayerState state = pair.Value;
            if (state.ToldSeason >= 0 && state.ToldSeason != (int)season)
            {
                this.TellLocked(state, season, endsAt, tick);
            }
        }
    }

    /// <summary>The player's client knows the world: tells it what runs, once.</summary>
    public void ShowLocked(PlayerState state, ulong tick)
    {
        if (state.ToldSeason < 0)
        {
            SeasonKind season = this.Current(out long endsAt);
            this.TellLocked(state, season, endsAt, tick);
        }
    }

    private void TellLocked(PlayerState state, SeasonKind season, long endsAt, ulong tick)
    {
        // A player who has just entered a world where nothing runs still needs no packet.
        bool fresh = state.ToldSeason < 0;
        state.ToldSeason = (int)season;
        ulong connectionId = state.Session.ConnectionId;
        Guid character = state.SourceCharacter.Id;
        bool known = _switch.Told.TryGetValue(character, out (ulong ConnectionId, SeasonKind Season) told) &&
            told.ConnectionId == connectionId;
        if (!fresh || season != SeasonKind.None || (known && told.Season != SeasonKind.None))
        {
            _outbound.Pending.SeasonStatuses.Add(new OutboundSeasonStatus(connectionId, season, endsAt));
        }

        if (known && told.Season == season)
        {
            return;
        }

        _switch.Told[character] = (connectionId, season);
        if (season != SeasonKind.None)
        {
            this.Notice(connectionId, SystemNoticeKind.SeasonRunning, season, tick);
        }
        else if (known)
        {
            this.Notice(connectionId, SystemNoticeKind.SeasonEnded, told.Season, tick);
        }
    }

    private void Notice(ulong connectionId, SystemNoticeKind kind, SeasonKind season, ulong tick)
    {
        int offset = _outbound.Pending.Recipients.Count;
        _outbound.Pending.Recipients.Add(connectionId);
        _outbound.Pending.SystemNotices.Add(new OutboundSystemNotice(offset, 1, kind, s_args[(int)season], tick));
    }

    private void KeepKeeper(SeasonKind season)
    {
        if (season != SeasonKind.None)
        {
            if (_keeper == 0UL && _economy()?.Festivals is { } festivals)
            {
                _keeper = _spawner.TrySpawnFestivalKeeper(festivals.KeeperTileX, festivals.KeeperTileY);
            }
        }
        else if (_keeper != 0UL)
        {
            if (_simulation.TryGetEntityByNetworkId(_keeper, out Entity npc))
            {
                _simulation.DespawnEntity(npc);
            }

            _ = _actors.Remove(_keeper);
            _keeper = 0UL;
        }
    }

    /// <summary>Runs on the tick. A forced season applies to every world at its next second.</summary>
    public OpStatus TrySwitch(ushort season)
    {
        if (season != FollowsCalendar && season > (ushort)SeasonKind.Christmas)
        {
            return OpStatus.Invalid;
        }

        _switch.Force(season == FollowsCalendar ? null : (SeasonKind)season);
        return OpStatus.Ok;
    }

    /// <summary>
    /// Trades tokens for goods at the keeper (ADR-109 D3): everything is checked first and the bag changes all at once,
    /// so a refused request changes nothing. Runs on the tick.
    /// </summary>
    public OpStatus TryExchange(ulong connectionId, ulong keeperNetworkId, ushort itemId, ushort quantity)
    {
        lock (_gate)
        {
            if (!_players.TryGetByConnection(connectionId, out PlayerState? state) || state.IsDead)
            {
                return OpStatus.Forbidden;
            }

            if (quantity is 0 or > ExchangeLimit)
            {
                return OpStatus.Invalid;
            }

            SeasonKind season = this.Current();
            if (season == SeasonKind.None || _economy()?.Festivals?.Get(season) is not { } festival ||
                !festival.TryGetOffer(itemId, out FestivalOffer offer))
            {
                return OpStatus.NotFound;
            }

            if (keeperNetworkId != _keeper || keeperNetworkId == 0UL ||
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
                draft.TryAdd(new ItemSlot(offer.ItemId, quantity), _itemRules().Items) != 0)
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
            _characters.MarkDirty(state, inventoryChanged: true);
            return OpStatus.Ok;
        }
    }

    // ADR-109 D2: a same-level kill during an event may also drop that event's token, rolled from the secret key.
    public void TryDropTokenLocked(PlayerState attacker, int attackerStage, in NpcActorProfile meta, ulong monsterNetworkId, Vector2 position)
    {
        SeasonKind season = this.Current();
        if (season == SeasonKind.None || _economy() is not { Config: { } config, Seasons: { } calendar, Festivals: { } festivals } ||
            festivals.Get(season) is not { } festival || meta.Level + calendar.TokenLevelGap < attackerStage)
        {
            return;
        }

        DeterministicRandom random = _entropy.KeyAt(_clock.CurrentTick).CreateRandom(GameplayDomain.SeasonToken, _clock.CurrentTick, monsterNetworkId);
        if (random.NextFloat() >= calendar.TokenDropChance)
        {
            return;
        }

        LootClaim claim = LootClaim.FromRules(
            config.GroundLoot,
            attacker.SourceCharacter.Id,
            attacker.Session.PlayerNetworkId,
            _clock.CurrentTick,
            _tickRate);
        ItemSlot token = new(festival.TokenItemId, 1);
        _groundLoot.SpawnClaimed(position + new Vector2(10f, 8f), in token, in claim);
    }

    // ADR-109 D5: a town refuses every blow, but a firework is only for the eyes and the festival is held in one.
    public bool IsHoldingFireworkLocked(PlayerState state, byte hotbarSlot) =>
        hotbarSlot < 9 && hotbarSlot < state.Inventory.Capacity &&
        _itemRules().Items.TryGet(state.Inventory.GetSlot(hotbarSlot).ItemId, out ItemArchetype? held) && held.Firework > 0;
}
