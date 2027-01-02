// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Buffers.Binary;
using System.Collections.Immutable;
using Carbon.Contracts.Adventures.Bounties;
using Carbon.Economy.Bounties;
using Carbon.Primitives.Random;

namespace Carbon.Application.Bounties;

/// <summary>
/// Server-authoritative daily bounty board service (ADR-077).
/// Generates the deterministic daily contracts of a character with <see cref="IGameplayEntropy"/>; the board's rules live
/// in <see cref="BountyDay"/>.
/// </summary>
public sealed class BountyService : IBountyDealer
{
    private readonly IGameplayEntropy _entropy;
    private readonly GameplayKey _rollKey;
    private volatile BountyBoardPolicy _policy;

    /// <summary>Initializes a new instance of the <see cref="BountyService"/> class.</summary>
    /// <param name="entropy">Server-secret gameplay entropy source (ADR-026), whose boot salt stamps new boards.</param>
    /// <param name="rollKey">
    /// The key the contracts are rolled with. It must be the same in every run, unlike <see cref="IGameplayEntropy.KeyAt"/>:
    /// an accepted contract outlives a restart (<c>GameplayEntropy.BountyKey</c>).
    /// </param>
    /// <param name="policy">Optional catalog-driven target and reward ID policy.</param>
    public BountyService(IGameplayEntropy entropy, GameplayKey rollKey, BountyBoardPolicy? policy = null)
    {
        _entropy = entropy ?? throw new ArgumentNullException(nameof(entropy));
        _policy = policy ?? BountyBoardPolicy.Default;
        _rollKey = rollKey.IsZero ? throw new ArgumentException("The bounty roll key must not be all zero.", nameof(rollKey)) : rollKey;
    }

    /// <summary>Replaces the active bounty board policy (for example on config hot-reload).</summary>
    public void UpdatePolicy(BountyBoardPolicy policy) =>
        _policy = policy ?? throw new ArgumentNullException(nameof(policy));

    /// <summary>
    /// The contract of <paramref name="slot"/> as it was accepted: <paramref name="rolled"/> with the target and count its
    /// hunter took on, whatever the pools offer now.
    /// </summary>
    public BountyContractTemplate AsAccepted(int slot, BountyContractTemplate rolled, ushort targetId, ushort requiredCount) =>
        rolled with
        {
            ObjectiveKind = _policy.ObjectiveFor(BountyTierCatalog.ForSlot(slot).ObjectiveKind, targetId),
            TargetId = targetId,
            RequiredCount = requiredCount,
        };

    /// <summary>
    /// The stamp of a board of <paramref name="dayNumber"/> that is new in this run, never zero. Day numbers start again
    /// with each run, and the boot salt in it keeps one run from offering what the last one did.
    /// </summary>
    public ushort StampFor(int dayNumber) =>
        (ushort)((_entropy.KeyAt(0UL).Hash(GameplayDomain.Bounty, (ulong)Math.Max(0, dayNumber)) % ushort.MaxValue) + 1UL);

    /// <summary>
    /// Deterministically fills the 8 tiered bounty contracts for (<paramref name="characterId"/>, <paramref name="dayNumber"/>,
    /// <paramref name="turnNumber"/>, <paramref name="stamp"/>) into <paramref name="destination"/> with zero heap allocations.
    /// </summary>
    public void FillCharacterContracts(Guid characterId, int dayNumber, int turnNumber, ushort stamp, Span<BountyContractTemplate> destination)
    {
        if (destination.Length < BountyDay.SlotCount)
        {
            throw new ArgumentException($"Destination must hold at least {BountyDay.SlotCount} contracts.", nameof(destination));
        }

        ulong charLo = 0UL;
        ulong charHi = 0UL;
        if (characterId != Guid.Empty)
        {
            Span<byte> guidBytes = stackalloc byte[16];
            _ = characterId.TryWriteBytes(guidBytes);
            charLo = BinaryPrimitives.ReadUInt64LittleEndian(guidBytes);
            charHi = BinaryPrimitives.ReadUInt64LittleEndian(guidBytes[8..]);
        }

        ulong dayKey = dayNumber < 0 ? 0UL : (ulong)dayNumber;
        ulong turnKey = (ulong)Math.Max(1, turnNumber) * 0x9E3779B97F4A7C15UL;
        ulong turnAndCharacter = charLo ^ (charHi << 1) ^ turnKey;
        ulong characterKey = dayKey ^ charHi ^ (charLo >> 17) ^ (turnKey >> 11);
        DeterministicRandom rng = _rollKey.CreateRandom(GameplayDomain.Bounty, turnAndCharacter, characterKey, stamp);
        BountyBoardPolicy policy = _policy;

        for (int slot = 0; slot < BountyDay.SlotCount; slot++)
        {
            BountyTierSpec spec = BountyTierCatalog.ForSlot(slot);
            ImmutableArray<ushort> pool = policy.GetTargetsForTier(spec.Tier);
            ushort targetId = pool[rng.NextInt(0, pool.Length)];
            ushort reqCount = (ushort)rng.NextInt(spec.MinCount, spec.MaxCount + 1);

            // ADR-224: the gold is sure and each of the rest is rolled for itself. Every draw is made for every slot, so that
            // one outcome never moves another.
            int gold = rng.NextInt(spec.MinGold, spec.MaxGold + 1);
            bool diamonds = rng.NextInt(0, 100) < spec.DiamondChancePercent;
            int diamondCount = rng.NextInt(spec.MinDiamonds, spec.MaxDiamonds + 1);
            bool ticket = rng.NextInt(0, 100) < spec.TicketChancePercent;
            ushort ticketCount = (ushort)rng.NextInt(spec.MinTickets, spec.MaxTickets + 1);
            bool lesson = rng.NextInt(0, 100) < spec.TrainingChancePercent;
            int lessonMinutes = rng.NextInt(spec.MinTrainingMinutes, spec.MaxTrainingMinutes + 1);

            destination[slot] = new BountyContractTemplate(
                policy.ObjectiveFor(spec.ObjectiveKind, targetId),
                targetId,
                reqCount,
                gold,
                ticket ? policy.LuckyTicketItemId : (ushort)0,
                ticket ? ticketCount : (ushort)0,
                diamonds ? diamondCount : 0,
                lesson ? lessonMinutes : 0);
        }
    }

    /// <summary>Generates the 8 tiered bounty contracts for (<paramref name="characterId"/>, <paramref name="dayNumber"/>, <paramref name="turnNumber"/>).</summary>
    internal BountyContractTemplate[] GetCharacterContracts(Guid characterId, int dayNumber, int turnNumber = 1)
    {
        BountyContractTemplate[] templates = new BountyContractTemplate[BountyDay.SlotCount];
        this.FillCharacterContracts(characterId, dayNumber, turnNumber, this.StampFor(dayNumber), templates);
        return templates;
    }
}
