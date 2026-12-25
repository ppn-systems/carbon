// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace WireAudit;

/// <summary>
/// What <c>contracts/</c> declares: packets, fields, opcodes, enum values and types. <see cref="UseCollector"/> adds
/// who uses each of them.
/// </summary>
internal sealed class ContractDeclarations
{
    private ContractDeclarations()
    {
    }

    public Dictionary<ISymbol, PacketInfo> Packets { get; } = new(SymbolEqualityComparer.Default);

    public Dictionary<ISymbol, FieldUse> Fields { get; } = new(SymbolEqualityComparer.Default);

    public List<(string Name, ushort Value)> OpCodes { get; } = [];

    /// <summary>Gets every contract type with its references per side outside contracts/.</summary>
    public Dictionary<ISymbol, Dictionary<Side, int>> TypeRefs { get; } = new(SymbolEqualityComparer.Default);

    /// <summary>Gets every contract enum value with the sides outside contracts/ that name it.</summary>
    public Dictionary<ISymbol, HashSet<Side>> EnumRefs { get; } = new(SymbolEqualityComparer.Default);

    public static ContractDeclarations Read(CSharpCompilation compilation)
    {
        ContractDeclarations declarations = new();
        foreach (SyntaxTree tree in compilation.SyntaxTrees)
        {
            declarations.Collect(compilation, tree);
        }

        return declarations;
    }

    private void Collect(CSharpCompilation compilation, SyntaxTree tree)
    {
        if (!SidePaths.IsContracts(tree.FilePath))
        {
            return;
        }

        SemanticModel model = compilation.GetSemanticModel(tree);
        foreach (BaseTypeDeclarationSyntax decl in tree.GetRoot().DescendantNodes().OfType<BaseTypeDeclarationSyntax>())
        {
            if (model.GetDeclaredSymbol(decl) is not INamedTypeSymbol type)
            {
                continue;
            }

            this.TypeRefs[type] = [];
            if (type.TypeKind == TypeKind.Enum)
            {
                foreach (IFieldSymbol member in type.GetMembers().OfType<IFieldSymbol>())
                {
                    this.EnumRefs[member] = [];
                }

                continue;
            }

            if (type.IsStatic && type.Name.EndsWith("OpCode", StringComparison.Ordinal))
            {
                foreach (IFieldSymbol c in type.GetMembers().OfType<IFieldSymbol>().Where(static f => f.IsConst && f.ConstantValue is ushort))
                {
                    this.OpCodes.Add(($"{type.Name}.{c.Name}", (ushort)c.ConstantValue!));
                }
            }

            if (!type.GetAttributes().Any(static a => a.AttributeClass?.Name == "SerializePackableAttribute"))
            {
                continue;
            }

            if (this.Packets.ContainsKey(type))
            {
                continue;
            }

            PacketInfo info = new(type, tree.FilePath);
            this.Packets[type] = info;
            foreach (IPropertySymbol prop in type.GetMembers().OfType<IPropertySymbol>())
            {
                AttributeData? order = prop.GetAttributes().FirstOrDefault(static a => a.AttributeClass?.Name == "SerializeOrderAttribute");
                if (order is { ConstructorArguments.Length: > 0 } && order.ConstructorArguments[0].Value is int n)
                {
                    FieldUse use = new(prop, n);
                    info.Fields.Add(use);
                    this.Fields[prop] = use;
                }

                if (prop is { IsStatic: true, Name: "StaticOpCode" })
                {
                    info.OpCode = ResolveOpCode(model, prop);
                }
            }
        }
    }

    private static ushort? ResolveOpCode(SemanticModel model, IPropertySymbol prop)
    {
        foreach (SyntaxReference r in prop.DeclaringSyntaxReferences)
        {
            if (r.GetSyntax() is PropertyDeclarationSyntax { ExpressionBody.Expression: { } expr })
            {
                SemanticModel m = model.Compilation.GetSemanticModel(r.SyntaxTree);
                Optional<object?> value = m.GetConstantValue(expr);
                if (value.HasValue && value.Value is ushort u)
                {
                    return u;
                }

                if (expr is CastExpressionSyntax cast && m.GetConstantValue(cast.Expression) is { HasValue: true, Value: { } v })
                {
                    return Convert.ToUInt16(v, CultureInfo.InvariantCulture);
                }
            }
        }

        return null;
    }
}
