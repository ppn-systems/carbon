// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using Carbon.Testing;

namespace Carbon.Desktop.Tests;

/// <summary>
/// The texts the client tells as a notice, read from its sources. It starts at every call that hands a text to a notice and
/// follows what the argument names: a key, a text table's method, a local, a field, or the parameter of the method around
/// the call, so that a new notice is measured without being listed anywhere.
/// </summary>
internal sealed partial class NoticeTextKeys
{
    private readonly IReadOnlyCollection<string> _keys;
    private readonly Dictionary<string, List<string>> _types = new(StringComparer.Ordinal);
    private readonly HashSet<string> _told = new(StringComparer.Ordinal);
    private readonly HashSet<(string Source, string Name)> _followed = [];

    private NoticeTextKeys(IReadOnlyCollection<string> keys) => _keys = keys;

    public static IReadOnlyCollection<string> Find(IReadOnlyCollection<string> keys)
    {
        NoticeTextKeys finder = new(keys);
        string desktop = Path.Combine(RepositoryPaths.Root, "desktop");
        foreach (string file in Directory.EnumerateFiles(desktop, "*.cs", SearchOption.AllDirectories))
        {
            if (file.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}", StringComparison.Ordinal))
            {
                continue;
            }

            // GameText looks texts up for everyone; what it names is not what is told.
            string type = Path.GetFileName(file).Split('.')[0];
            if (type == "GameText")
            {
                continue;
            }

            if (!finder._types.TryGetValue(type, out List<string>? parts))
            {
                finder._types.Add(type, parts = []);
            }

            parts.Add(Comment().Replace(File.ReadAllText(file), string.Empty));
        }

        foreach (string source in finder._types.Values.SelectMany(static parts => parts))
        {
            foreach (Match call in NoticeCall().Matches(source))
            {
                finder.Read(source, Span(source, call.Index + call.Length, stop: ")"), call.Index);
            }
        }

        return finder._told;
    }

    // Takes the keys an expression names and follows its names. `at` is where the expression stands in the source.
    private void Read(string source, string expression, int at)
    {
        foreach (Match literal in Literal().Matches(expression))
        {
            string value = literal.Groups["value"].Value;
            int hole = value.IndexOf('{', StringComparison.Ordinal);
            if (_keys.Contains(value))
            {
                _ = _told.Add(value);
            }
            else if (literal.Groups["interpolated"].Success && hole > 0 && value[..hole].EndsWith('.'))
            {
                _told.UnionWith(_keys.Where(key => key.StartsWith(value[..hole], StringComparison.Ordinal)));
            }
        }

        string code = Literal().Replace(expression, "\"\"");
        foreach (Match member in MemberOfType().Matches(code))
        {
            foreach (string other in _types.GetValueOrDefault(member.Groups["type"].Value) ?? [])
            {
                this.Follow(other, member.Groups["name"].Value);
            }
        }

        foreach (Match member in MemberOfField().Matches(code))
        {
            Match held = Regex.Match(source, $@"\b(?<type>[A-Z]\w*)\??\s+{member.Groups["field"].Value}\b");
            foreach (string other in _types.GetValueOrDefault(held.Groups["type"].Value) ?? [])
            {
                this.Follow(other, member.Groups["name"].Value);
            }
        }

        foreach (Match name in Name().Matches(code))
        {
            this.Follow(source, name.Value);
            this.FollowDeclaredType(source, name.Value, at);
        }
    }

