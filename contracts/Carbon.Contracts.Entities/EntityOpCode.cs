// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Contracts.Entities;

/// <summary>
/// Opcodes of the entity module, band <c>0x4000-0x4FFF</c> (ADR-191 D2): a request is even, the packet that answers only it is the
/// request + 1, and everything else the server sends starts at the band + <c>0x800</c>.
/// </summary>
public static class EntityOpCode
{
    // ── Movement ────────────────────────────────────────────────────────────────
    // Where a player wants to go.

    /// <summary>Client movement input command for one tick.</summary>
    public const ushort MoveCharacter = 0x4000;

    /// <summary>Client request to toggle Creative Mode flight / no-clip locomotion (ADR-078).</summary>
    public const ushort SetCreativeFlight = 0x4002;

    // ── Presence ────────────────────────────────────────────────────────────────
    // The entities a player sees: coming, moving, acting and leaving.

    /// <summary>Client request to pick up a nearby ground loot entity.</summary>
    public const ushort PickUpLoot = 0x4020;

    /// <summary>Notifies a client that an entity entered its Area of Interest.</summary>
    public const ushort EntityEnteredViewEvent = 0x4820;

    /// <summary>Notifies a client that an entity left its Area of Interest or despawned.</summary>
    public const ushort EntityLeftViewEvent = 0x4821;

    /// <summary>Batched AoI entity state deltas plus local player authoritative position.</summary>
    public const ushort EntityDeltaBatchEvent = 0x4822;

    /// <summary>Broadcasts visible armor, active weapon, enhancement sheen, and level changes to observers.</summary>
    public const ushort EntityEquipmentChangedEvent = 0x4823;

    /// <summary>What another player does with their hands (ADR-135).</summary>
    public const ushort PlayerActedEvent = 0x4824;

    // ── Attacks ─────────────────────────────────────────────────────────────────
    // Attacks and the hits they land.

    /// <summary>Client attack or ability activation request.</summary>
    public const ushort PerformAttack = 0x4040;

    /// <summary>Authoritative combat hit broadcast to observers in range.</summary>
    public const ushort CombatHitEvent = 0x4840;

    /// <summary>Broadcasts the start of a server-authoritative monster attack phase (telegraph, release, impact) to observers.</summary>
    public const ushort EntityAttackPhaseEvent = 0x4841;

    /// <summary>A charge was set down and burns (ADR-228 D10).</summary>
    public const ushort ChargeLitEvent = 0x4842;

    // ── Skills ──────────────────────────────────────────────────────────────────
    // The equipped skills and their casts.

    /// <summary>Client request to assign or clear an active skill bar slot (ADR-048).</summary>
    public const ushort EquipSkill = 0x4060;

    /// <summary>Broadcasts active skill cast visuals to nearby observers.</summary>
    public const ushort SkillCastEvent = 0x4860;

    // ── Vitals ──────────────────────────────────────────────────────────────────
    // Stats, stamina, breath, status effects, rest and wallet.

    /// <summary>Client request to sit/sleep (rest) or stand up (ADR-018).</summary>
    public const ushort SetResting = 0x4080;

    /// <summary>Unilateral push synchronizing local player level, XP, HP, MP, stamina, defense, and skill cooldowns.</summary>
    public const ushort PlayerStatsChangedEvent = 0x4880;

    /// <summary>Unilateral push of the local player's server-authoritative gold and diamond balances (ADR-012).</summary>
    public const ushort WalletChangedEvent = 0x4881;

    /// <summary>Unilateral push of the local player's active status effects (ADR-029).</summary>
    public const ushort StatusEffectsChangedEvent = 0x4882;

    /// <summary>Unilateral push of the local player's swim state and oxygen pool (ADR-032).</summary>
    public const ushort PlayerOxygenChangedEvent = 0x4883;

    /// <summary>Unilateral push of the local player's stamina exhaustion and refusal count (ADR-033).</summary>
    public const ushort StaminaChangedEvent = 0x4884;

    /// <summary>How a player rests and in which bed, told to everyone who sees them (ADR-206).</summary>
    public const ushort RestChangedEvent = 0x4885;

    /// <summary>The count of the local player's soak in a hot spring (ADR-213).</summary>
    public const ushort SoakChangedEvent = 0x4886;

    // ── Growth ──────────────────────────────────────────────────────────────────
    // Points, respec and skill training.

    /// <summary>Client request to spend an unspent attribute or skill mastery point.</summary>
    public const ushort AllocatePoint = 0x40A0;

    // 0x40A2 was SkillTrainingRequest; retired (ADR-191 D8).

    /// <summary>Client request to consume one attribute-reset elixir from the backpack and refund 100% of spent Potential (ADR-081).</summary>
    public const ushort ResetAttributes = 0x40A4;

    /// <summary>Client request to start timed skill training at a Skill Master NPC (ADR-080).</summary>
    public const ushort StartSkillTraining = 0x40A6;

    /// <summary>Client request to finish the running skill training by spending Diamonds (ADR-080).</summary>
    public const ushort SkipSkillTraining = 0x40AA;

    /// <summary>Client request to cancel the running skill training (ADR-080).</summary>
    public const ushort CancelSkillTraining = 0x40AC;

    // ── Death ───────────────────────────────────────────────────────────────────
    // Dying and coming back.

    /// <summary>Client request from a dead player to respawn (ADR-031).</summary>
    public const ushort RespawnCharacter = 0x40C0;

    /// <summary>Server push notifying the local player of death and its cause (ADR-031).</summary>
    public const ushort PlayerDiedEvent = 0x48C0;

    // ── Duels ───────────────────────────────────────────────────────────────────
    // Duels by consent.

    // 0x40E0 was DuelCommand; retired (ADR-191 D8).

    /// <summary>Challenges a player to a duel (ADR-084).</summary>
    public const ushort InviteToDuel = 0x40E2;

    /// <summary>Accepts a waiting invitation (ADR-084).</summary>
    public const ushort AcceptDuel = 0x40E4;

    /// <summary>Declines a waiting invitation (ADR-084).</summary>
    public const ushort DeclineDuel = 0x40E6;

    /// <summary>Gives up the running duel, or withdraws the own invitation (ADR-084).</summary>
    public const ushort ForfeitDuel = 0x40E8;

    /// <summary>Tells a player where their duel stands (ADR-084).</summary>
    public const ushort DuelChangedEvent = 0x48E0;

    // ── Pets ────────────────────────────────────────────────────────────────────
    // The pet that follows a player.

    // 0x4100 was PetCommand; retired (ADR-191 D8).

    /// <summary>Makes the pet of a stable slot follow (ADR-104).</summary>
    public const ushort SummonPet = 0x4102;

    /// <summary>Puts the following pet away (ADR-104).</summary>
    public const ushort DismissPet = 0x4104;

    /// <summary>Feeds the pet of a stable slot one food item (ADR-104).</summary>
    public const ushort FeedPet = 0x4106;

    /// <summary>Releases the pet of a stable slot for good (ADR-104).</summary>
    public const ushort ReleasePet = 0x4108;

    /// <summary>The local player's stable and chosen pet (ADR-104).</summary>
    public const ushort PetsChangedEvent = 0x4900;
}
