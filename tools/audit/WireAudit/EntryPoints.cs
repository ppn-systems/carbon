// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Linq;
using Microsoft.CodeAnalysis;

namespace WireAudit;

/// <summary>The members production code reaches without a caller in the sources.</summary>
internal static class EntryPoints
{
    /// <summary>
    /// A packet handler, a <c>Main</c>, a constructor, or a member the framework calls because it overrides or
    /// implements a library member.
    /// </summary>
    public static bool Includes(ISymbol member) => member switch
    {
        IMethodSymbol { MethodKind: MethodKind.Constructor or MethodKind.StaticConstructor } => true,
        IMethodSymbol { Name: "Main" } => true,
        IMethodSymbol m when m.GetAttributes().Any(static a => a.AttributeClass?.Name == "PacketOpcodeAttribute") => true,
        IMethodSymbol { OverriddenMethod: { } o } when !o.Locations.Any(static l => l.IsInSource) => true,
        IPropertySymbol { OverriddenProperty: { } o } when !o.Locations.Any(static l => l.IsInSource) => true,
        INamedTypeSymbol or IFieldSymbol => true,
        _ => ImplementsLibraryMember(member),
    };

    private static bool ImplementsLibraryMember(ISymbol member)
    {
        INamedTypeSymbol? type = member.ContainingType;
        if (type is null)
        {
            return false;
        }

        foreach (INamedTypeSymbol iface in type.AllInterfaces.Where(static i => !i.Locations.Any(static l => l.IsInSource)))
        {
            foreach (ISymbol im in iface.GetMembers())
            {
                if (SymbolEqualityComparer.Default.Equals(type.FindImplementationForInterfaceMember(im), member))
                {
                    return true;
                }
            }
        }

        return false;
    }
}
