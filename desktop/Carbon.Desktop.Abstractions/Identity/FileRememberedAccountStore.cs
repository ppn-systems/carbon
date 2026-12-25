// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using Carbon.Desktop.Abstractions.Configuration;
using Nalix.Abstractions.Primitives;
using Carbon.Configuration.Ini;

namespace Carbon.Desktop.Abstractions.Identity;

/// <summary>
/// Stores "Remember me" accounts keyed per multiplayer server in the player's profile (ADR-037, ADR-064).
/// Holds usernames, server endpoints, and revocable server-issued tokens — never passwords.
/// </summary>
public sealed class FileRememberedAccountStore : IRememberedAccountStore
{
    private const UnixFileMode OwnerOnly = UnixFileMode.UserRead | UnixFileMode.UserWrite;

    private readonly PlayerIniFile _file;
    private readonly Action<string> _report;

    /// <summary>Initializes a new instance of the <see cref="FileRememberedAccountStore"/> class.</summary>
    /// <param name="path">File path (see <see cref="DesktopOptions.AccountFile"/>).</param>
    /// <param name="report">Told what could not be read; the error console when <see langword="null"/>.</param>
    public FileRememberedAccountStore(string path, Action<string>? report = null)
    {
        _report = report ?? (static message => Console.Error.WriteLine($"[Account] {message}"));
        _file = new PlayerIniFile(path, _report, OwnerOnly, UnusableAccountLines);
    }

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
        List<RememberedAccount> entries = Accounts(_file.Read(), out _);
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

        _file.Write(Lines(entries, BuildSectionName(account.ServerHost, account.ServerPort)));
    }

    /// <inheritdoc/>
    public void Clear() => _file.Delete();

    /// <inheritdoc/>
    public void Clear(string serverHost, ushort serverPort)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(serverHost);
        IniDocument doc = _file.Read();
        List<RememberedAccount> entries = Accounts(doc, out string? lastSection);
        int removed = entries.RemoveAll(e =>
            e.ServerPort == serverPort &&
            string.Equals(e.ServerHost, serverHost, StringComparison.OrdinalIgnoreCase));

        // A section of this server that cannot be read may still hold its token. A file with nothing of this server is
        // left as it is: a rewrite without a copy would lose what it holds of others.
        if (removed == 0 && !doc.Sections.Contains(BuildSectionName(serverHost, serverPort)))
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

        _file.Overwrite(Lines(entries, nextLast));
    }

    private List<RememberedAccount> LoadAll(out string? lastSection)
    {
        lastSection = null;
        try
        {
            return Accounts(_file.Read(), out lastSection);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            _report($"Remembered accounts cannot be read: {ex.Message}");
            return [];
        }
    }

    private static List<RememberedAccount> Accounts(IniDocument doc, out string? lastSection)
    {
        lastSection = doc.TryGetValue("meta.last", out string rawLast) && !string.IsNullOrWhiteSpace(rawLast) ? rawLast : null;
        List<RememberedAccount> results = [];
        foreach (string section in doc.Sections)
        {
            if (section.StartsWith("account.", StringComparison.Ordinal) && TryReadSection(doc, section, out RememberedAccount? parsed))
            {
                results.Add(parsed);
            }
        }

        return results;
    }

    private static IEnumerable<int> UnusableAccountLines(IniDocument doc)
    {
        foreach (string section in doc.Sections)
        {
            if (section.StartsWith("account.", StringComparison.Ordinal) && !TryReadSection(doc, section, out _))
            {
                foreach (IniEntry entry in doc.InSection(section))
                {
                    yield return entry.Line;
                    break;
                }
            }
        }
    }

    private static IEnumerable<string> Lines(List<RememberedAccount> entries, string lastSection)
    {
        yield return "; Carbon remembered sign-ins (ADR-037, ADR-064). Revocable tokens only, never passwords.";
        yield return "[meta]";
        yield return $"last = {IniDocument.Escape(lastSection)}";

        HashSet<string> usedSections = new(StringComparer.Ordinal);
        for (int i = 0; i < entries.Count; i++)
        {
            RememberedAccount account = entries[i];
            yield return $"[{AllocateUniqueSection(BuildSectionName(account.ServerHost, account.ServerPort), usedSections)}]";
            yield return $"username = {IniDocument.Escape(account.Username)}";
            yield return $"host = {IniDocument.Escape(account.ServerHost)}";
            yield return "port = " + account.ServerPort.ToString(CultureInfo.InvariantCulture);
            yield return $"token = {account.Token}";
            yield return "expires = " + account.ExpiresAtUtc.ToUnixTimeSeconds().ToString(CultureInfo.InvariantCulture);
        }
    }

    private static bool TryReadSection(IniDocument doc, string section, [NotNullWhen(true)] out RememberedAccount? account)
    {
        account = null;
        if (!doc.TryGetValue(section + ".username", out string username) || username.Length == 0 ||
            !doc.TryGetValue(section + ".host", out string host) || host.Length == 0 ||
            !doc.TryGetValue(section + ".port", out string portText) ||
            !ushort.TryParse(portText, NumberStyles.Integer, CultureInfo.InvariantCulture, out ushort port) || port == 0 ||
            !doc.TryGetValue(section + ".token", out string tokenText) ||
            !doc.TryGetValue(section + ".expires", out string expiresText) ||
            !long.TryParse(expiresText, NumberStyles.Integer, CultureInfo.InvariantCulture, out long expiresUnix) ||
            expiresUnix < DateTimeOffset.MinValue.ToUnixTimeSeconds() || expiresUnix > DateTimeOffset.MaxValue.ToUnixTimeSeconds())
        {
            return false;
        }

        Bytes32 token;
        try
        {
            token = Bytes32.Parse(tokenText);
        }
        catch (Exception ex) when (ex is FormatException or ArgumentException)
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
