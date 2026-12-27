// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Buffers.Binary;
using System.Collections.Generic;
using Carbon.Contracts.Entities.Growth;
using Carbon.Contracts.Entities.Skills;
using Carbon.Progression.Characters;
using FluentAssertions;
using Xunit;
using Carbon.Progression.Serialization;

namespace Carbon.Progression.Tests;

public sealed class CharacterProgressionCodecCacheTests
{
    [Fact]
    public void Serialize_WithAttributesAndSkills_MatchesTheDocumentedLayout()
    {
        CharacterProgressionState state = Sample();

        byte[] blob = CharacterProgressionBinaryCodec.Serialize(state);

        blob.Should().Equal(ExpectedLayout(state), "the list-free rewrite must write the same bytes as before");
    }

    [Fact]
    public void Serialize_RoundTrip_RestoresEveryValue()
    {
        CharacterProgressionState state = Sample();
        CharacterProgressionState copy = new();

        CharacterProgressionBinaryCodec.TryDeserializeInto(CharacterProgressionBinaryCodec.Serialize(state), copy).Should().BeTrue();

        copy.GetAttribute(PrimaryAttributeId.MaxHealth).Should().Be(5U);
        copy.GetAttribute(PrimaryAttributeId.MaxMana).Should().Be(2U);
        copy.GetSkillRank(3).Should().Be(2);
        copy.GetSkillRank(7).Should().Be(1);
        copy.UnlockedSkillMask.Should().Be(state.UnlockedSkillMask);
    }

    [Fact]
    public void GetOrSerializeShared_StateUnchanged_ReturnsTheSameArray()
    {
        CharacterProgressionState state = Sample();

        byte[] first = CharacterProgressionBinaryCodec.GetOrSerializeShared(state);
        byte[] second = CharacterProgressionBinaryCodec.GetOrSerializeShared(state);

        second.Should().BeSameAs(first, "an unchanged state must not be re-serialized");
        first.Should().Equal(CharacterProgressionBinaryCodec.Serialize(state));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(4)]
    [InlineData(5)]
    public void GetOrSerializeShared_AfterAnyMutation_ReturnsFreshBytes(int mutation)
    {
        CharacterProgressionState state = Sample();
        byte[] before = CharacterProgressionBinaryCodec.GetOrSerializeShared(state);

        switch (mutation)
        {
            case 0: state.SetAttribute(PrimaryAttributeId.Defense, 9); break;
            case 1: state.AddAttribute(PrimaryAttributeId.MaxHealth, 1); break;
            case 2: state.SetSkillRank(3, 3); break;
            case 3: state.SetUnlockedSkillMask(CharacterSkillMask.None); break;
            case 4: state.Clear(); break;
            default: new CharacterProgressionState().CopyTo(state); break;
        }

        byte[] after = CharacterProgressionBinaryCodec.GetOrSerializeShared(state);

        after.Should().NotBeSameAs(before);
        after.Should().Equal(CharacterProgressionBinaryCodec.Serialize(state), "the cache must follow every mutation");
    }

    private static CharacterProgressionState Sample()
    {
        CharacterProgressionState state = new();
        state.SetAttribute(PrimaryAttributeId.MaxHealth, 5);
        state.SetAttribute(PrimaryAttributeId.MaxMana, 2);
        state.SetSkillRank(3, 2);
        state.SetSkillRank(7, 1);
        return state;
    }

    /// <summary>The layout the codec writes: header (23 bytes), then 5-byte uint attributes, then 3-byte skills, then equipped slots.</summary>
    private static byte[] ExpectedLayout(CharacterProgressionState state)
    {
        List<(PrimaryAttributeId Id, uint Points)> attributes = [];
        state.CopyNonZeroAttributes(attributes);
        List<(ushort SkillId, byte Rank)> skills = [];
        state.CopyLearnedSkills(skills);

        byte[] expected = new byte[23 + (attributes.Count * 5) + (skills.Count * 3) + 1 + (CharacterProgressionState.MaxEquippedSkillSlots * 2)];
        Span<byte> span = expected;
        span[0] = 2;
        BinaryPrimitives.WriteUInt64LittleEndian(span.Slice(1, 8), (ulong)state.UnlockedSkillMask);
        span[9] = (byte)attributes.Count;
        BinaryPrimitives.WriteUInt16LittleEndian(span.Slice(10, 2), (ushort)skills.Count);
        BinaryPrimitives.WriteUInt16LittleEndian(span.Slice(12, 2), state.TrainingSkillId);
        span[14] = state.TrainingTargetRank;
        BinaryPrimitives.WriteInt64LittleEndian(span.Slice(15, 8), state.TrainingFinishUtcMs);
        int offset = 23;
        foreach ((PrimaryAttributeId id, uint points) in attributes)
        {
            span[offset] = (byte)id;
            BinaryPrimitives.WriteUInt32LittleEndian(span.Slice(offset + 1, 4), points);
            offset += 5;
        }

        foreach ((ushort skillId, byte rank) in skills)
        {
            BinaryPrimitives.WriteUInt16LittleEndian(span.Slice(offset, 2), skillId);
            span[offset + 2] = rank;
            offset += 3;
        }

        span[offset++] = CharacterProgressionState.MaxEquippedSkillSlots;
        Span<ushort> equipped = stackalloc ushort[CharacterProgressionState.MaxEquippedSkillSlots];
        state.CopyEquippedSkills(equipped);
        for (int i = 0; i < equipped.Length; i++)
        {
            BinaryPrimitives.WriteUInt16LittleEndian(span.Slice(offset, 2), equipped[i]);
            offset += 2;
        }

        return expected;
    }
}
