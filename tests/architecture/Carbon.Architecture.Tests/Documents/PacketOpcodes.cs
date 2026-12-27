// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Reflection;

namespace Carbon.Architecture.Tests.Documents;

/// <summary>The opcode of every packet of the contracts, by its class; the constant has the same name (ADR-191 D5).</summary>
internal static class PacketOpcodes
{
    public static IReadOnlyDictionary<string, ushort> Read()
    {
        Dictionary<string, ushort> opcodes = new(StringComparer.Ordinal);
        foreach ((ProductionProject _, Assembly assembly) in RepositoryLayout.AssembliesIn("contracts"))
        {
            foreach (Type type in RepositoryLayout.GetTypesSafe(assembly))
            {
                if (type.GetProperty("StaticOpCode", BindingFlags.Public | BindingFlags.Static) is { } property)
                {
                    opcodes[type.Name] = Convert.ToUInt16(property.GetValue(null), CultureInfo.InvariantCulture);
                }
            }
        }

        return opcodes;
    }
}
