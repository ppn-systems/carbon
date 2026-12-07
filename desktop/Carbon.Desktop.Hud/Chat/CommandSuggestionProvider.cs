// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using Carbon.Desktop.Abstractions.Chat;
using Carbon.Desktop.Abstractions.Localization;

namespace Carbon.Desktop.Hud.Chat;

/// <summary>
/// Produces zero-LINQ, deterministic Brigadier-style command and argument completions from synced
/// <see cref="CommandTreeEntry"/> metadata, local chat shortcuts, and known online player names (ADR-065).
/// </summary>
internal static class CommandSuggestionProvider
{
    private static readonly (string Verb, string SyntaxKey)[] s_clientVerbs =
    [
        ("w", "cmd.syntax.w"),
        ("whisper", "cmd.syntax.whisper"),
        ("pm", "cmd.syntax.pm"),
        ("s", "cmd.syntax.s"),
        ("say", "cmd.syntax.say"),
        ("g", "cmd.syntax.g"),
        ("guild", "cmd.syntax.guild"),
        ("b", "cmd.syntax.b"),
        ("block", "cmd.syntax.block"),
        ("unblock", "cmd.syntax.unblock"),
        ("friend", "cmd.syntax.friend"),
        ("unfriend", "cmd.syntax.unfriend"),
        ("gcreate", "cmd.syntax.gcreate"),
        ("ginvite", "cmd.syntax.ginvite"),
        ("gleave", "cmd.syntax.gleave"),
    ];

    private static readonly string[] s_timeSubcommands = ["query", "set", "add", "freeze"];
    private static readonly string[] s_timePresets = ["day", "noon", "sunset", "night", "midnight"];
    private static readonly string[] s_weatherKinds = ["clear", "rain", "thunder"];
    private static readonly string[] s_toggleValues = ["on", "off"];
    private static readonly string[] s_locateKinds = ["poi", "biome"];
    private static readonly string[] s_effectSuggestions = ["clear", "speed", "haste", "strength", "regeneration", "resistance", "night_vision"];
    private static readonly string[] s_roleSuggestions = ["player", "moderator", "event_host", "gm", "admin", "owner"];
    private static readonly string[] s_playerSelectors = ["@s", "@p", "@a", "@r"];
    private static readonly string[] s_killSelectors = ["@e", "@e[type=monster]", "@e[type=monster,r=20]", "@e[type=!player]"];

    /// <summary>Populates <paramref name="output"/> with matching completions and sets <paramref name="syntaxHint"/>.</summary>
    internal static void Populate(
        string input,
        IReadOnlyList<CommandTreeEntry> serverCommands,
        IReadOnlyList<string> knownPlayers,
        List<CommandSuggestion> output,
        out string syntaxHint)
    {
        ArgumentNullException.ThrowIfNull(output);
        output.Clear();
        syntaxHint = string.Empty;

        if (string.IsNullOrEmpty(input) || input[0] != '/')
        {
            return;
        }

        string body = input[1..];
        bool trailingSpace = body.Length > 0 && body[^1] == ' ';
        string[] parts = body.Split(' ', StringSplitOptions.RemoveEmptyEntries);

        // Case 1: completing the command verb immediately after '/'.
        if (parts.Length == 0 || (parts.Length == 1 && !trailingSpace))
        {
            string prefix = parts.Length == 1 ? parts[0] : string.Empty;
            PopulateVerbs(prefix, serverCommands, output);
            return;
        }

        // Case 2: verb finished; completing argument #argIndex (1-based).
        string verb = parts[0];
        int argIndex = trailingSpace ? parts.Length : parts.Length - 1;
        string currentToken = trailingSpace ? string.Empty : parts[^1];

        string canonicalVerb = ResolveCanonicalVerb(verb, serverCommands, out string matchedSyntax);
        syntaxHint = matchedSyntax;

        if (canonicalVerb.Length == 0)
        {
            return;
        }

        PopulateArguments(canonicalVerb, argIndex, parts, trailingSpace, currentToken, knownPlayers, output);
    }

    /// <summary>Applies <paramref name="suggestion"/> cleanly over the currently edited trailing token.</summary>
    internal static string ApplySuggestion(string currentInput, in CommandSuggestion suggestion)
    {
        if (string.IsNullOrEmpty(currentInput) || currentInput[0] != '/')
        {
            return "/" + suggestion.Token + " ";
        }

        int lastSpace = currentInput.LastIndexOf(' ');
        if (lastSpace <= 0)
        {
            return "/" + suggestion.Token + " ";
        }

        return string.Concat(currentInput.AsSpan(0, lastSpace + 1), suggestion.Token, " ");
    }

