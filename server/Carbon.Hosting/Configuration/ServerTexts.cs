// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.IO;
using Carbon.Configuration.Ini;

namespace Carbon.Hosting.Configuration;

/// <summary>
/// The lines the server writes itself, from the <c>[server]</c> section of the client's locale files, which are built into
/// the host. The server does not know which language a player reads, so it says each line in every one of them.
/// </summary>
internal sealed class ServerTexts
{
    private static readonly string[] s_locales = ["en", "vi"];

    private readonly Dictionary<string, string>[] _tables;

    private ServerTexts(Dictionary<string, string>[] tables) => _tables = tables;

    /// <summary>Reads the built-in locale files.</summary>
    public static ServerTexts Load()
    {
        Dictionary<string, string>[] tables = new Dictionary<string, string>[s_locales.Length];
        for (int i = 0; i < s_locales.Length; i++)
        {
            string name = "Carbon.Hosting.Localization." + s_locales[i] + ".ini";
            using Stream stream = typeof(ServerTexts).Assembly.GetManifestResourceStream(name)
                ?? throw new InvalidOperationException($"The host was built without '{name}'.");
            using StreamReader reader = new(stream);
            tables[i] = IniDocument.Parse(reader.ReadToEnd(), name).ToDictionary();
        }

        return new ServerTexts(tables);
    }

    /// <summary>One line per language, for a broadcast.</summary>
    /// <param name="key">A <c>server.name</c> key.</param>
    public IReadOnlyList<string> Lines(string key)
    {
        string[] lines = new string[_tables.Length];
        for (int i = 0; i < lines.Length; i++)
        {
            lines[i] = _tables[i].TryGetValue(key, out string? value)
                ? value
                : throw new KeyNotFoundException($"Locale '{s_locales[i]}' has no '{key}'.");
        }

        return lines;
    }

    /// <summary>Every language in one line, for an answer to a command.</summary>
    /// <param name="key">A <c>server.name</c> key.</param>
    public string Reply(string key) => string.Join(" / ", this.Lines(key));
}
