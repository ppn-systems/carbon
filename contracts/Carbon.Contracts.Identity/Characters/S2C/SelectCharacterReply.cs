// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Contracts.Common;
using Carbon.Contracts.Common.Characters;
using Carbon.Contracts.Common.Worlds;
using Carbon.Contracts.Identity.Characters.C2S;
using Nalix.Abstractions.Networking.Packets;
using Nalix.Abstractions.Serialization;
using Nalix.Codec.DataFrames;

namespace Carbon.Contracts.Identity.Characters.S2C;

/// <summary>
/// Server reply to <see cref="SelectCharacter"/> carrying world bootstrap metadata and initial entity state.
/// </summary>
[Packet]
[GenerateFormatter]
[SerializePackable(SerializeLayout.Explicit)]
public sealed partial class SelectCharacterReply : PacketBase<SelectCharacterReply>, IPacketStaticOpcode
{
    /// <inheritdoc/>
    public static ushort StaticOpCode => IdentityOpCode.SelectCharacterReply;

    /// <summary>Operation outcome (<see cref="OpStatus.Ok"/> when spawned into world).</summary>
    [SerializeOrder(0)]
    public OpStatus Status { get; set; }

    /// <summary>Authoritative network entity identifier bound to the player avatar.</summary>
    [SerializeOrder(1)]
    public ulong PlayerNetworkId { get; set; }

    /// <summary>Deterministic world generation seed.</summary>
    [SerializeOrder(2)]
    public ulong WorldSeed { get; set; }

    /// <summary>Physical tile dimension in world units.</summary>
    [SerializeOrder(3)]
    public float TileSize { get; set; }

    /// <summary>Macro terrain noise frequency.</summary>
    [SerializeOrder(4)]
    public float Frequency { get; set; }

    /// <summary>Initial authoritative spawn world X position.</summary>
    [SerializeOrder(5)]
    public float PositionX { get; set; }

    /// <summary>Initial authoritative spawn world Y position.</summary>
    [SerializeOrder(6)]
    public float PositionY { get; set; }

    /// <summary>Current authoritative simulation tick.</summary>
    [SerializeOrder(7)]
    public ulong ServerTick { get; set; }

    /// <summary>Fixed simulation tick rate in Hertz.</summary>
    [SerializeOrder(8)]
    public ushort TickRate { get; set; }

    /// <summary>Persisted active hotbar slot (<c>0..8</c>).</summary>
    [SerializeOrder(9)]
    public byte SelectedHotbarSlot { get; set; }

    /// <summary>Total permanent combat Power (SM, ADR-080).</summary>
    [SerializeOrder(10)]
    public ulong Power { get; set; }

    /// <summary>Spendable Potential points (TN, ADR-080).</summary>
    [SerializeOrder(11)]
    public ulong Potential { get; set; }

    /// <summary>Current authoritative health points.</summary>
    [SerializeOrder(12)]
    public float CurrentHealth { get; set; } = 100f;

    /// <summary>Derived maximum health points.</summary>
    [SerializeOrder(13)]
    public float MaxHealth { get; set; } = 100f;

    /// <summary>Current authoritative mana points.</summary>
    [SerializeOrder(14)]
    public float CurrentMana { get; set; } = 80f;

    /// <summary>Derived maximum mana points.</summary>
    [SerializeOrder(15)]
    public float MaxMana { get; set; } = 80f;

    /// <summary>Current authoritative stamina points.</summary>
    [SerializeOrder(16)]
    public float CurrentStamina { get; set; } = 100f;

    /// <summary>Derived maximum stamina points.</summary>
    [SerializeOrder(17)]
    public float MaxStamina { get; set; } = 100f;

    /// <summary>Character starting archetype class (<see cref="HeroArchetypeClass"/>).</summary>
    [SerializeOrder(18)]
    public HeroArchetypeClass ClassId { get; set; }

    /// <summary>Persistent character lifecycle/unlock traits.</summary>
    [SerializeOrder(19)]
    public CharacterTraits Traits { get; set; }

    /// <summary>Bitmask of unlocked character skill IDs (<c>1..64</c>).</summary>
    [SerializeOrder(20)]
    public ulong UnlockedSkillMask { get; set; }

    /// <summary>Versioned binary character progression payload (attributes + skill ranks + training).</summary>
    [SerializeOrder(21)]
    public ReadOnlyMemory<byte> ProgressionBlob { get; set; }

    /// <summary>Race id of the entered character (<c>races.json</c>, ADR-042).</summary>
    [SerializeOrder(22)]
    public ushort RaceId { get; set; }

    /// <summary>Body type id within the race (ADR-042).</summary>
    [SerializeOrder(23)]
    public byte BodyType { get; set; }

    /// <summary>One choice index per appearance option of the race, in the race's option order (ADR-042).</summary>
    [SerializeOrder(24)]
    public byte[] AppearanceOptions { get; set; } = [];

    /// <summary>Active world zone identifier (e.g. <c>"skyhaven"</c>, <c>"overworld"</c>) (ADR-050).</summary>
    [SerializeOrder(25)]
    public string WorldId { get; set; } = "skyhaven";

    /// <summary>Ruleset kind of the entered world zone (ADR-050).</summary>
    [SerializeOrder(26)]
    public WorldKind WorldKind { get; set; } = WorldKind.TownHub;

    /// <summary>Terrain generator key for the entered world zone (<c>"skyhaven"</c> or <c>"procedural"</c>) (ADR-050).</summary>
    [SerializeOrder(27)]
    public string GeneratorKind { get; set; } = "skyhaven";

    /// <summary>
    /// Whose the hero's things are (ADR-204): the hero's own owner id, or the household's on the owner's account.
    /// </summary>
    [SerializeOrder(28)]
    public ulong OwnerId { get; set; }
}
