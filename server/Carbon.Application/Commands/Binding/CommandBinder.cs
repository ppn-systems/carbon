// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Text;
using Carbon.Abstractions.Commands;
using Carbon.Abstractions.Permissions;
using Carbon.Application.Commands.Selectors;
using Carbon.Contracts.Social;
using Carbon.Contracts.Social.Commands;

namespace Carbon.Application.Commands.Binding;

/// <summary>
/// The one place that reads the arguments of a server command (ADR-132 D4): it finds the form that was typed and answers
/// usage, a word too many, a refused value and a console that names no player.
/// </summary>
internal sealed class CommandBinder
{
    private readonly IOnlinePlayerRoster _roster;
    private readonly ICommandAuthorization _authorization;

    public CommandBinder(IOnlinePlayerRoster roster, ICommandAuthorization authorization)
    {
        _roster = roster ?? throw new ArgumentNullException(nameof(roster));
        _authorization = authorization ?? throw new ArgumentNullException(nameof(authorization));
    }

    public CommandBinding Bind(string verb, CommandGrammar grammar, CommandInvocation invocation)
    {
        string[] words = invocation.Args;
        if (words.Length > 0 && grammar.Guard?.Invoke(words[0]) is { } guard &&
            !_authorization.CanExecute(invocation.Caller, guard.Node))
        {
            return CommandBinding.Refused(CommandOutcome.Fail(CommandFeedbackCode.PermissionDenied, guard.Label));
        }

        List<FormMatch> matches = FormMatcher.Match(grammar, words);
        List<CommandForm> committed = KeepCommittedWords(grammar, words, matches);
        if (matches.Count == 0)
        {
            return Syntax(committed.Count > 0 ? Usage(verb, committed) : CommandUsageText.Of(verb, grammar.Shape));
        }

        FormMatch match = this.Choose(grammar, words, matches);
        return this.Read(verb, grammar, invocation, match);
    }

    // A word that a command fixes at a position, such as "set" or "clear", is never read as a value there.
    private static List<CommandForm> KeepCommittedWords(CommandGrammar grammar, string[] words, List<FormMatch> matches)
    {
        List<CommandForm> forms = [];
        for (int i = 0; i < words.Length; i++)
        {
            CommandShape shape = grammar.Shape;
            for (int f = 0; f < grammar.Forms.Count; f++)
            {
                CommandParameter[] form = grammar.Forms[f];
                if (i < form.Length && form[i].IsKeyword && Is(form[i].Words[0], words[i]))
                {
                    forms.Add(shape.Forms[f]);
                }
            }

            if (forms.Count > 0)
            {
                int at = i;
                _ = matches.RemoveAll(m => m.Present.Count <= at || !m.Present[at].IsKeyword || !Is(m.Present[at].Words[0], words[at]));
                break;
            }
        }

        return forms;
    }

    private FormMatch Choose(CommandGrammar grammar, string[] words, List<FormMatch> matches)
    {
        if (grammar.TargetWhenOnline && words.Length > 0)
        {
            bool online = this.IsPlayer(words[0]);
            List<FormMatch> agreeing = matches.FindAll(m => (m.Present.Count > 0 && m.Present[0].IsSelf) == online);
            if (agreeing.Count > 0)
            {
                matches = agreeing;
            }
        }

        foreach (FormMatch match in matches)
        {
            bool fits = true;
            for (int i = 0; i < match.Present.Count && fits; i++)
            {
                fits = this.Fits(match.Present[i], words[i]);
            }

            if (fits)
            {
                return match;
            }
        }

        // Nothing fits: the last way names the most, so its refusal says what is wrong.
        return matches[^1];
    }

    private bool Fits(CommandParameter parameter, string word)
    {
        if (parameter.IsKeyword || Contains(parameter.Words, word))
        {
            return true;
        }

        if (parameter.Kind is CommandArgumentKind.Player or CommandArgumentKind.Players or CommandArgumentKind.Targets)
        {
            return this.IsPlayer(word);
        }

        return parameter.Reader?.Looks(word) ?? true;
    }

    private bool IsPlayer(string word) => TargetSelector.LooksLikeSelector(word) || _roster.TryFindOnlinePlayer(word, out _);

    private CommandBinding Read(string verb, CommandGrammar grammar, CommandInvocation invocation, FormMatch match)
    {
        List<string> self = [];
        bool missingSelf = false;
        foreach (CommandParameter parameter in match.Form)
        {
            if (parameter.IsSelf)
            {
                self.Add(parameter.Name);
                missingSelf |= !match.Present.Contains(parameter);
            }
        }

        CommandForm form = grammar.Shape.Forms[IndexOf(grammar, match.Form)];
        string consoleUsage = CommandUsageText.Of(verb, form, self);
        if (missingSelf && invocation.Caller.IsConsole)
        {
            return CommandBinding.Refused(CommandOutcome.Fail(CommandFeedbackCode.ConsoleRequiresPlayer, consoleUsage));
        }

        ReadContext context = new(invocation, NamesTarget: !missingSelf && self.Count > 0);
        Dictionary<string, (string Word, object? Value)> bound = new(StringComparer.Ordinal);
        bool isRelative = false;
        for (int i = 0; i < match.Present.Count; i++)
        {
            CommandParameter parameter = match.Present[i];
            string word = parameter.Kind == CommandArgumentKind.Text ? Join(invocation.Args, i) : invocation.Args[i];
            object? value = word;
            if (parameter.Reader is { } reader)
            {
                value = reader.Read(word, context);
                if (value is null)
                {
                    return reader.RefusesAsSyntax
                        ? Syntax(consoleUsage)
                        : CommandBinding.Refused(CommandOutcome.Fail(CommandFeedbackCode.InvalidArgument, word, reader.Expected(invocation)));
                }
            }

            isRelative |= value is RelativeCoordinate { IsRelative: true };
            bound[parameter.Name] = (word, value);
        }

        return isRelative && invocation.Caller.IsConsole
            ? CommandBinding.Refused(CommandOutcome.Fail(CommandFeedbackCode.ConsoleRequiresPlayer, consoleUsage))
            : CommandBinding.Bound(new CommandArguments(bound, CommandUsageText.Of(verb, grammar.Shape), consoleUsage));
    }

    private static int IndexOf(CommandGrammar grammar, CommandParameter[] form)
    {
        int index = 0;
        while (!ReferenceEquals(grammar.Forms[index], form))
        {
            index++;
        }

        return index;
    }

    private static CommandBinding Syntax(string usage) =>
        CommandBinding.Refused(CommandOutcome.Fail(CommandFeedbackCode.InvalidSyntax, usage));

    private static string Usage(string verb, List<CommandForm> forms) => CommandUsageText.Of(verb, new CommandShape(forms));

    private static bool Is(string word, string typed) => string.Equals(word, typed, StringComparison.OrdinalIgnoreCase);

    private static bool Contains(IReadOnlyList<string> words, string typed)
    {
        for (int i = 0; i < words.Count; i++)
        {
            if (Is(words[i], typed))
            {
                return true;
            }
        }

        return false;
    }

    private static string Join(string[] words, int from)
    {
        StringBuilder text = new(words[from]);
        for (int i = from + 1; i < words.Length; i++)
        {
            _ = text.Append(' ').Append(words[i]);
        }

        return text.ToString();
    }
}
