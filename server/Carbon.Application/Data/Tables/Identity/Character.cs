// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Nalix.Database.Abstractions.Attributes;

namespace Carbon.Application.Data.Tables.Identity;

[Table("characters")]
internal partial struct Character
{
    [Key]
    public Guid Id;

    [Index]
    [ForeignKey(typeof(Account), OnDelete = ReferentialAction.Cascade)]
    public Guid AccountId;

    public string Name;

    [Index(IsUnique = true)]
    public string NormalizedName;

    public ulong Power;
    public byte[] Appearance;
    public float PositionX;
    public float PositionY;
    public float CurrentHealth;
    public float MaxHealth;
    public byte SelectedHotbarSlot;
    public byte[] InventoryBlob;
    public long UpdatedAtMs;
    public ulong Potential;
    public float CurrentMana;
    public float MaxMana;
    public float CurrentStamina;
    public float MaxStamina;
    public byte ClassId;
    public ulong CharacterFlags;
    public byte[] ProgressionBlob;
    public long Gold;
    public long Diamonds;
    public ulong WalletSequence;
    public int DiamondPity;
    public float NeedsFood;
    public float NeedsMalnutrition;
    public float NeedsRest;
    public string StatusEffects;
    public string WorldId;
    public string ReturnWorldId;
    public float ReturnPositionX;
    public float ReturnPositionY;
    public bool HasReturnPosition;
    public long LastOnlineMs;
    public byte[] Pets;
    public int QuestsDone;
    public bool QuestAccepted;
    public long QuestProgress;
    public bool QuestHidden;
    public string QuestId;
    public byte QuestFirstEmber;
    public byte QuestConfession;
    public byte QuestEmbers;
    public byte QuestRootFire;
    public int ShrineDay;
    public string ShrineTiles;
    public string HomeWorld;
    public int HomeX;
    public int HomeY;
    public int LifeEndedDay;
}