    private static void PopulateVerbs(string prefix, IReadOnlyList<CommandTreeEntry> serverCommands, List<CommandSuggestion> output)
    {
        for (int i = 0; i < serverCommands.Count; i++)
        {
            CommandTreeEntry entry = serverCommands[i];
            if (StartsWithOrdinalIgnoreCase(entry.Name, prefix))
            {
                AddUniqueVerb(output, entry.Name, entry.Syntax);
            }
        }

        for (int i = 0; i < s_clientVerbs.Length; i++)
        {
            (string verb, string syntaxKey) = s_clientVerbs[i];
            if (StartsWithOrdinalIgnoreCase(verb, prefix))
            {
                AddUniqueVerb(output, verb, GameText.Get(syntaxKey));
            }
        }

        output.Sort(static (a, b) => string.Compare(a.Token, b.Token, StringComparison.OrdinalIgnoreCase));
    }

    private static void AddUniqueVerb(List<CommandSuggestion> output, string verb, string syntax)
    {
        for (int i = 0; i < output.Count; i++)
        {
            if (string.Equals(output[i].Token, verb, StringComparison.OrdinalIgnoreCase))
            {
                return;
            }
        }

        string argsHint = StripLeadingVerb(verb, syntax);
        output.Add(new CommandSuggestion(verb, "/" + verb, argsHint));
    }

    private static string StripLeadingVerb(string verb, string syntax)
    {
        if (string.IsNullOrWhiteSpace(syntax))
        {
            return string.Empty;
        }

        ReadOnlySpan<char> trimmed = syntax.AsSpan().Trim();
        if (trimmed.Length > 0 && trimmed[0] == '/')
        {
            trimmed = trimmed[1..];
        }

        if (trimmed.StartsWith(verb.AsSpan(), StringComparison.OrdinalIgnoreCase))
        {
            trimmed = trimmed[verb.Length..];
            if (trimmed.Length == 0)
            {
                return string.Empty;
            }

            if (char.IsWhiteSpace(trimmed[0]))
            {
                return trimmed.TrimStart().ToString();
            }
        }

        return syntax;
    }

    private static string ResolveCanonicalVerb(string typedVerb, IReadOnlyList<CommandTreeEntry> serverCommands, out string syntaxHint)
    {
        for (int i = 0; i < serverCommands.Count; i++)
        {
            CommandTreeEntry entry = serverCommands[i];
            if (string.Equals(entry.Name, typedVerb, StringComparison.OrdinalIgnoreCase))
            {
                syntaxHint = entry.Syntax;
                return entry.Name;
            }

            for (int a = 0; a < entry.Aliases.Length; a++)
            {
                if (string.Equals(entry.Aliases[a], typedVerb, StringComparison.OrdinalIgnoreCase))
                {
                    syntaxHint = entry.Syntax;
                    return entry.Name;
                }
            }
        }

        for (int i = 0; i < s_clientVerbs.Length; i++)
        {
            if (string.Equals(s_clientVerbs[i].Verb, typedVerb, StringComparison.OrdinalIgnoreCase))
            {
                syntaxHint = GameText.Get(s_clientVerbs[i].SyntaxKey);
                return s_clientVerbs[i].Verb;
            }
        }

        syntaxHint = string.Empty;
        return string.Empty;
    }

