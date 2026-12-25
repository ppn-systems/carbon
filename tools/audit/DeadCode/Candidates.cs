// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;
using System.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace DeadCode;

/// <summary>Which types, members and parameters of the product projects are judged.</summary>
internal sealed class Candidates(SourcePaths paths)
{
    private readonly List<(ISymbol Symbol, string Project)> _symbols = [];
    private readonly List<IMethodSymbol> _methods = [];
    private readonly HashSet<ISymbol> _seen = new(SymbolKeyComparer.Instance);

    /// <summary>Gets the judged types and members, each with the project that declares it, as they were added.</summary>
    public IReadOnlyList<(ISymbol Symbol, string Project)> Symbols => _symbols;

    public void Add(AuditProject project)
    {
        foreach (INamedTypeSymbol type in TypesIn(project.Compilation.Assembly.GlobalNamespace))
        {
            if (!paths.IsDeclaredInSource(type) || !_seen.Add(type))
            {
                continue;
            }

            _symbols.Add((type, project.Name));
            foreach (ISymbol member in type.GetMembers())
            {
                if (member.IsImplicitlyDeclared || !paths.IsDeclaredInSource(member) || !_seen.Add(member))
                {
                    continue;
                }

                if (member is IMethodSymbol { MethodKind: MethodKind.Ordinary } method)
                {
                    _methods.Add(method);
                }

                if (IsCandidate(member))
                {
                    _symbols.Add((member, project.Name));
                }
            }
        }
    }

    /// <summary>The parameters whose method is free to drop them, ordered by where the method stands.</summary>
    public IEnumerable<(IMethodSymbol Method, IParameterSymbol Parameter)> Parameters(SymbolUses uses) =>
        _methods.OrderBy(paths.Locate, System.StringComparer.Ordinal)
            .Where(method => CanHaveUnusedParameters(method) && !uses.IsMethodGroup(method))
            .SelectMany(static method => method.Parameters
                .Where(static p => !p.IsDiscard && !p.Name.StartsWith('_'))
                .Select(p => (method, p)));

    private static bool IsCandidate(ISymbol member)
    {
        if (member.GetAttributes().Length > 0 || member.IsOverride || member.IsExtern)
        {
            return false;
        }

        if (member.ContainingType is { TypeKind: TypeKind.Enum })
        {
            return false; // enum values are written to disk and the wire by number, so a value nobody names still counts
        }

        return member switch
        {
            IMethodSymbol m => m.MethodKind is MethodKind.Ordinary && m.ExplicitInterfaceImplementations.IsEmpty && m.Name != "Main"
                && m.Name != "Dispose" && m.Name != "GetHashCode" && m.Name != "Equals" && m.Name != "ToString" && m.Name != "PrintMembers"
                && m.Name != "Deconstruct",
            IPropertySymbol p => p.ExplicitInterfaceImplementations.IsEmpty && !p.IsIndexer && p.Name != "EqualityContract",
            IFieldSymbol f => !f.IsImplicitlyDeclared,
            IEventSymbol e => e.ExplicitInterfaceImplementations.IsEmpty,
            _ => false,
        };
    }

    private static bool CanHaveUnusedParameters(IMethodSymbol method)
    {
        if (method.IsAbstract || method.IsVirtual || method.IsOverride || method.IsExtern || method.IsPartialDefinition
            || method.ContainingType.TypeKind == TypeKind.Interface || !method.ExplicitInterfaceImplementations.IsEmpty
            || method.GetAttributes().Length > 0 || method.Parameters.Length == 0)
        {
            return false;
        }

        // An implicit interface implementation keeps the interface's signature.
        foreach (INamedTypeSymbol iface in method.ContainingType.AllInterfaces)
        {
            foreach (ISymbol member in iface.GetMembers())
            {
                if (SymbolKeyComparer.Instance.Equals(method.ContainingType.FindImplementationForInterfaceMember(member), method))
                {
                    return false;
                }
            }
        }

        // A body is needed to judge; expression-bodied and block-bodied both count.
        return method.DeclaringSyntaxReferences.Any(r => r.GetSyntax() is MethodDeclarationSyntax { Body: not null } or MethodDeclarationSyntax { ExpressionBody: not null } or LocalFunctionStatementSyntax);
    }

    private static IEnumerable<INamedTypeSymbol> TypesIn(INamespaceSymbol ns) =>
        ns.GetMembers().SelectMany(static member => member switch
        {
            INamespaceSymbol child => TypesIn(child),
            INamedTypeSymbol type => WithNested(type),
            _ => [],
        });

    private static IEnumerable<INamedTypeSymbol> WithNested(INamedTypeSymbol type) =>
        type.GetTypeMembers().SelectMany(WithNested).Prepend(type);
}
