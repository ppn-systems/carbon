// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using Carbon.Desktop.Abstractions.Chat;
using Carbon.Desktop.Abstractions.Localization;

namespace Carbon.Desktop.Hud.Chat.Autocomplete;

/// <summary>
/// Produces zero-LINQ, low-allocation Brigadier-style command and argument completions from synced
/// <see cref="CommandTreeEntry"/> metadata, <see cref="LocalChatCommandCatalog"/>, and known player names (ADR-065).
/// </summary>
internal static class CommandSuggestionProvider
{
    private static readonly string[] s_timeSubcommands = ["query", "set", "add", "freeze"];
    private static readonly string[] s_timePresets = ["day", "noon", "sunset", "night", "midnight"];
    private static readonly string[] s_weatherKinds = ["clear", "rain", "thunder"];
    private static readonly string[] s_toggleValues = ["on", "off"];
    private static readonly string[] s_roleSuggestions = ["player", "moderator", "event_host", "gm", "admin", "owner"];
    private static readonly string[] s_playerSelectors = ["@s", "@p", "@a", "@r"];
    private static readonly string[] s_singleTargetSelectors = ["@s", "@p", "@r"];
    private static readonly string[] s_killSelectors = ["@e", "@e[type=monster]", "@e[type=monster,r=20]", "@e[type=!player]"];

    /// <summary>Populates <paramref name="output"/> with matching completions and sets <paramref name="syntaxHint"/>.</summary>
    internal static void Populate(
        string input,
        IReadOnlyList<CommandTreeEntry> serverCommands,
        IReadOnlyList<string> knownPlayers,
        List<CommandSuggestion> output,
        out string syntaxHint) =>
        Populate(
            input,
            serverCommands,
            new CommandCompletionContext(knownPlayers ?? [], [], [], [], [], []),
            output,
            out syntaxHint);

