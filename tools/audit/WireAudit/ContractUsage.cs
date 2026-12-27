// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;

namespace WireAudit;

/// <summary>
/// The fields of the wire that nobody reads: a field of an S2C packet or row that no client code reads, and a field of a
/// C2S packet or row that no server code reads.
/// </summary>
public static class ContractUsage
{
    /// <summary>Audits the sources of <paramref name="root"/>; each entry is <c>Type.Field</c>, in order.</summary>
    /// <param name="root">Repository to read; its build output supplies the library types.</param>
    public static string[] UnreadFields(string root)
    {
        CSharpCompilation compilation = AuditCompilation.Create(root, SourceTree.Read(root, reverse: false));
        ContractDeclarations declarations = ContractDeclarations.Read(compilation);
        CallGraph graph = CallGraph.Build(compilation);
        UseCollector uses = new(declarations, graph);
        foreach (SyntaxTree tree in compilation.SyntaxTrees)
        {
            uses.Collect(compilation.GetSemanticModel(tree), tree);
        }

        List<string> unread = [];
        foreach (PacketInfo owner in declarations.Packets.Values)
        {
            HashSet<Side> readers = ReadersOf(owner, declarations);
            foreach (FieldUse field in owner.Fields)
            {
                if (!ReadByTheLibrary(field.Property) && !readers.All(field.Readers.Contains))
                {
                    unread.Add($"{owner.Type.Name}.{field.Property.Name}");
                }
            }
        }

        unread.Sort(StringComparer.Ordinal);
        return [.. unread];
    }

    // Who must read the type: the far side of its packet, and for a row the far sides of the packets that carry it.
    private static HashSet<Side> ReadersOf(PacketInfo type, ContractDeclarations declarations)
    {
        if (type.IsPacket)
        {
            return [type.Direction == "C2S" ? Side.Server : Side.Client];
        }

        HashSet<Side> readers = [];
        foreach (PacketInfo carrier in declarations.Packets.Values)
        {
            if (carrier.IsPacket && carrier.Fields.Any(f => Carries(f.Property.Type, type.Type)))
            {
                readers.UnionWith(ReadersOf(carrier, declarations));
            }
        }

        return readers;
    }

    private static bool Carries(ITypeSymbol field, INamedTypeSymbol row) => field switch
    {
        IArrayTypeSymbol array => Carries(array.ElementType, row),
        INamedTypeSymbol named => SymbolEqualityComparer.Default.Equals(named, row) || named.TypeArguments.Any(a => Carries(a, row)),
        _ => false,
    };

    // A stream's end markers are read by the transport library through its interfaces.
    private static bool ReadByTheLibrary(IPropertySymbol property) =>
        property.ContainingType.AllInterfaces
            .Where(static i => i.Locations.All(static l => !l.IsInSource))
            .SelectMany(static i => i.GetMembers())
            .Any(m => SymbolEqualityComparer.Default.Equals(property.ContainingType.FindImplementationForInterfaceMember(m), property));
}