    private static void PopulateArguments(
        string verb,
        int argIndex,
        string[] parts,
        bool trailingSpace,
        string currentToken,
        IReadOnlyList<string> knownPlayers,
        List<CommandSuggestion> output)
    {
        string lowerVerb = verb.ToLowerInvariant();
        if (lowerVerb == "time")
        {
            if (argIndex == 1)
            {
                AddTokenMatches(s_timeSubcommands, currentToken, output);
            }
            else if (argIndex == 2 && parts.Length >= 2)
            {
                string sub = parts[1].ToLowerInvariant();
                if (sub == "set")
                {
                    AddTokenMatches(s_timePresets, currentToken, output);
                }
                else if (sub == "freeze")
                {
                    AddTokenMatches(s_toggleValues, currentToken, output);
                }
            }

            return;
        }

        if (lowerVerb == "weather")
        {
            if (argIndex == 1)
            {
                AddTokenMatches(s_weatherKinds, currentToken, output);
            }

            return;
        }

        if (lowerVerb == "locate")
        {
            if (argIndex == 1)
            {
                AddTokenMatches(s_locateKinds, currentToken, output);
            }

            return;
        }

        if (lowerVerb == "god")
        {
            if (argIndex == 1)
            {
                AddTokenMatches(s_toggleValues, currentToken, output);
                AddPlayerMatches(knownPlayers, currentToken, output);
            }
            else if (argIndex == 2 && !string.Equals(parts[1], "on", StringComparison.OrdinalIgnoreCase) && !string.Equals(parts[1], "off", StringComparison.OrdinalIgnoreCase))
            {
                AddTokenMatches(s_toggleValues, currentToken, output);
            }

            return;
        }

        if (lowerVerb == "kill")
        {
            if (argIndex == 1)
            {
                if (StartsWithOrdinalIgnoreCase("monsters", currentToken))
                {
                    output.Add(new CommandSuggestion("monsters", "monsters", string.Empty));
                }

                AddTokenMatches(s_killSelectors, currentToken, output);
                AddPlayerMatches(knownPlayers, currentToken, output);
            }

            return;
        }

        if (lowerVerb == "tp")
        {
            if (argIndex == 1)
            {
                AddPlayerMatches(knownPlayers, currentToken, output);
                if (currentToken.Length == 0 || currentToken[0] == '~')
                {
                    AddUniqueToken(output, "~");
                }
            }
            else if (argIndex == 2)
            {
                AddPlayerMatches(knownPlayers, currentToken, output);
                if (currentToken.Length == 0 || currentToken[0] == '~')
                {
                    AddUniqueToken(output, "~");
                }
            }
            else if (argIndex == 3 && (currentToken.Length == 0 || currentToken[0] == '~'))
            {
                AddUniqueToken(output, "~");
            }

            return;
        }

        if (lowerVerb == "effect")
        {
            if (argIndex == 1)
            {
                AddTokenMatches(s_effectSuggestions, currentToken, output);
                AddPlayerMatches(knownPlayers, currentToken, output);
            }
            else if (argIndex == 2 && (trailingSpace || parts.Length >= 2))
            {
                AddTokenMatches(s_effectSuggestions, currentToken, output);
            }

            return;
        }

        if (lowerVerb == "role")
        {
            if (argIndex == 1)
            {
                AddPlayerMatches(knownPlayers, currentToken, output);
            }
            else if (argIndex == 2)
            {
                AddTokenMatches(s_roleSuggestions, currentToken, output);
            }

            return;
        }

        if (argIndex == 1 && ExpectsPlayerFirstArg(lowerVerb))
        {
            AddPlayerMatches(knownPlayers, currentToken, output);
            return;
        }

        if (argIndex == 2 && (lowerVerb is "tp" or "zone" or "warp"))
        {
            AddPlayerMatches(knownPlayers, currentToken, output);
        }
    }

    private static bool ExpectsPlayerFirstArg(string lowerVerb) => lowerVerb is
        "tp" or "spawn" or "pos" or "give" or "clear" or "gold" or "diamond" or "repair" or "enchant"
        or "heal" or "feed" or "xp" or "level" or "mute" or "unmute" or "kick" or "ban" or "unban"
        or "op" or "deop" or "w" or "whisper" or "pm" or "b" or "block" or "unblock" or "friend"
        or "unfriend" or "ginvite";

    private static void AddTokenMatches(string[] candidates, string prefix, List<CommandSuggestion> output)
    {
        for (int i = 0; i < candidates.Length; i++)
        {
            string candidate = candidates[i];
            if (StartsWithOrdinalIgnoreCase(candidate, prefix))
            {
                output.Add(new CommandSuggestion(candidate, candidate, string.Empty));
            }
        }
    }

    private static void AddPlayerMatches(IReadOnlyList<string> players, string prefix, List<CommandSuggestion> output)
    {
        for (int i = 0; i < players.Count; i++)
        {
            string player = players[i];
            if (player.Length > 0 && StartsWithOrdinalIgnoreCase(player, prefix))
            {
                AddUniqueToken(output, player);
            }
        }

        for (int i = 0; i < s_playerSelectors.Length; i++)
        {
            string selector = s_playerSelectors[i];
            if (StartsWithOrdinalIgnoreCase(selector, prefix))
            {
                AddUniqueToken(output, selector);
            }
        }
    }

    private static void AddUniqueToken(List<CommandSuggestion> output, string token)
    {
        for (int i = 0; i < output.Count; i++)
        {
            if (string.Equals(output[i].Token, token, StringComparison.OrdinalIgnoreCase))
            {
                return;
            }
        }

        output.Add(new CommandSuggestion(token, token, string.Empty));
    }

    private static bool StartsWithOrdinalIgnoreCase(string value, string prefix) =>
        prefix.Length == 0 || value.StartsWith(prefix, StringComparison.OrdinalIgnoreCase);
}