    // What `name` stands for in `source`: everything it is assigned, and the body of a method of that name.
    private void Follow(string source, string name)
    {
        if (!_followed.Add((source, name)))
        {
            return;
        }

        string word = Regex.Escape(name);
        foreach (Match assigned in Regex.Matches(source, $@"(?<![\w.]){word}\s*(?:\?\?=|=(?![=>]))"))
        {
            this.Read(source, Span(source, assigned.Index + assigned.Length, stop: ";,"), assigned.Index);
        }

        // `expression is { } name` and `expression is string name` name what the expression gives.
        foreach (Match pattern in Regex.Matches(source, $@"(?m)^.*?(?= is (?:\{{ \}}|string) {word}\b)"))
        {
            this.Read(source, pattern.Value, pattern.Index);
        }

        foreach (Match method in Regex.Matches(source, $@"(?m)^[ \t]*(?:(?:public|internal|private|protected|static|override)\s+)*[\w<>?\[\]]+[ \t]+{word}\("))
        {
            int after = method.Index + method.Length;
            int close = after + Span(source, after, stop: ")").Length + 1;
            int body = close;
            while (body < source.Length && char.IsWhiteSpace(source[body]))
            {
                body++;
            }

            if (source.AsSpan(body).StartsWith("=>"))
            {
                this.Read(source, Span(source, body + 2, stop: ";"), body);
            }
            else if (body < source.Length && source[body] == '{')
            {
                this.Read(source, Span(source, body + 1, stop: "}"), body);
            }
        }
    }

    // A local or a parameter: an exception's texts are its type's, and a text passed in is what the callers pass.
    private void FollowDeclaredType(string source, string name, int at)
    {
        Match? declared = Regex.Matches(source[..at], $@"\b(?<type>[A-Z]\w*Exception|string)\??\s+{Regex.Escape(name)}\s*[,)]").LastOrDefault();
        if (declared is null)
        {
            return;
        }

        string type = declared.Groups["type"].Value;
        if (type != "string")
        {
            foreach (string other in _types.GetValueOrDefault(type) ?? [])
            {
                if (_followed.Add((other, string.Empty)))
                {
                    this.Read(other, other, other.Length);
                }
            }

            return;
        }

        Match? method = MethodName().Matches(source[..declared.Index]).LastOrDefault();
        if (method is not null && _followed.Add((source, "(" + method.Groups["name"].Value)))
        {
            foreach (Match call in Regex.Matches(source, $@"\b{method.Groups["name"].Value}\("))
            {
                this.Read(source, Span(source, call.Index + call.Length, stop: ")"), call.Index);
            }
        }
    }

    // The text from `start` up to the first of `stop` that no bracket opened after `start` holds.
    private static string Span(string source, int start, string stop)
    {
        int depth = 0;
        for (int i = start; i < source.Length; i++)
        {
            char c = source[i];
            if (c == '"')
            {
                for (i++; i < source.Length && source[i] != '"' && source[i] != '\n'; i++)
                {
                    i += source[i] == '\\' ? 1 : 0;
                }
            }
            else if (depth == 0 && stop.Contains(c, StringComparison.Ordinal))
            {
                return source[start..i];
            }
            else if (c is '(' or '{' or '[')
            {
                depth++;
            }
            else if (c is ')' or '}' or ']')
            {
                depth--;
            }
        }

        return source[start..];
    }

    [GeneratedRegex(@"(?<![\w])(HudNotice\.(Info|Success|Warning|Error)\(|new HudNotice\(|PushNotification\(|(_?([Tt]oasts|feed)|announce\??)\.Push\(|_?[Nn]otify\(|Answer\(|_refused\(|_answered\()")]
    private static partial Regex NoticeCall();

    [GeneratedRegex(@"\b(?<type>[A-Z]\w*)\.(?<name>[A-Z]\w*)")]
    private static partial Regex MemberOfType();

    [GeneratedRegex(@"\b(?<field>_\w+)\??\.(?<name>[A-Z]\w*)")]
    private static partial Regex MemberOfField();

    [GeneratedRegex(@"(?<![\w.])[_a-zA-Z]\w*")]
    private static partial Regex Name();

    [GeneratedRegex(@"(?m)^[ \t]*(?:(?:public|internal|private|protected|static|override|async)\s+)*[\w<>?\[\]]+[ \t]+(?<name>\w+)\(")]
    private static partial Regex MethodName();

    [GeneratedRegex(@"(?m)//.*$")]
    private static partial Regex Comment();

    [GeneratedRegex("(?<interpolated>\\$)?\"(?<value>[^\"\\r\\n]*)\"")]
    private static partial Regex Literal();
}
