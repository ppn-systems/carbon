// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;
using System.Text.RegularExpressions;

namespace Carbon.Host.Tests;

/// <summary>
/// What the host itself says, taken from its output: the first line of each log entry of the host's own categories, without
/// times, paths, ports, keys and counts. The network package logs under the same category and starts its lines with a tag.
/// </summary>
internal static partial class HostLogRecord
{
    public static IReadOnlyList<string> Of(HostProcess host)
    {
        List<string> said = [];
        IReadOnlyList<string> output = host.Output;
        for (int i = 0; i + 1 < output.Count; i++)
        {
            Match header = Header().Match(output[i]);
            string message = output[i + 1].Trim();
            if (header.Success && !message.StartsWith('['))
            {
                said.Add($"{header.Groups["level"].Value}: {Normalize(message)}");
            }
        }

        return said;
    }

    public static string Normalize(string message)
    {
        string text = Paths().Replace(message, "<path>");
        text = Ports().Replace(text, "$1=<port>");
        text = PortNumber().Replace(text, "Port <port>");
        text = Key().Replace(text, "PublicKey=<key>");
        text = Counts().Replace(text, "Loaded <n> config documents");
        text = Database().Replace(text, "Database=<path>");
        return Milliseconds().Replace(text, "in <n> ms");
    }

    [GeneratedRegex(@"^\d{4}-\d{2}-\d{2}T[\d:.]+Z (?<level>\w+): Carbon\.Host(\.[\w.]+)?\[\d+\]")]
    private static partial Regex Header();

    [GeneratedRegex(@"(?<=\s)/(?:[^\s,()/]+/)+[^\s,()]*?(?=\.?(?:\s|$))")]
    private static partial Regex Paths();

    [GeneratedRegex(@"\b(TCP|UDP)=\d+")]
    private static partial Regex Ports();

    [GeneratedRegex(@"\bPort \d+")]
    private static partial Regex PortNumber();

    [GeneratedRegex(@"PublicKey=[0-9A-F]+")]
    private static partial Regex Key();

    [GeneratedRegex(@"Loaded \d+ config documents")]
    private static partial Regex Counts();

    [GeneratedRegex(@"Database=[^,)]+")]
    private static partial Regex Database();

    [GeneratedRegex(@"in \d+ ms")]
    private static partial Regex Milliseconds();
}
