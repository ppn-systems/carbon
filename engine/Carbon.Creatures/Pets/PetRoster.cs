// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Buffers.Binary;
using System.Collections.Generic;

namespace Carbon.Creatures.Pets;

/// <summary>
/// The pets of one character, the chosen one, and how often each species has slipped away (ADR-104 D1, D2), with their
/// binary form in the character record.
/// </summary>
public sealed class PetRoster
{
    /// <summary>The most pets a character keeps.</summary>
    public const int Capacity = 6;

    /// <summary><see cref="ActiveSlot"/> when no pet is chosen.</summary>
    public const int NoSlot = -1;

    private const byte FormatVersion = 1;
    private const int PetBytes = 2 + 1 + 4 + 4 + 4 + 8;

    private readonly List<PetRecord> _pets = new(Capacity);
    private readonly Dictionary<ushort, byte> _misses = new();

    /// <summary>Gets how many pets are kept.</summary>
    public int Count => _pets.Count;

    /// <summary>Gets the pet of a slot.</summary>
    public PetRecord this[int slot] => _pets[slot];

    /// <summary>Gets the slot of the chosen pet, or <see cref="NoSlot"/>.</summary>
    public int ActiveSlot { get; private set; } = NoSlot;

    /// <summary>Gets the chosen pet, or <see langword="null"/>.</summary>
    public PetRecord? Active => this.ActiveSlot >= 0 ? _pets[this.ActiveSlot] : null;

    /// <summary>Gets whether there is nothing to save.</summary>
    public bool IsEmpty => _pets.Count == 0 && _misses.Count == 0;

    /// <summary>Gets how many treats of this species have failed since the last success.</summary>
    public int MissesOf(ushort species) => _misses.GetValueOrDefault(species);

    /// <summary>Records a failed treat.</summary>
    public void AddMiss(ushort species) => _misses[species] = (byte)Math.Min(byte.MaxValue, this.MissesOf(species) + 1);

    /// <summary>Adds a newly tamed pet and forgets the species' failures; false when the stable is full.</summary>
    public bool TryAdd(ushort species) => this.TryAdd(new PetRecord(species));

    /// <summary>Adds <paramref name="pet"/> and forgets its species' failures; false when the stable is full.</summary>
    public bool TryAdd(PetRecord pet)
    {
        ArgumentNullException.ThrowIfNull(pet);
        if (_pets.Count >= Capacity)
        {
            return false;
        }

        _pets.Add(pet);
        _ = _misses.Remove(pet.Species);
        return true;
    }

    /// <summary>Chooses a pet (<see cref="NoSlot"/> for none); false when the slot is empty.</summary>
    public bool TryChoose(int slot)
    {
        if (slot != NoSlot && (slot < 0 || slot >= _pets.Count))
        {
            return false;
        }

        this.ActiveSlot = slot;
        return true;
    }

    /// <summary>Brings back every knocked out pet whose wait is over, chosen or not (<see cref="PetRecord.TryRecover"/>).</summary>
    /// <returns>Whether any came back now.</returns>
    public bool TryRecoverDue(long nowMs)
    {
        bool recovered = false;
        for (int i = 0; i < _pets.Count; i++)
        {
            recovered |= _pets[i].TryRecover(nowMs);
        }

        return recovered;
    }

    /// <summary>Releases a pet; false when the slot is empty.</summary>
    public bool TryRelease(int slot)
    {
        if (slot < 0 || slot >= _pets.Count)
        {
            return false;
        }

        _pets.RemoveAt(slot);
        this.ActiveSlot = this.ActiveSlot == slot ? NoSlot : this.ActiveSlot > slot ? this.ActiveSlot - 1 : this.ActiveSlot;
        return true;
    }

    /// <summary>Writes the roster; <see langword="null"/> when there is nothing to save.</summary>
    public byte[]? Serialize()
    {
        if (this.IsEmpty)
        {
            return null;
        }

        byte[] blob = new byte[4 + (_pets.Count * PetBytes) + (_misses.Count * 3)];
        Span<byte> at = blob;
        at[0] = FormatVersion;
        at[1] = unchecked((byte)this.ActiveSlot);
        at[2] = (byte)_pets.Count;
        at = at[3..];
        foreach (PetRecord pet in _pets)
        {
            BinaryPrimitives.WriteUInt16LittleEndian(at, pet.Species);
            at[2] = pet.Level;
            BinaryPrimitives.WriteUInt32LittleEndian(at[3..], pet.Experience);
            BinaryPrimitives.WriteSingleLittleEndian(at[7..], pet.Fullness);
            BinaryPrimitives.WriteSingleLittleEndian(at[11..], pet.Health);
            BinaryPrimitives.WriteInt64LittleEndian(at[15..], pet.KnockedOutUntilMs);
            at = at[PetBytes..];
        }

        at[0] = (byte)_misses.Count;
        at = at[1..];
        foreach (KeyValuePair<ushort, byte> miss in _misses)
        {
            BinaryPrimitives.WriteUInt16LittleEndian(at, miss.Key);
            at[2] = miss.Value;
            at = at[3..];
        }

        return blob;
    }

    /// <summary>Reads a saved roster; an unreadable one is empty.</summary>
    public static PetRoster Deserialize(ReadOnlySpan<byte> blob)
    {
        PetRoster roster = new();
        if (blob.Length < 4 || blob[0] != FormatVersion || blob[2] > Capacity || blob.Length < 4 + (blob[2] * PetBytes))
        {
            return roster;
        }

        int active = unchecked((sbyte)blob[1]);
        int count = blob[2];
        ReadOnlySpan<byte> at = blob[3..];
        for (int i = 0; i < count; i++)
        {
            float fullness = BinaryPrimitives.ReadSingleLittleEndian(at[7..]);
            float health = BinaryPrimitives.ReadSingleLittleEndian(at[11..]);
            roster._pets.Add(new PetRecord(
                BinaryPrimitives.ReadUInt16LittleEndian(at),
                level: Math.Max((byte)1, at[2]),
                experience: BinaryPrimitives.ReadUInt32LittleEndian(at[3..]),
                fullness: float.IsFinite(fullness) ? Math.Clamp(fullness, 0f, PetRecord.MaxFullness) : 0f,
                health: float.IsFinite(health) ? Math.Clamp(health, 0f, 1f) : 1f,
                knockedOutUntilMs: BinaryPrimitives.ReadInt64LittleEndian(at[15..])));
            at = at[PetBytes..];
        }

        int misses = at[0];
        at = at[1..];
        for (int i = 0; i < misses && at.Length >= 3; i++, at = at[3..])
        {
            roster._misses[BinaryPrimitives.ReadUInt16LittleEndian(at)] = at[2];
        }

        roster.ActiveSlot = active >= 0 && active < count ? active : NoSlot;
        return roster;
    }
}
