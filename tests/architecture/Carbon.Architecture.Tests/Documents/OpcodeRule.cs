// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text.RegularExpressions;

namespace Carbon.Architecture.Tests.Documents;

/// <summary>A packet written <c>`Name` (`0x0000`)</c> has that opcode in the contracts.</summary>
internal sealed partial class OpcodeRule : IReferenceRule
{
    private readonly IReadOnlyDictionary<string, ushort> _opcodes;

    public OpcodeRule(IReadOnlyDictionary<string, ushort> opcodes) => _opcodes = opcodes;

    public IEnumerable<Reference> References(LivingDocument document)
    {
        foreach (TextLine line in document.Prose)
        {
            foreach (Match packet in Packet().Matches(line.Text))
            {
                yield return new Reference(line.Line, $"{packet.Groups[1].Value} {packet.Groups[2].Value}");
            }
        }
    }

    public string? Fault(LivingDocument document, Reference reference)
    {
        string[] parts = reference.Name.Split(' ');
        if (!_opcodes.TryGetValue(parts[0], out ushort opcode))
        {
            return $"'{parts[0]}' is no packet of contracts/; write the name of the packet with opcode {parts[1]}";
        }

        return ushort.Parse(parts[1].AsSpan(2), NumberStyles.HexNumber, CultureInfo.InvariantCulture) == opcode
            ? null
            : $"'{parts[0]}' is not {parts[1]}; write `0x{opcode:X4}`";
    }

    [GeneratedRegex(@"`([A-Z][A-Za-z0-9]*)`\s*\(\s*`(0x[0-9A-Fa-f]{4})`")]
    private static partial Regex Packet();
}
