// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;
using System.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace WireAudit;

/// <summary>Who calls whom in the sources, and from that which sides and whether an entry point reaches it.</summary>
internal sealed class CallGraph
{
    private readonly Dictionary<ISymbol, HashSet<ISymbol>> _callers = new(SymbolEqualityComparer.Default);
    private Dictionary<ISymbol, HashSet<Side>> _sides = [];
    private Dictionary<ISymbol, HashSet<bool>> _reached = [];

    private CallGraph()
    {
    }

    public static CallGraph Build(CSharpCompilation compilation)
    {
        CallGraph graph = new();
        foreach (SyntaxTree tree in compilation.SyntaxTrees)
        {
            graph.CollectCallers(compilation.GetSemanticModel(tree), tree);
        }

        graph.SpreadOverCallers();
        return graph;
    }

    /// <summary>The sides whose code reaches <paramref name="member"/>, following callers through shared code.</summary>
    public HashSet<Side> SidesOf(ISymbol member)
    {
        Side own = SidePaths.Of(member);
        if (own != Side.Shared)
        {
            return [own];
        }

        if (_sides.TryGetValue(member, out HashSet<Side>? sides))
        {
            return sides;
        }

        // A field nothing is called from is not in the graph, yet its type may be.
        return member is IFieldSymbol ? this.SidesOf(member.ContainingType) : [];
    }

    /// <summary>
    /// Whether production code can reach <paramref name="member"/>: it is an entry point, or a member that is
    /// reached references it.
    /// </summary>
    public bool IsReachable(ISymbol member) => EntryPoints.Includes(member) || _reached.ContainsKey(member);

    private void CollectCallers(SemanticModel model, SyntaxTree tree)
    {
        foreach (SyntaxNode node in tree.GetRoot().DescendantNodes())
        {
            if (node is not (SimpleNameSyntax or BaseObjectCreationExpressionSyntax))
            {
                continue;
            }

            ISymbol? callee = model.GetSymbolInfo(node).Symbol ?? model.GetSymbolInfo(node).CandidateSymbols.FirstOrDefault();
            if (callee is not (IMethodSymbol or IPropertySymbol) || callee.Locations.All(static l => !l.IsInSource))
            {
                continue;
            }

            ISymbol? caller = EnclosingMember.Of(model, node);
            if (caller is null)
            {
                continue;
            }

            this.AddCaller(callee.OriginalDefinition, caller);
        }

        // A call through an interface or base member reaches every implementation.
        foreach (TypeDeclarationSyntax decl in tree.GetRoot().DescendantNodes().OfType<TypeDeclarationSyntax>())
        {
            if (model.GetDeclaredSymbol(decl) is not INamedTypeSymbol type)
            {
                continue;
            }

            foreach (ISymbol member in type.GetMembers())
            {
                foreach (INamedTypeSymbol iface in type.AllInterfaces)
                {
                    foreach (ISymbol im in iface.GetMembers())
                    {
                        if (SymbolEqualityComparer.Default.Equals(type.FindImplementationForInterfaceMember(im), member))
                        {
                            this.AddCaller(member, im.OriginalDefinition);
                        }
                    }
                }

                ISymbol? overridden = member switch
                {
                    IMethodSymbol m => m.OverriddenMethod,
                    IPropertySymbol p => p.OverriddenProperty,
                    _ => null,
                };
                if (overridden is not null)
                {
                    this.AddCaller(member, overridden.OriginalDefinition);
                }
            }
        }
    }

    private void AddCaller(ISymbol callee, ISymbol caller)
    {
        if (!_callers.TryGetValue(callee, out HashSet<ISymbol>? set))
        {
            set = new HashSet<ISymbol>(SymbolEqualityComparer.Default);
            _callers[callee] = set;
        }

        set.Add(caller);
    }

    /// <summary>
    /// Computes, forward from where each answer starts, which sides reach every member and which members an
    /// entry point reaches. Members that call each other get the same answer whatever order they were read in.
    /// </summary>
    private void SpreadOverCallers()
    {
        Dictionary<ISymbol, List<ISymbol>> callees = new(SymbolEqualityComparer.Default);
        HashSet<ISymbol> members = new(SymbolEqualityComparer.Default);
        void Edge(ISymbol from, ISymbol to)
        {
            if (!callees.TryGetValue(from, out List<ISymbol>? list))
            {
                list = [];
                callees[from] = list;
            }

            list.Add(to);
            members.Add(from);
            members.Add(to);
        }

        foreach ((ISymbol callee, HashSet<ISymbol> callers) in _callers)
        {
            foreach (ISymbol caller in callers)
            {
                Edge(caller, callee);
            }
        }

        IEnumerable<ISymbol> Callees(ISymbol member) => callees.TryGetValue(member, out List<ISymbol>? list) ? list : [];

        _reached = Spread.Run(members.Where(EntryPoints.Includes).Select(static m => (m, true)), Callees, SymbolEqualityComparer.Default);

        // Field initializers and type-level code run for whoever reaches the type.
        foreach (IFieldSymbol field in members.OfType<IFieldSymbol>().ToList())
        {
            Edge(field.ContainingType, field);
        }

        // A member of a side belongs to that side only; shared code belongs to every side that calls it.
        _sides = Spread.Run(
            members.Where(static m => SidePaths.Of(m) != Side.Shared).Select(static m => (m, SidePaths.Of(m))),
            member => Callees(member).Where(static c => SidePaths.Of(c) == Side.Shared),
            SymbolEqualityComparer.Default);
    }
}