    /// <summary>
    /// Populates <paramref name="output"/> with matching completions from <paramref name="context"/> and sets
    /// <paramref name="syntaxHint"/>.
    /// </summary>
    internal static void Populate(
        string input,
        IReadOnlyList<CommandTreeEntry> serverCommands,
        in CommandCompletionContext context,
        List<CommandSuggestion> output,
        out string syntaxHint)
    {
        ArgumentNullException.ThrowIfNull(serverCommands);
        ArgumentNullException.ThrowIfNull(output);
        output.Clear();
        syntaxHint = string.Empty;

        if (string.IsNullOrEmpty(input) || input[0] != '/')
        {
            return;
        }

        ReadOnlySpan<char> body = input.AsSpan(1);
        bool trailingSpace = body.Length > 0 && body[^1] == ' ';

        (int Start, int Length) slice0 = default;
        (int Start, int Length) slice1 = default;
        (int Start, int Length) lastSlice = default;
        int tokenCount = 0;

        int cursor = 0;
        while (TryReadNextToken(body, ref cursor, out int start, out int length))
        {
            if (tokenCount == 0)
            {
                slice0 = (start, length);
            }
            else if (tokenCount == 1)
            {
                slice1 = (start, length);
            }

            lastSlice = (start, length);
            tokenCount++;
        }

        ReadOnlySpan<char> token0 = slice0.Length > 0 ? body.Slice(slice0.Start, slice0.Length) : default;
        ReadOnlySpan<char> token1 = slice1.Length > 0 ? body.Slice(slice1.Start, slice1.Length) : default;
        ReadOnlySpan<char> lastToken = lastSlice.Length > 0 ? body.Slice(lastSlice.Start, lastSlice.Length) : default;

        // Case 1: completing the command verb immediately after '/'.
        if (tokenCount == 0 || (tokenCount == 1 && !trailingSpace))
        {
            ReadOnlySpan<char> prefix = tokenCount == 1 ? token0 : default;
            PopulateVerbs(prefix, serverCommands, output);
            return;
        }

        // Case 2: verb finished; completing argument #argIndex (1-based).
        int argIndex = trailingSpace ? tokenCount : tokenCount - 1;
        ReadOnlySpan<char> currentToken = trailingSpace ? default : lastToken;

        ReadOnlySpan<char> canonicalVerb = ResolveCanonicalVerb(token0, serverCommands, out string matchedSyntax);
        syntaxHint = matchedSyntax;
        if (canonicalVerb.IsEmpty)
        {
            return;
        }

        PopulateArguments(canonicalVerb, argIndex, tokenCount, token1, trailingSpace, currentToken, in context, output);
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

    private static bool TryReadNextToken(ReadOnlySpan<char> source, ref int index, out int start, out int length)
    {
        while (index < source.Length && source[index] == ' ')
        {
            index++;
        }

        if (index >= source.Length)
        {
            start = 0;
            length = 0;
            return false;
        }

        start = index;
        while (index < source.Length && source[index] != ' ')
        {
            index++;
        }

        length = index - start;
        return true;
    }

    private static void PopulateVerbs(ReadOnlySpan<char> prefix, IReadOnlyList<CommandTreeEntry> serverCommands, List<CommandSuggestion> output)
    {
        for (int i = 0; i < serverCommands.Count; i++)
        {
            CommandTreeEntry entry = serverCommands[i];
            if (StartsWithOrdinalIgnoreCase(entry.Name.AsSpan(), prefix))
            {
                AddUniqueVerb(output, entry.Name, entry.DisplayText, entry.ArgsHint);
            }

            for (int a = 0; a < entry.Aliases.Length; a++)
            {
                string alias = entry.Aliases[a];
                if (alias.Length > 0 && StartsWithOrdinalIgnoreCase(alias.AsSpan(), prefix))
                {
                    AddUniqueVerb(output, alias, "/" + alias, entry.ArgsHint);
                }
            }
        }

        IReadOnlyList<LocalChatCommandDefinition> localCommands = LocalChatCommandCatalog.All;
        for (int i = 0; i < localCommands.Count; i++)
        {
            LocalChatCommandDefinition spec = localCommands[i];
            if (StartsWithOrdinalIgnoreCase(spec.Verb.AsSpan(), prefix))
            {
                string argsHint = CommandTreeEntry.StripLeadingVerb(spec.Verb.AsSpan(), GameText.Get(spec.SyntaxKey));
                AddUniqueVerb(output, spec.Verb, "/" + spec.Verb, argsHint);
            }
        }

        output.Sort(static (a, b) => string.Compare(a.Token, b.Token, StringComparison.OrdinalIgnoreCase));
    }

    private static void AddUniqueVerb(List<CommandSuggestion> output, string verb, string display, string argsHint)
    {
        for (int i = 0; i < output.Count; i++)
        {
            if (string.Equals(output[i].Token, verb, StringComparison.OrdinalIgnoreCase))
            {
                return;
            }
        }

        output.Add(new CommandSuggestion(verb, display, argsHint));
    }

    private static ReadOnlySpan<char> ResolveCanonicalVerb(ReadOnlySpan<char> typedVerb, IReadOnlyList<CommandTreeEntry> serverCommands, out string syntaxHint)
    {
        for (int i = 0; i < serverCommands.Count; i++)
        {
            CommandTreeEntry entry = serverCommands[i];
            if (typedVerb.Equals(entry.Name.AsSpan(), StringComparison.OrdinalIgnoreCase))
            {
                syntaxHint = entry.Syntax;
                return entry.Name.AsSpan();
            }

            for (int a = 0; a < entry.Aliases.Length; a++)
            {
                if (typedVerb.Equals(entry.Aliases[a].AsSpan(), StringComparison.OrdinalIgnoreCase))
                {
                    syntaxHint = entry.Syntax;
                    return entry.Name.AsSpan();
                }
            }
        }

        if (LocalChatCommandCatalog.TryFind(typedVerb, out LocalChatCommandDefinition spec))
        {
            syntaxHint = GameText.Get(spec.SyntaxKey);
            return spec.Verb.AsSpan();
        }

        syntaxHint = string.Empty;
        return default;
    }

    private static void PopulateArguments(
        ReadOnlySpan<char> verb,
        int argIndex,
        int tokenCount,
        ReadOnlySpan<char> arg1Token,
        bool trailingSpace,
        ReadOnlySpan<char> currentToken,
        in CommandCompletionContext context,
        List<CommandSuggestion> output)
    {
        if (verb.Equals("time", StringComparison.OrdinalIgnoreCase))
        {
            if (argIndex == 1)
            {
                AddTokenMatches(s_timeSubcommands, currentToken, output);
            }
            else if (argIndex == 2 && tokenCount >= 2)
            {
                if (arg1Token.Equals("set", StringComparison.OrdinalIgnoreCase))
                {
                    AddTokenMatches(s_timePresets, currentToken, output);
                }
                else if (arg1Token.Equals("freeze", StringComparison.OrdinalIgnoreCase))
                {
                    AddTokenMatches(s_toggleValues, currentToken, output);
                }
            }

            return;
        }

        if (verb.Equals("weather", StringComparison.OrdinalIgnoreCase))
        {
            if (argIndex == 1)
            {
                AddTokenMatches(s_weatherKinds, currentToken, output);
            }

            return;
        }

        if (verb.Equals("locate", StringComparison.OrdinalIgnoreCase))
        {
            if (argIndex == 1)
            {
                AddTokenMatches(CommandArgumentCatalog.LocateTargets, currentToken, output);
            }

            return;
        }

        if (verb.Equals("god", StringComparison.OrdinalIgnoreCase))
        {
            if (argIndex == 1)
            {
                AddTokenMatches(s_toggleValues, currentToken, output);
                AddPlayerMatches(context.Players, currentToken, output);
            }
            else if (argIndex == 2 &&
                     !arg1Token.Equals("on", StringComparison.OrdinalIgnoreCase) &&
                     !arg1Token.Equals("off", StringComparison.OrdinalIgnoreCase))
            {
                AddTokenMatches(s_toggleValues, currentToken, output);
            }

            return;
        }

        if (verb.Equals("kill", StringComparison.OrdinalIgnoreCase))
        {
            if (argIndex == 1)
            {
                if (StartsWithOrdinalIgnoreCase("monsters", currentToken))
                {
                    output.Add(new CommandSuggestion("monsters", "monsters", string.Empty));
                }

                AddTokenMatches(s_killSelectors, currentToken, output);
                AddPlayerMatches(context.Players, currentToken, output);
            }

            return;
        }

        if (verb.Equals("tp", StringComparison.OrdinalIgnoreCase))
        {
            if (argIndex is 1 or 2)
            {
                AddListMatches(context.Worlds, currentToken, output);
                AddPlayerMatches(context.Players, currentToken, output);
                if (currentToken.IsEmpty || currentToken[0] == '~')
                {
                    AddUniqueToken(output, "~");
                }
            }
            else if (argIndex == 3 && (currentToken.IsEmpty || currentToken[0] == '~'))
            {
                AddUniqueToken(output, "~");
            }

            return;
        }

        if (verb.Equals("zone", StringComparison.OrdinalIgnoreCase) || verb.Equals("warp", StringComparison.OrdinalIgnoreCase))
        {
            if (argIndex == 1)
            {
                AddListMatches(context.Worlds, currentToken, output);
            }
            else if (argIndex == 2)
            {
                AddPlayerMatches(context.Players, currentToken, output);
            }

            return;
        }

        if (verb.Equals("summon", StringComparison.OrdinalIgnoreCase))
        {
            if (argIndex == 1)
            {
                AddListMatches(context.Monsters, currentToken, output);
            }
            else if (argIndex is 2 or 3 && (currentToken.IsEmpty || currentToken[0] == '~'))
            {
                AddUniqueToken(output, "~");
            }

            return;
        }

        if (verb.Equals("give", StringComparison.OrdinalIgnoreCase))
        {
            if (argIndex == 1)
            {
                AddListMatches(context.Items, currentToken, output);
                AddPlayerMatches(context.Players, currentToken, output);
            }
            else if (argIndex == 2 && !ContainsIgnoreCase(context.Items, arg1Token))
            {
                AddListMatches(context.Items, currentToken, output);
            }

            return;
        }

        if (verb.Equals("effect", StringComparison.OrdinalIgnoreCase))
        {
            if (argIndex == 1)
            {
                if (StartsWithOrdinalIgnoreCase("clear", currentToken))
                {
                    AddUniqueToken(output, "clear");
                }

                AddListMatches(context.StatusEffects, currentToken, output);
                AddPlayerMatches(context.Players, currentToken, output);
            }
            else if (argIndex == 2 && (trailingSpace || tokenCount >= 2))
            {
                if (arg1Token.Equals("clear", StringComparison.OrdinalIgnoreCase))
                {
                    AddPlayerMatches(context.Players, currentToken, output);
                }
                else if (!ContainsIgnoreCase(context.StatusEffects, arg1Token))
                {
                    if (StartsWithOrdinalIgnoreCase("clear", currentToken))
                    {
                        AddUniqueToken(output, "clear");
                    }

                    AddListMatches(context.StatusEffects, currentToken, output);
                }
            }

            return;
        }

        if (verb.Equals("enchant", StringComparison.OrdinalIgnoreCase))
        {
            if (argIndex == 1)
            {
                AddListMatches(context.Enchantments, currentToken, output);
                AddPlayerMatches(context.Players, currentToken, output);
            }
            else if (argIndex == 2 && !ContainsIgnoreCase(context.Enchantments, arg1Token))
            {
                AddListMatches(context.Enchantments, currentToken, output);
            }

            return;
        }

        if (verb.Equals("role", StringComparison.OrdinalIgnoreCase))
        {
            if (argIndex == 1)
            {
                AddPlayerMatches(context.Players, currentToken, output, allowAllSelector: false);
            }
            else if (argIndex == 2)
            {
                AddTokenMatches(s_roleSuggestions, currentToken, output);
            }

            return;
        }

        if (verb.Equals("unban", StringComparison.OrdinalIgnoreCase))
        {
            return;
        }

        if (argIndex == 1 && IsSingleAccountTargetVerb(verb))
        {
            AddPlayerMatches(context.Players, currentToken, output, allowAllSelector: false);
            return;
        }

        if (argIndex == 1 && ExpectsPlayerFirstArg(verb))
        {
            AddPlayerMatches(context.Players, currentToken, output);
        }
    }

    private static bool IsSingleAccountTargetVerb(ReadOnlySpan<char> verb) =>
        verb.Equals("ban", StringComparison.OrdinalIgnoreCase) ||
        verb.Equals("op", StringComparison.OrdinalIgnoreCase) ||
        verb.Equals("deop", StringComparison.OrdinalIgnoreCase);

    private static bool ExpectsPlayerFirstArg(ReadOnlySpan<char> verb)
    {
        if (LocalChatCommandCatalog.TryFind(verb, out LocalChatCommandDefinition localSpec))
        {
            return localSpec.ExpectsPlayerFirstArg;
        }

        return verb.Equals("tp", StringComparison.OrdinalIgnoreCase) ||
               verb.Equals("spawn", StringComparison.OrdinalIgnoreCase) ||
               verb.Equals("pos", StringComparison.OrdinalIgnoreCase) ||
               verb.Equals("give", StringComparison.OrdinalIgnoreCase) ||
               verb.Equals("clear", StringComparison.OrdinalIgnoreCase) ||
               verb.Equals("gold", StringComparison.OrdinalIgnoreCase) ||
               verb.Equals("diamond", StringComparison.OrdinalIgnoreCase) ||
               verb.Equals("repair", StringComparison.OrdinalIgnoreCase) ||
               verb.Equals("enchant", StringComparison.OrdinalIgnoreCase) ||
               verb.Equals("heal", StringComparison.OrdinalIgnoreCase) ||
               verb.Equals("feed", StringComparison.OrdinalIgnoreCase) ||
               verb.Equals("xp", StringComparison.OrdinalIgnoreCase) ||
               verb.Equals("level", StringComparison.OrdinalIgnoreCase) ||
               verb.Equals("mute", StringComparison.OrdinalIgnoreCase) ||
               verb.Equals("unmute", StringComparison.OrdinalIgnoreCase) ||
               verb.Equals("kick", StringComparison.OrdinalIgnoreCase) ||
               verb.Equals("ban", StringComparison.OrdinalIgnoreCase) ||
               verb.Equals("op", StringComparison.OrdinalIgnoreCase) ||
               verb.Equals("deop", StringComparison.OrdinalIgnoreCase);
    }

    private static void AddTokenMatches(string[] candidates, ReadOnlySpan<char> prefix, List<CommandSuggestion> output)
    {
        for (int i = 0; i < candidates.Length; i++)
        {
            string candidate = candidates[i];
            if (StartsWithOrdinalIgnoreCase(candidate.AsSpan(), prefix))
            {
                AddUniqueToken(output, candidate);
            }
        }
    }

    private static void AddListMatches(IReadOnlyList<string> candidates, ReadOnlySpan<char> prefix, List<CommandSuggestion> output)
    {
        for (int i = 0; i < candidates.Count; i++)
        {
            string candidate = candidates[i];
            if (candidate.Length > 0 && StartsWithOrdinalIgnoreCase(candidate.AsSpan(), prefix))
            {
                AddUniqueToken(output, candidate);
            }
        }
    }

    private static bool ContainsIgnoreCase(IReadOnlyList<string> candidates, ReadOnlySpan<char> value)
    {
        if (value.IsEmpty)
        {
            return false;
        }

        for (int i = 0; i < candidates.Count; i++)
        {
            if (value.Equals(candidates[i].AsSpan(), StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }
        }

        return false;
    }

    private static void AddPlayerMatches(
        IReadOnlyList<string> players,
        ReadOnlySpan<char> prefix,
        List<CommandSuggestion> output,
        bool allowAllSelector = true,
        bool includeSelectors = true)
    {
        for (int i = 0; i < players.Count; i++)
        {
            string player = players[i];
            if (player.Length > 0 && StartsWithOrdinalIgnoreCase(player.AsSpan(), prefix))
            {
                AddUniqueToken(output, player);
            }
        }

        if (!includeSelectors)
        {
            return;
        }

        string[] selectors = allowAllSelector ? s_playerSelectors : s_singleTargetSelectors;
        for (int i = 0; i < selectors.Length; i++)
        {
            string selector = selectors[i];
            if (StartsWithOrdinalIgnoreCase(selector.AsSpan(), prefix))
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

    private static bool StartsWithOrdinalIgnoreCase(ReadOnlySpan<char> value, ReadOnlySpan<char> prefix) =>
        prefix.IsEmpty || value.StartsWith(prefix, StringComparison.OrdinalIgnoreCase);
}
