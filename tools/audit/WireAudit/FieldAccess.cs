// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace WireAudit;

/// <summary>What an expression that names a field does with it.</summary>
internal static class FieldAccess
{
    private static readonly string[] s_collectionWriters = ["Add", "AddRange", "Insert", "Fill", "CopyFrom"];

    public static (bool Read, bool Write) Of(SimpleNameSyntax name)
    {
        SyntaxNode expr = name.Parent is MemberAccessExpressionSyntax ma && ma.Name == name ? ma
            : name.Parent is MemberBindingExpressionSyntax mb ? mb.Parent is ConditionalAccessExpressionSyntax ca ? ca : mb
            : name;

        // `x!` is the null-forgiving operator, not an operation on x.
        while (expr.Parent is PostfixUnaryExpressionSyntax { RawKind: (int)SyntaxKind.SuppressNullableWarningExpression } forgiven)
        {
            expr = forgiven;
        }

        if (expr.Parent is AssignmentExpressionSyntax assign && assign.Left == expr)
        {
            return (!assign.IsKind(SyntaxKind.SimpleAssignmentExpression), true);
        }

        if (expr.Parent is ArgumentSyntax arg && !arg.RefKindKeyword.IsKind(SyntaxKind.None))
        {
            return (arg.RefKindKeyword.IsKind(SyntaxKind.RefKeyword), true);
        }

        if (expr.Parent is PostfixUnaryExpressionSyntax { RawKind: (int)SyntaxKind.PostIncrementExpression or (int)SyntaxKind.PostDecrementExpression }
            or PrefixUnaryExpressionSyntax { RawKind: (int)SyntaxKind.PreIncrementExpression or (int)SyntaxKind.PreDecrementExpression })
        {
            return (true, true);
        }

        // pkt.List.Add(x) / pkt.Array[i] = x fill a collection field.
        if (expr.Parent is ElementAccessExpressionSyntax element && element.Expression == expr
            && element.Parent is AssignmentExpressionSyntax elementAssign && elementAssign.Left == element)
        {
            return (false, true);
        }

        if (expr.Parent is MemberAccessExpressionSyntax call && call.Expression == expr
            && s_collectionWriters.Contains(call.Name.Identifier.ValueText, StringComparer.Ordinal))
        {
            return (false, true);
        }

        return (true, false);
    }
}
