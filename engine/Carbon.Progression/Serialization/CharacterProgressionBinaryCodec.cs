// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Buffers.Binary;
using System.Collections.Generic;
using Carbon.Contracts.Entities;
using Carbon.Progression.Characters;

namespace Carbon.Progression.Serialization;

/// <summary>
/// Compact little-endian binary serializer for <see cref="CharacterProgressionState"/> payloads stored
/// in DB blobs and wire sync frames (ADR-080: FormatVersion 2 stores 32-bit attribute steps and timed skill training).
/// Uses explicit fixed-width framing compatible with Native AOT.
/// </summary>
public static class CharacterProgressionBinaryCodec
{
    private const byte FormatVersion = 2;
    private const int HeaderBytes = 23; // Version(1) + UnlockedSkillMask(8) + AttrCount(1) + SkillCount(2) + TrainingSkillId(2) + TrainingTargetRank(1) + TrainingFinishUtcMs(8)

    /// <summary>Serializes <paramref name="state"/> into a compact little-endian byte payload.</summary>
    public static byte[] Serialize(CharacterProgressionState state)
    {
        ArgumentNullException.ThrowIfNull(state);

        int attrCount = 0;
        for (int i = 0; i < CharacterProgressionState.MaxAttributeSlots; i++)
        {
            if (state.GetAttribute((PrimaryAttributeId)i) > 0U)
            {
                attrCount++;
            }
        }

        int skillCount = 0;
        foreach (KeyValuePair<ushort, byte> kvp in state.SkillRanks)
        {
            if (kvp.Value > 0)
            {
                skillCount++;
            }
        }

        int equippedCount = CharacterProgressionState.MaxEquippedSkillSlots;
        int totalBytes = HeaderBytes + (attrCount * 5) + (skillCount * 3) + 1 + (equippedCount * 2);
        byte[] buffer = new byte[totalBytes];
        Span<byte> span = buffer;

        span[0] = FormatVersion;
        BinaryPrimitives.WriteUInt64LittleEndian(span.Slice(1, 8), (ulong)state.UnlockedSkillMask);
        span[9] = (byte)attrCount;
        BinaryPrimitives.WriteUInt16LittleEndian(span.Slice(10, 2), (ushort)skillCount);
        BinaryPrimitives.WriteUInt16LittleEndian(span.Slice(12, 2), state.TrainingSkillId);
        span[14] = state.TrainingTargetRank;
        BinaryPrimitives.WriteInt64LittleEndian(span.Slice(15, 8), state.TrainingFinishUtcMs);

        int offset = HeaderBytes;
        for (int i = 0; i < CharacterProgressionState.MaxAttributeSlots; i++)
        {
            uint pts = state.GetAttribute((PrimaryAttributeId)i);
            if (pts == 0U)
            {
                continue;
            }

            span[offset] = (byte)i;
            BinaryPrimitives.WriteUInt32LittleEndian(span.Slice(offset + 1, 4), pts);
            offset += 5;
        }

        foreach (KeyValuePair<ushort, byte> kvp in state.SkillRanks)
        {
            if (kvp.Value == 0)
            {
                continue;
            }

            BinaryPrimitives.WriteUInt16LittleEndian(span.Slice(offset, 2), kvp.Key);
            span[offset + 2] = kvp.Value;
            offset += 3;
        }

        span[offset++] = (byte)equippedCount;
        for (int i = 0; i < equippedCount; i++)
        {
            BinaryPrimitives.WriteUInt16LittleEndian(span.Slice(offset, 2), state.GetEquippedSkill(i));
            offset += 2;
        }

        return buffer;
    }

    /// <summary>
    /// Returns the serialized payload of <paramref name="state"/>, reusing the array built for the previous call while
    /// <see cref="CharacterProgressionState.Revision"/> is unchanged.
    /// </summary>
    public static byte[] GetOrSerializeShared(CharacterProgressionState state)
    {
        ArgumentNullException.ThrowIfNull(state);

        byte[]? cached = state.CachedBlob;
        if (cached is not null && state.CachedBlobRevision == state.Revision)
        {
            return cached;
        }

        byte[] blob = Serialize(state);
        state.CachedBlob = blob;
        state.CachedBlobRevision = state.Revision;
        return blob;
    }

    /// <summary>
    /// Deserializes <paramref name="data"/> into <paramref name="target"/>.
    /// Empty spans clear <paramref name="target"/> and return <see langword="true"/>.
    /// </summary>
    public static bool TryDeserializeInto(ReadOnlySpan<byte> data, CharacterProgressionState target)
    {
        ArgumentNullException.ThrowIfNull(target);

        target.Clear();
        if (data.IsEmpty)
        {
            return true;
        }

        byte version = data[0];
        if (data.Length < HeaderBytes || version != FormatVersion)
        {
            return false;
        }

        ulong maskRaw = BinaryPrimitives.ReadUInt64LittleEndian(data.Slice(1, 8));
        int attrCount = data[9];
        int skillCount = BinaryPrimitives.ReadUInt16LittleEndian(data.Slice(10, 2));
        ushort trainSkill = BinaryPrimitives.ReadUInt16LittleEndian(data.Slice(12, 2));
        byte trainRank = data[14];
        long trainFinish = BinaryPrimitives.ReadInt64LittleEndian(data.Slice(15, 8));

        int expectedLength = HeaderBytes + (attrCount * 5) + (skillCount * 3);
        if (data.Length < expectedLength)
        {
            return false;
        }

        target.SetUnlockedSkillMask((CharacterSkillMask)maskRaw);
        target.SetTraining(trainSkill, trainRank, trainFinish);

        int offset = HeaderBytes;
        for (int i = 0; i < attrCount; i++)
        {
            PrimaryAttributeId attrId = (PrimaryAttributeId)data[offset];
            uint pts = BinaryPrimitives.ReadUInt32LittleEndian(data.Slice(offset + 1, 4));
            offset += 5;
            target.SetAttribute(attrId, pts);
        }

        for (int i = 0; i < skillCount; i++)
        {
            ushort skillId = BinaryPrimitives.ReadUInt16LittleEndian(data.Slice(offset, 2));
            byte rank = data[offset + 2];
            offset += 3;
            target.SetSkillRank(skillId, rank);
        }

        if (offset < data.Length)
        {
            int equippedCount = data[offset++];
            if (offset + (equippedCount * 2) > data.Length)
            {
                return false;
            }

            target.ClearEquippedSlotsDirect();
            for (int i = 0; i < equippedCount; i++)
            {
                ushort eqId = BinaryPrimitives.ReadUInt16LittleEndian(data.Slice(offset, 2));
                offset += 2;
                target.SetEquippedSlotDirect(i, eqId);
            }

            target.BumpRevision();
        }

        return true;
    }
}
