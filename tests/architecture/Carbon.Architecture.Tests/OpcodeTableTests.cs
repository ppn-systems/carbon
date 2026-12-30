// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using Carbon.Handlers.World.Player;
using FluentAssertions;
using Xunit;

namespace Carbon.Architecture.Tests;

/// <summary>
/// What guards each client opcode: permission, rate limit, timeout and encryption. A handler may move to another class,
/// but its line here stays; a new opcode or a changed guard is a change of this table that the review reads.
/// </summary>
public sealed class OpcodeTableTests
{
    private const string Table = "tests/architecture/Carbon.Architecture.Tests/OpcodeTable.txt";

    private static readonly string[] s_guards =
        ["PacketPermissionAttribute", "PacketRateLimitAttribute", "PacketTimeoutAttribute", "PacketEncryptionAttribute"];

    [Fact]
    public void ClientOpcodes_ShouldKeepTheirPermissionRateLimitTimeoutAndEncryption()
    {
        string[] found =
        [
            .. typeof(TravelHandlers).Assembly.GetTypes()
                .SelectMany(static t => t.GetMethods(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static | BindingFlags.Instance | BindingFlags.DeclaredOnly))
                .Select(static m => Row(m.GetCustomAttributesData()))
                .OfType<string>()
                .Order(StringComparer.Ordinal),
        ];
        string[] expected =
        [
            .. File.ReadAllLines(Path.Combine(RepositoryLayout.Root, Table))
                .Where(static line => line.Length > 0 && line[0] != '#'),
        ];

        found.Should().Equal(expected, "the table is what guards the wire; change a line of {0} only together with the guard", Table);
    }

    private static string? Row(IList<CustomAttributeData> attributes)
    {
        CustomAttributeData? opcode = attributes.FirstOrDefault(static a => a.AttributeType.Name == "PacketOpcodeAttribute");
        if (opcode is null)
        {
            return null;
        }

        string number = Convert.ToUInt16(opcode.ConstructorArguments[0].Value, CultureInfo.InvariantCulture).ToString("X4", CultureInfo.InvariantCulture);
        IEnumerable<string> guards = s_guards.Select(name => attributes.FirstOrDefault(a => a.AttributeType.Name == name) is { } held
            ? Text(name, held)
            : "-");
        return $"0x{number} {string.Join(' ', guards)}";
    }

    private static string Text(string name, CustomAttributeData attribute)
    {
        IEnumerable<string> values = attribute.ConstructorArguments
            .Select(static argument => Value(argument))
            .Concat(attribute.NamedArguments.Select(static named => $"{named.MemberName}={Value(named.TypedValue)}"));
        return $"{name["Packet".Length..^"Attribute".Length]}({string.Join(',', values)})";
    }

    private static string Value(CustomAttributeTypedArgument argument) =>
        argument.ArgumentType.IsEnum
            ? Enum.ToObject(argument.ArgumentType, argument.Value!).ToString()!
            : Convert.ToString(argument.Value, CultureInfo.InvariantCulture)!;
}
