// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Concurrent;
using System.Collections.Generic;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace DeadCode;

/// <summary>Which symbols, parameters and method groups the bound sources use. Safe to record into in parallel.</summary>
internal sealed class SymbolUses
{
    private readonly ConcurrentDictionary<ISymbol, Origins> _symbols = new(SymbolKeyComparer.Instance);
    private readonly ConcurrentDictionary<IParameterSymbol, byte> _parameters = new(SymbolKeyComparer.Instance);
    private readonly ConcurrentDictionary<IMethodSymbol, byte> _methodGroups = new(SymbolKeyComparer.Instance);

    /// <summary>Records that <paramref name="node"/> names <paramref name="symbol"/>.</summary>
    public void Record(ISymbol? symbol, SyntaxNode node, Origin origin)
    {
        if (symbol is null)
        {
            return;
        }

        if (symbol is IParameterSymbol parameter)
        {
            // A primary-constructor parameter used in the body counts as used; so does the record property it becomes.
            _ = _parameters.TryAdd(parameter.OriginalDefinition, 0);
            return;
        }

        if (symbol is IMethodSymbol { ReducedFrom: { } reduced })
        {
            symbol = reduced;
        }

        symbol = symbol.OriginalDefinition;
        if (IsInsideDeclaration(symbol, node))
        {
            return;
        }

        foreach (ISymbol target in Expand(symbol))
        {
            this.Add(target, origin);
        }

        // A member access `X.Y` also uses the containing types of Y, but only from outside their own declarations:
        // a type whose members only call each other is still dead.
        for (INamedTypeSymbol? containing = symbol.ContainingType; containing is not null; containing = containing.ContainingType)
        {
            if (!IsInsideDeclaration(containing.OriginalDefinition, node))
            {
                this.Add(containing.OriginalDefinition, origin);
            }
        }

        if (symbol is IMethodSymbol { MethodKind: MethodKind.Ordinary } method && IsMethodGroupAt(node))
        {
            _ = _methodGroups.TryAdd(method, 0);
        }
    }

    /// <summary>Who uses <paramref name="symbol"/>: a member that implements an interface member is used when that one is.</summary>
    public Origins Of(ISymbol symbol)
    {
        Origins result = _symbols.TryGetValue(symbol, out Origins o) ? o : default;
        if (symbol.ContainingType is not { } type)
        {
            return result;
        }

        foreach (INamedTypeSymbol iface in type.AllInterfaces)
        {
            foreach (ISymbol member in iface.GetMembers())
            {
                ISymbol? impl = type.FindImplementationForInterfaceMember(member);
                if (impl is not null && SymbolKeyComparer.Instance.Equals(impl.OriginalDefinition, symbol) && _symbols.TryGetValue(member.OriginalDefinition, out Origins b))
                {
                    result = result.With(b);
                }
            }
        }

        return result;
    }

    public bool Uses(IParameterSymbol parameter) => _parameters.ContainsKey(parameter);

    /// <summary>A delegate target must keep its delegate's signature.</summary>
    public bool IsMethodGroup(IMethodSymbol method) => _methodGroups.ContainsKey(method);

    private void Add(ISymbol symbol, Origin origin) =>
        _ = _symbols.AddOrUpdate(symbol, _ => Origins.From(origin), (_, o) => o.With(origin));

    // `Foo` or `x.Foo` that is not the callee of an invocation is a method group.
    private static bool IsMethodGroupAt(SyntaxNode node)
    {
        if (node is not SimpleNameSyntax)
        {
            return false;
        }

        SyntaxNode expression = node.Parent is MemberAccessExpressionSyntax access && access.Name == node ? access : node;
        return expression.Parent is not InvocationExpressionSyntax invocation || invocation.Expression != expression;
    }

    private static IEnumerable<ISymbol> Expand(ISymbol symbol)
    {
        yield return symbol;
        switch (symbol)
        {
            case IMethodSymbol { PartialDefinitionPart: { } definition }:
                yield return definition;
                break;
            case IMethodSymbol { PartialImplementationPart: { } implementation }:
                yield return implementation;
                break;
            case IMethodSymbol { AssociatedSymbol: { } property }:
                yield return property;
                break;
            case IPropertySymbol { PartialDefinitionPart: { } p }:
                yield return p;
                break;
            case IPropertySymbol { PartialImplementationPart: { } p }:
                yield return p;
                break;
        }
    }

    private static bool IsInsideDeclaration(ISymbol symbol, SyntaxNode node)
    {
        foreach (SyntaxReference reference in symbol.DeclaringSyntaxReferences)
        {
            if (reference.SyntaxTree == node.SyntaxTree && reference.Span.Contains(node.Span))
            {
                return true;
            }
        }

        return false;
    }
}
