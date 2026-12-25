// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using Microsoft.CodeAnalysis;

namespace WireAudit;

/// <summary>The Markdown of a finished audit.</summary>
internal sealed class WireReport(ContractDeclarations declarations, CallGraph graph)
{
    public string Render()
    {
        StringBuilder sb = new();
        CultureInfo inv = CultureInfo.InvariantCulture;
        List<PacketInfo> packets = [.. declarations.Packets.Values.Where(static p => p.IsPacket).OrderBy(static p => p.OpCode)];

        sb.AppendLine("## Opcodes");
        sb.AppendLine();
        sb.AppendLine("| Opcode | Constant | Packet | Dir | Sent by | Handled by | Fields |");
        sb.AppendLine("| :--- | :--- | :--- | :--- | :--- | :--- | ---: |");
        foreach ((string name, ushort value) in declarations.OpCodes.OrderBy(static c => c.Value).ThenBy(static c => c.Name, StringComparer.Ordinal))
        {
            PacketInfo? p = packets.FirstOrDefault(x => x.OpCode == value);
            sb.Append(inv, $"| `0x{value:X4}` | `{name}` | ");
            if (p is null)
            {
                sb.AppendLine("— (no packet) | | | | |");
                continue;
            }

            string sent = Sides(p.Constructs);
            if (p.SenderMembers.Count > 0 && !p.SenderMembers.Any(graph.IsReachable))
            {
                sent += " (only from uncalled " + string.Join(", ", p.SenderMembers.Select(static m => $"`{m.ContainingType.Name}.{m.Name}`").Distinct().Order(StringComparer.Ordinal)) + ")";
            }

            sb.Append(inv, $"`{p.Type.Name}` | {p.Direction} | {sent} | {Sides(p.Handles)} | {p.Fields.Count} |");
            sb.AppendLine();
        }

        sb.AppendLine();
        sb.AppendLine("## Fields");
        foreach (PacketInfo p in declarations.Packets.Values.OrderBy(static p => p.OpCode ?? ushort.MaxValue).ThenBy(static p => p.Type.Name, StringComparer.Ordinal))
        {
            sb.AppendLine();
            string head = p.IsPacket ? string.Create(inv, $"`0x{p.OpCode:X4}` ") : "DTO ";
            sb.AppendLine(inv, $"### {head}`{p.Type.Name}` ({p.Direction}, `{p.File}`)");
            sb.AppendLine();
            sb.AppendLine("| # | Field | Type | Written by | Read by | Flag |");
            sb.AppendLine("| ---: | :--- | :--- | :--- | :--- | :--- |");
            foreach (FieldUse f in p.Fields.OrderBy(static f => f.Order))
            {
                string flag = Flag(p, f);
                sb.AppendLine(inv, $"| {f.Order} | `{f.Property.Name}` | `{f.Property.Type.ToDisplayString(SymbolDisplayFormat.MinimallyQualifiedFormat)}` | {Sides(f.Writers)} | {Sides(f.Readers)} | {flag} |");
            }
        }

        sb.AppendLine();
        sb.AppendLine("## Contract enum values never referenced outside contracts/");
        sb.AppendLine();
        foreach (KeyValuePair<ISymbol, HashSet<Side>> e in declarations.EnumRefs
                     .Where(static e => e.Value.Count == 0)
                     .OrderBy(static e => e.Key.ContainingType.Name, StringComparer.Ordinal)
                     .ThenBy(static e => e.Key.Name, StringComparer.Ordinal)
                     .ThenBy(static e => e.Key.ToDisplayString(), StringComparer.Ordinal))
        {
            sb.AppendLine(inv, $"- `{e.Key.ContainingType.Name}.{e.Key.Name}`");
        }

        sb.AppendLine();
        sb.AppendLine("## Contract types and their references outside contracts/");
        sb.AppendLine();
        sb.AppendLine("| Type | Server refs | Client refs | Engine refs |");
        sb.AppendLine("| :--- | ---: | ---: | ---: |");
        foreach (KeyValuePair<ISymbol, Dictionary<Side, int>> t in declarations.TypeRefs.OrderBy(static t => t.Key.ToDisplayString(), StringComparer.Ordinal))
        {
            int Get(Side s) => t.Value.TryGetValue(s, out int n) ? n : 0;
            sb.AppendLine(inv, $"| `{t.Key.ToDisplayString()}` | {Get(Side.Server)} | {Get(Side.Client)} | {Get(Side.Shared)} |");
        }

        return sb.ToString();
    }

    private static string Flag(PacketInfo p, FieldUse f)
    {
        List<string> flags = [];
        if (f.Writers.Count == 0)
        {
            flags.Add("**never written**");
        }

        if (f.Readers.Count == 0)
        {
            flags.Add("**never read**");
        }

        Side? reader = p.Direction switch
        {
            "C2S" => Side.Server,
            "S2C" => Side.Client,
            _ => null,
        };
        if (reader is { } r && f.Readers.Count > 0 && !f.Readers.Contains(r))
        {
            flags.Add(string.Create(CultureInfo.InvariantCulture, $"not read by {r.ToString().ToLowerInvariant()}"));
        }

        if (f.Property.Type.SpecialType == SpecialType.System_String)
        {
            flags.Add("string");
        }

        return string.Join(", ", flags);
    }

    private static string Sides(HashSet<Side> sides) =>
        sides.Count == 0 ? "—" : string.Join(" + ", sides.Where(static s => s != Side.Shared).OrderBy(static s => s).Select(static s => s.ToString().ToLowerInvariant()));
}
