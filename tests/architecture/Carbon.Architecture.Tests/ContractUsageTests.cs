// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using FluentAssertions;
using WireAudit;
using Xunit;

namespace Carbon.Architecture.Tests;

/// <summary>
/// Every field on the wire has a reader, and a list travels as one array of rows (ADR-191 D7), not as arrays that must
/// be kept in step.
/// </summary>
public sealed class ContractUsageTests
{
    /// <summary>Fields nobody reads that stay, each with why. Entry format: <c>Type.Field</c>.</summary>
    private static readonly Dictionary<string, string> s_unreadFields = new(StringComparer.Ordinal)
    {
        ["ResetAttributes.Reserved"] = "The request has nothing to say; the byte keeps the packet from being empty.",
    };

    /// <summary>S2C packets with more than one array of bare values, each with why.</summary>
    private static readonly Dictionary<string, string> s_columns = new(StringComparer.Ordinal)
    {
        ["EntityDeltaBatchEvent"] = "Columns: sent on the tick, and a test holds its size and allocation.",
        ["FetchMapChunkReply"] = "Columns: the bulk of a chunk, and a test holds its size.",
        ["AchievementsChangedEvent"] = "Not in step: counters by statistic, and the ids earned.",
        ["PlayerStatsChangedEvent"] = "Not in step: the progression payload and the skill bar.",
        ["SelectCharacterReply"] = "Not in step: the progression payload and the appearance options.",
    };

    [Fact]
    public void EveryWireField_IsReadByTheFarSide()
    {
        string[] unread = ContractUsage.UnreadFields(RepositoryLayout.Root);

        unread.Except(s_unreadFields.Keys).Should().BeEmpty(
            "a field of an S2C packet or row is read by client code and one of a C2S packet by server code; remove a field nobody reads");
        s_unreadFields.Keys.Except(unread).Should().BeEmpty("an entry whose field is read again, or gone, leaves the list");
    }

    [Fact]
    public void ServerPackets_WithArraysInStep_AreListedWithTheirReason()
    {
        string[] withColumns = [.. RepositoryLayout.Projects
            .Where(static p => p.Layer == "contracts")
            .SelectMany(static p => Assembly.Load(p.AssemblyName).GetTypes())
            .Where(static t => t.Namespace?.EndsWith(".S2C", StringComparison.Ordinal) == true)
            .Where(static t => t.GetProperties(BindingFlags.Public | BindingFlags.Instance).Count(IsBareArray) >= 2)
            .Select(static t => t.Name)];

        withColumns.Except(s_columns.Keys).Should().BeEmpty("arrays in step become one array of a row type (ADR-191 D7)");
        s_columns.Keys.Except(withColumns).Should().BeEmpty("an entry that no longer has two arrays leaves the list");
    }

    private static bool IsBareArray(PropertyInfo property)
    {
        Type type = property.PropertyType;
        Type? element = type.IsArray ? type.GetElementType()
            : type.IsGenericType && type.GetGenericTypeDefinition() == typeof(ReadOnlyMemory<>) ? type.GetGenericArguments()[0]
            : null;
        return element is not null && !element.Name.EndsWith("Wire", StringComparison.Ordinal) && property.GetSetMethod() is not null;
    }
}
