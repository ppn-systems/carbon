// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Globalization;
using System.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Carbon.Desktop.Networking.Core;

namespace WireAudit;

/// <summary>Records on the declarations which sides write, read, build, send and handle them.</summary>
internal sealed class UseCollector(ContractDeclarations declarations, CallGraph graph)
{
    private static readonly string[] s_receiveMethods = ["On", "RequestAsync", "StreamAsync", "StreamAnsweredAsync"];
    private static readonly string[] s_resetMembers = ["ResetForPool", "Reset", "Clear", "Dispose"];

    public void Collect(SemanticModel model, SyntaxTree tree)
    {
        string path = tree.FilePath;
        Side fileSide = SidePaths.Of(path);
        bool inContracts = SidePaths.IsContracts(path);

        foreach (SyntaxNode node in tree.GetRoot().DescendantNodes())
        {
            if (node is TypeSyntax typeSyntax && node is not QualifiedNameSyntax && !inContracts)
            {
                this.CountTypeRef(model, typeSyntax, fileSide);
            }

            switch (node)
            {
                case AttributeSyntax attr when fileSide == Side.Server && attr.Name.ToString() is "PacketOpcode" or "PacketOpcodeAttribute":
                    this.RecordServerHandler(model, attr);
                    break;
                case GenericNameSyntax generic:
                    this.RecordGenericUse(model, generic, fileSide);
                    break;
                case BaseObjectCreationExpressionSyntax creation when model.GetTypeInfo(creation).Type is { } created
                                                                      && declarations.Packets.TryGetValue(created.OriginalDefinition, out PacketInfo? made):
                    this.Constructs(made, model, creation);
                    break;
                default:
                    break;
            }

            if (node is not SimpleNameSyntax name)
            {
                continue;
            }

            ISymbol? symbol = model.GetSymbolInfo(name).Symbol;
            if (symbol is IFieldSymbol { ContainingType.TypeKind: TypeKind.Enum } enumMember && !inContracts
                && declarations.EnumRefs.TryGetValue(enumMember.OriginalDefinition, out HashSet<Side>? enumSides))
            {
                enumSides.Add(fileSide);
            }

            if (symbol is not IPropertySymbol prop || !declarations.Fields.TryGetValue(prop.OriginalDefinition, out FieldUse? use))
            {
                continue;
            }

            ISymbol? enclosing = EnclosingMember.Of(model, name);
            if (inContracts && enclosing is not null && s_resetMembers.Contains(enclosing.Name, StringComparer.Ordinal))
            {
                continue;
            }

            (bool read, bool write) = FieldAccess.Of(name);
            HashSet<Side> sides = fileSide != Side.Shared ? [fileSide] : enclosing is null ? [] : graph.SidesOf(enclosing);
            if (write)
            {
                use.Writers.UnionWith(sides);
                if (declarations.Packets.TryGetValue(prop.ContainingType.OriginalDefinition, out PacketInfo? owner))
                {
                    owner.Constructs.UnionWith(sides);
                    if (fileSide != Side.Shared && enclosing is not null)
                    {
                        owner.SenderMembers.Add(enclosing);
                    }
                }
            }

            if (read)
            {
                use.Readers.UnionWith(sides);
            }
        }
    }

    private void Constructs(PacketInfo packet, SemanticModel model, SyntaxNode at)
    {
        Side side = SidePaths.Of(at.SyntaxTree.FilePath);
        if (side != Side.Shared)
        {
            packet.Constructs.Add(side);
            if (EnclosingMember.Of(model, at) is { } sender)
            {
                packet.SenderMembers.Add(sender);
            }
        }
        else if (EnclosingMember.Of(model, at) is { } m)
        {
            packet.Constructs.UnionWith(graph.SidesOf(m));
        }
    }

    private void CountTypeRef(SemanticModel model, TypeSyntax syntax, Side side)
    {
        if (model.GetSymbolInfo(syntax).Symbol is INamedTypeSymbol t && declarations.TypeRefs.TryGetValue(t.OriginalDefinition, out Dictionary<Side, int>? counts))
        {
            counts[side] = (counts.TryGetValue(side, out int n) ? n : 0) + 1;
        }
    }

    private void RecordServerHandler(SemanticModel model, AttributeSyntax attr)
    {
        if (attr.ArgumentList?.Arguments.FirstOrDefault()?.Expression is not { } expr)
        {
            return;
        }

        Optional<object?> value = model.GetConstantValue(expr);
        if (!value.HasValue || value.Value is null)
        {
            return;
        }

        ushort op = Convert.ToUInt16(value.Value, CultureInfo.InvariantCulture);
        foreach (PacketInfo p in declarations.Packets.Values.Where(p => p.OpCode == op))
        {
            p.Handles.Add(Side.Server);
        }
    }

    private void RecordGenericUse(SemanticModel model, GenericNameSyntax generic, Side fileSide)
    {
        ISymbol? symbol = model.GetSymbolInfo(generic).Symbol ?? model.GetSymbolInfo(generic).CandidateSymbols.FirstOrDefault();
        ImmutableArray<ITypeSymbol> typeArgs = symbol switch
        {
            IMethodSymbol m => m.TypeArguments,
            INamedTypeSymbol t => t.TypeArguments,
            _ => [],
        };

        foreach (ITypeSymbol arg in typeArgs)
        {
            if (!declarations.Packets.TryGetValue(arg.OriginalDefinition, out PacketInfo? packet))
            {
                continue;
            }

            string name = generic.Identifier.ValueText;
            if (name is "PacketFactory" || name.Contains("Send", StringComparison.Ordinal))
            {
                this.Constructs(packet, model, generic);
            }
            else if (fileSide == Side.Client && s_receiveMethods.Contains(name, StringComparer.Ordinal))
            {
                packet.Handles.Add(Side.Client);
            }
        }
    }
}
