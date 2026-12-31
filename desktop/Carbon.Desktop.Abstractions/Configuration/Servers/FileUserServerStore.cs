// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using System.IO;
using System.Text;
using Carbon.Configuration.Ini;
using Carbon.Desktop.Abstractions.Configuration.Profiles;

namespace Carbon.Desktop.Abstractions.Configuration.Servers;

/// <summary>
/// Stores player-added multiplayer servers as an INI document at <see cref="Configuration.Launch.PathOptions.UserServersFile"/> (ADR-064).
/// </summary>
public sealed class FileUserServerStore : IUserServerStore
{
    private readonly PlayerIniFile _file;
    private readonly TextWriter _diagnostics;

    // The list was never seen, so the file is copied aside before it is first written over.
    private bool _unseen;

    /// <summary>Initializes a new instance of the <see cref="FileUserServerStore"/> class.</summary>
    /// <param name="path">Target INI file path.</param>
    /// <param name="diagnostics">Told what could not be read; the error console when <see langword="null"/>.</param>
    public FileUserServerStore(string path, TextWriter? diagnostics = null)
    {
        _diagnostics = diagnostics ?? Console.Error;
        _file = new PlayerIniFile(
            path,
            _diagnostics,
            unusableLines: static doc => IniEntries.UnusableLines(doc, "server.", static (d, section) => !TryReadSection(d, section, out _)));
    }

    /// <inheritdoc/>
    public bool LoadFailed { get; private set; }

    /// <inheritdoc/>
    public IReadOnlyList<GameServer> Load()
    {
        this.LoadFailed = false;
        try
        {
            IniDocument doc = _file.Read();
            List<GameServer> servers = [];
            foreach (string section in doc.Sections)
            {
                if (section.StartsWith("server.", StringComparison.Ordinal) && TryReadSection(doc, section, out GameServer? server))
                {
                    servers.Add(server);
                }
            }

            return servers;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            _diagnostics.WriteLine($"[Servers] The user server list cannot be read: {ex.Message}");
            this.LoadFailed = true;
            _unseen = true;
            return [];
        }
    }

    /// <inheritdoc/>
    public void Save(IReadOnlyList<GameServer> servers)
    {
        ArgumentNullException.ThrowIfNull(servers);
        _file.Write(Lines(servers), _unseen);
        _unseen = false;
    }

    private static bool TryReadSection(IniDocument doc, string section, [NotNullWhen(true)] out GameServer? server)
    {
        server = null;
        string id = section["server.".Length..];
        if (id.Length == 0 ||
            !doc.TryGetValue(section + ".name", out string name) || string.IsNullOrWhiteSpace(name) ||
            !doc.TryGetValue(section + ".host", out string host) || string.IsNullOrWhiteSpace(host) ||
            !doc.TryGetValue(section + ".port", out string portText) ||
            !ushort.TryParse(portText, NumberStyles.Integer, CultureInfo.InvariantCulture, out ushort port) || port == 0)
        {
            return false;
        }

        server = new GameServer(id, name, host, port, IsUserAdded: true);
        return true;
    }

    private static IEnumerable<string> Lines(IReadOnlyList<GameServer> servers)
    {
        yield return "; Carbon player-added multiplayer servers (ADR-064)";
        HashSet<string> usedIds = new(StringComparer.Ordinal);
        for (int i = 0; i < servers.Count; i++)
        {
            GameServer server = servers[i];
            yield return $"[server.{IniEntries.TakeSectionName(SanitizeSectionId(server.Id, i), usedIds)}]";
            yield return $"name = {IniDocument.Escape(server.Name)}";
            yield return $"host = {IniDocument.Escape(server.Host)}";
            yield return "port = " + server.Port.ToString(CultureInfo.InvariantCulture);
        }
    }

    private static string SanitizeSectionId(string rawId, int index)
    {
        StringBuilder sb = new(rawId.Length);
        for (int i = 0; i < rawId.Length; i++)
        {
            char c = char.ToLowerInvariant(rawId[i]);
            if (c is (>= 'a' and <= 'z') or (>= '0' and <= '9') or '_')
            {
                _ = sb.Append(c);
            }
            else if (sb.Length > 0 && sb[^1] != '_')
            {
                _ = sb.Append('_');
            }
        }

        string cleaned = sb.ToString().Trim('_');
        return cleaned.Length > 0 ? cleaned : $"user_{index.ToString(CultureInfo.InvariantCulture)}";
    }
}
