// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;

namespace Carbon.Desktop.Abstractions.Configuration;

/// <summary>
/// Stores player-added multiplayer servers as an INI document at <see cref="DesktopOptions.UserServersFile"/> (ADR-064).
/// </summary>
public sealed class FileUserServerStore
{
    private static readonly UTF8Encoding s_utf8NoBom = new(encoderShouldEmitUTF8Identifier: false);

    private readonly string _path;

    /// <summary>Initializes a new instance of the <see cref="FileUserServerStore"/> class.</summary>
    /// <param name="path">Target INI file path.</param>
    public FileUserServerStore(string path)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);
        _path = path;
    }

    /// <summary>Loads saved user servers (empty list when missing or unreadable).</summary>
    public List<GameServer> Load()
    {
        if (!File.Exists(_path))
        {
            return [];
        }

        try
        {
            IniDocument doc = IniDocument.Load(_path);
            List<GameServer> servers = [];
            foreach (string section in doc.Sections)
            {
                if (!section.StartsWith("server.", StringComparison.Ordinal))
                {
                    continue;
                }

                string id = section["server.".Length..];
                if (id.Length == 0 ||
                    !doc.TryGetValue(section + ".name", out string name) || string.IsNullOrWhiteSpace(name) ||
                    !doc.TryGetValue(section + ".host", out string host) || string.IsNullOrWhiteSpace(host) ||
                    !doc.TryGetValue(section + ".port", out string portText) ||
                    !ushort.TryParse(portText, NumberStyles.Integer, CultureInfo.InvariantCulture, out ushort port) || port == 0)
                {
                    continue;
                }

                servers.Add(new GameServer(id, name, host, port, IsUserAdded: true));
            }

            return servers;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or IniFormatException)
        {
            Console.Error.WriteLine($"[Servers] Ignoring unreadable user server list: {ex.Message}");
            return [];
        }
    }

    /// <summary>Replaces the saved user server list on disk.</summary>
    public void Save(List<GameServer> servers)
    {
        ArgumentNullException.ThrowIfNull(servers);
        string? dir = Path.GetDirectoryName(_path);
        if (!string.IsNullOrEmpty(dir))
        {
            _ = Directory.CreateDirectory(dir);
        }

        StringBuilder sb = new();
        _ = sb.AppendLine("; Carbon player-added multiplayer servers (ADR-064)");
        for (int i = 0; i < servers.Count; i++)
        {
            GameServer server = servers[i];
            string sectionId = SanitizeSectionId(server.Id, i);
            _ = sb.AppendLine(CultureInfo.InvariantCulture, $"[server.{sectionId}]");
            _ = sb.AppendLine(CultureInfo.InvariantCulture, $"name = {IniDocument.Escape(server.Name)}");
            _ = sb.AppendLine(CultureInfo.InvariantCulture, $"host = {IniDocument.Escape(server.Host)}");
            _ = sb.AppendLine(CultureInfo.InvariantCulture, $"port = {server.Port.ToString(CultureInfo.InvariantCulture)}");
        }

        string temp = _path + ".tmp";
        File.WriteAllText(temp, sb.ToString(), s_utf8NoBom);
        File.Move(temp, _path, overwrite: true);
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
