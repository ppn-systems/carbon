// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Contracts.Common.Characters;
using Carbon.Contracts.Entities.Growth;
using Carbon.Contracts.Entities.Skills;

namespace Carbon.Desktop.Abstractions.World.Ports;

/// <summary>What the local character has grown into, and the requests that change it: attributes, skills, training and resting.</summary>
public interface IHeroGrowth
{
    /// <summary>Gets the character's persisted archetype class.</summary>
    HeroArchetypeClass HeroClass { get; }

    /// <summary>Gets the local character's race ID from <c>races.json</c> (ADR-042 / ADR-048).</summary>
    ushort RaceId => 1;

    /// <summary>Gets the unlocked skill bitmask.</summary>
    CharacterSkillMask UnlockedSkillMask { get; }

    /// <summary>Gets the skill ID currently undergoing timed training at a Skill Master NPC, or <c>0</c>.</summary>
    ushort TrainingSkillId => 0;

    /// <summary>Gets the target rank of the active timed skill training, or <c>0</c>.</summary>
    byte TrainingTargetRank => 0;

    /// <summary>Gets the UTC finish timestamp in milliseconds of the active timed skill training, or <c>0</c>.</summary>
    long TrainingFinishUtcMs => 0L;

    /// <summary>Gets allocated upgrade steps for <paramref name="attribute"/>.</summary>
    uint GetAttributePoints(PrimaryAttributeId attribute);

    /// <summary>Gets learned mastery rank (<c>0</c>=locked, <c>1..MaxRank</c>=learned) for <paramref name="skillId"/>.</summary>
    byte GetSkillRank(ushort skillId);

    /// <summary>Copies the 9 active skill bar slot IDs into <paramref name="destination"/> (0 = empty).</summary>
    void CopyEquippedSkillSlots(System.Span<ushort> destination) => destination.Clear();

    /// <summary>Allocates potential points to an attribute (ADR-080).</summary>
    bool TryAllocateCharacterPoint(PointAllocationKind kind, ushort targetId, ushort amount = 1);

    /// <summary>Consumes one attribute-reset elixir from the backpack and refunds 100% of spent Potential (ADR-081).</summary>
    bool TryRespecAttributes();

    /// <summary>Starts, skips with Diamonds, or cancels timed skill training at a Skill Master NPC (ADR-080).</summary>
    bool TryStartSkillTraining(ulong npcNetworkId, ushort skillId);

    /// <summary>Asks to finish the running training for Diamonds (ADR-080).</summary>
    bool TrySkipSkillTraining(ulong npcNetworkId);

    /// <summary>Asks to cancel the running training (ADR-080).</summary>
    bool TryCancelSkillTraining(ulong npcNetworkId);

    /// <summary>Assigns or clears an active skill bar slot (<c>0..4</c>) (ADR-048).</summary>
    bool TryEquipSkillSlot(byte slotIndex, ushort skillId);

    /// <summary>
    /// Asks the server to rest (sleep in a nearby bed, otherwise sit) or, when already resting, to stand up (ADR-018).
    /// </summary>
    /// <returns><see langword="true"/> when the request was sent.</returns>
    bool TryToggleRest();
}
