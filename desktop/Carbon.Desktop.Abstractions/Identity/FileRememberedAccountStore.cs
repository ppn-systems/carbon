// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using Carbon.Desktop.Abstractions.Configuration;
using Nalix.Abstractions.Primitives;
using Carbon.Desktop.Abstractions.Configuration.Ini;

namespace Carbon.Desktop.Abstractions.Identity;

/// <summary>
/// Stores "Remember me" accounts keyed per multiplayer server in the player's profile (ADR-037, ADR-064).
/// Holds usernames, server endpoints, and revocable server-issued tokens — never passwords.
/// </summary>
public sealed class FileRememberedAccountStore : IRememberedAccountStore
{
    private const UnixFileMode OwnerOnly = UnixFileMode.UserRead | UnixFileMode.UserWrite;
    private static readonly UTF8Encoding s_utf8NoBom = new(encoderShouldEmitUTF8Identifier: false);

    private readonly string _path;

    /// <summary>Initializes a new instance of the <see cref="FileRememberedAccountStore"/> class.</summary>
    /// <param name="path">File path (see <see cref="DesktopOptions.AccountFile"/>).</param>
    public FileRememberedAccountStore(string path)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);
        _path = path;
    }

    /// <summary>Gets the file path.</summary>
    public string FilePath => _path;

    /// <inheritdoc/>
    public RememberedAccount? Load()
    {
        List<RememberedAccount> entries = this.LoadAll(out string? lastSection);
        if (entries.Count == 0)
        {
            return null;
        }

        if (lastSection is { Length: > 0 })
        {
            foreach (RememberedAccount entry in entries)
            {
                if (string.Equals(BuildSectionName(entry.ServerHost, entry.ServerPort), lastSection, StringComparison.Ordinal))
                {
                    return entry;
                }
            }
        }

        return entries[0];
    }

    /// <inheritdoc/>
    public RememberedAccount? LoadForServer(string serverHost, ushort serverPort)
    {
        if (string.IsNullOrWhiteSpace(serverHost) || serverPort == 0)
        {
            return null;
        }

        string trimmedHost = serverHost.Trim();
        List<RememberedAccount> entries = this.LoadAll(out _);
        for (int i = 0; i < entries.Count; i++)
        {
            RememberedAccount entry = entries[i];
            if (entry.ServerPort == serverPort &&
                string.Equals(entry.ServerHost, trimmedHost, StringComparison.OrdinalIgnoreCase))
            {
                return entry;
            }
        }

        return null;
    }

    /// <inheritdoc/>
    public void Save(RememberedAccount account)
    {
        ArgumentNullException.ThrowIfNull(account);
        List<RememberedAccount> entries = this.LoadAll(out _);
        bool replaced = false;
        for (int i = 0; i < entries.Count; i++)
        {
            if (entries[i].ServerPort == account.ServerPort &&
                string.Equals(entries[i].ServerHost, account.ServerHost, StringComparison.OrdinalIgnoreCase))
            {
                entries[i] = account;
                replaced = true;
                break;
            }
        }

        if (!replaced)
        {
            entries.Add(account);
        }

        this.WriteAll(entries, BuildSectionName(account.ServerHost, account.ServerPort));
    }

    /// <inheritdoc/>
    public void Clear()
    {
        File.Delete(_path);
        File.Delete(_path + ".tmp");
    }

    /// <inheritdoc/>
    public void Clear(string serverHost, ushort serverPort)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(serverHost);
        if (!File.Exists(_path))
        {
            return;
        }

        List<RememberedAccount> entries = this.LoadAll(out string? lastSection);
        int removed = entries.RemoveAll(e =>
            e.ServerPort == serverPort &&
            string.Equals(e.ServerHost, serverHost, StringComparison.OrdinalIgnoreCase));
        if (removed == 0)
        {
            return;
        }

        if (entries.Count == 0)
        {
            this.Clear();
            return;
        }

        string nextLast = BuildSectionName(entries[0].ServerHost, entries[0].ServerPort);
        if (lastSection is not null)
        {
            string target = BuildSectionName(serverHost, serverPort);
            if (!string.Equals(lastSection, target, StringComparison.Ordinal))
            {
                nextLast = lastSection;
            }
        }

        this.WriteAll(entries, nextLast);
    }

    private List<RememberedAccount> LoadAll(out string? lastSection)
    {
        lastSection = null;
        List<RememberedAccount> results = [];
        try
        {
            if (!File.Exists(_path))
            {
                return results;
            }

            IniDocument doc = IniDocument.Load(_path);
            if (doc.TryGetValue("meta.last", out string rawLast) && !string.IsNullOrWhiteSpace(rawLast))
            {
                lastSection = rawLast;
            }

            foreach (string section in doc.Sections)
            {
                if (!string.Equals(section, "account", StringComparison.Ordinal) &&
                    !section.StartsWith("account.", StringComparison.Ordinal))
                {
                    continue;
                }

                if (TryReadSection(doc, section, out RememberedAccount? parsed) && parsed is not null)
                {
                    results.Add(parsed);
                }
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or IniFormatException or FormatException or ArgumentOutOfRangeException)
        {
            Console.Error.WriteLine($"[Account] Ignoring unreadable remembered account: {ex.Message}");
            results.Clear();
        }

        return results;
    }

    private void WriteAll(List<RememberedAccount> entries, string lastSection)
    {
        string? dir = Path.GetDirectoryName(_path);
        if (!string.IsNullOrEmpty(dir))
        {
            _ = Directory.CreateDirectory(dir);
        }

        StringBuilder sb = new();
        _ = sb.AppendLine("; Carbon remembered sign-ins (ADR-037, ADR-064). Revocable tokens only, never passwords.");
        _ = sb.AppendLine("[meta]");
        _ = sb.AppendLine(CultureInfo.InvariantCulture, $"last = {IniDocument.Escape(lastSection)}");

        HashSet<string> usedSections = new(StringComparer.Ordinal);
        for (int i = 0; i < entries.Count; i++)
        {
            RememberedAccount account = entries[i];
            string section = AllocateUniqueSection(BuildSectionName(account.ServerHost, account.ServerPort), usedSections);
            _ = sb.AppendLine(CultureInfo.InvariantCulture, $"[{section}]");
            _ = sb.AppendLine(CultureInfo.InvariantCulture, $"username = {IniDocument.Escape(account.Username)}");
            _ = sb.AppendLine(CultureInfo.InvariantCulture, $"host = {IniDocument.Escape(account.ServerHost)}");
            _ = sb.AppendLine(CultureInfo.InvariantCulture, $"port = {account.ServerPort.ToString(CultureInfo.InvariantCulture)}");
            _ = sb.AppendLine(CultureInfo.InvariantCulture, $"token = {account.Token}");
            _ = sb.AppendLine(CultureInfo.InvariantCulture, $"expires = {account.ExpiresAtUtc.ToUnixTimeSeconds().ToString(CultureInfo.InvariantCulture)}");
        }

        string temp = _path + ".tmp";
        FileStreamOptions create = new() { Mode = FileMode.Create, Access = FileAccess.Write, Share = FileShare.None };
        if (!OperatingSystem.IsWindows())
        {
            create.UnixCreateMode = OwnerOnly;
        }

        using (FileStream stream = new(temp, create))
        {
            byte[] bytes = s_utf8NoBom.GetBytes(sb.ToString());
            stream.Write(bytes);
        }

        if (!OperatingSystem.IsWindows())
        {
            File.SetUnixFileMode(temp, OwnerOnly);
        }

        File.Move(temp, _path, overwrite: true);
    }

    private static bool TryReadSection(IniDocument doc, string section, out RememberedAccount? account)
    {
        account = null;
        if (!doc.TryGetValue(section + ".username", out string username) || username.Length == 0 ||
            !doc.TryGetValue(section + ".host", out string host) || host.Length == 0 ||
            !doc.TryGetValue(section + ".port", out string portText) ||
            !ushort.TryParse(portText, NumberStyles.Integer, CultureInfo.InvariantCulture, out ushort port) || port == 0 ||
            !doc.TryGetValue(section + ".token", out string tokenText) ||
            !doc.TryGetValue(section + ".expires", out string expiresText) ||
            !long.TryParse(expiresText, NumberStyles.Integer, CultureInfo.InvariantCulture, out long expiresUnix))
        {
            return false;
        }

        Bytes32 token;
        try
        {
            token = Bytes32.Parse(tokenText);
        }
        catch (FormatException)
        {
            return false;
        }

        if (token.IsZero)
        {
            return false;
        }

        account = new RememberedAccount(username, host, port, token, DateTimeOffset.FromUnixTimeSeconds(expiresUnix));
        return true;
    }

    private static string AllocateUniqueSection(string baseName, HashSet<string> used)
    {
        if (used.Add(baseName))
        {
            return baseName;
        }

        int suffix = 2;
        while (true)
        {
            string candidate = string.Create(CultureInfo.InvariantCulture, $"{baseName}_{suffix}");
            if (used.Add(candidate))
            {
                return candidate;
            }

            suffix++;
        }
    }

    private static string BuildSectionName(string host, ushort port)
    {
        StringBuilder sb = new(host.Length + 16);
        _ = sb.Append("account.");
        for (int i = 0; i < host.Length; i++)
        {
            char c = char.ToLowerInvariant(host[i]);
            _ = sb.Append(c is (>= 'a' and <= 'z') or (>= '0' and <= '9') ? c : '_');
        }

        _ = sb.Append('_');
        _ = sb.Append(port.ToString(CultureInfo.InvariantCulture));
        return sb.ToString();
    }
}
