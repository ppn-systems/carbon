// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using Carbon.Abstractions.Commands;
using Carbon.Abstractions.Permissions;
using Carbon.Contracts.Social.Commands;
using Carbon.Host.Tests.Fakes;
using FluentAssertions;
using Xunit;

namespace Carbon.Host.Tests;

/// <summary>
/// Every built-in command with the forms it takes and what it answers to a missing, a wrong and a surplus word, from a
/// player and from the console (ADR-132). A row is <c>who line =&gt; answer | requests to the world</c>; <c>p</c> is an
/// owner who is in the world, <c>g</c> a plain player, <c>c</c> the console.
/// </summary>
public sealed class CommandArgumentTableTests
{
    private const string TableFile = "CommandArgumentTable.txt";

    [Fact]
    public async Task EveryBuiltInCommand_AnswersItsArgumentsAsTheTableSays()
    {
        string[] rows = await File.ReadAllLinesAsync(Path.Combine(AppContext.BaseDirectory, TableFile)).ConfigureAwait(true);
        List<string> expected = [];
        List<string> actual = [];
        foreach (string row in rows)
        {
            if (row.Length == 0 || row[0] == '#')
            {
                continue;
            }

            string input = row[..row.IndexOf(" => ", StringComparison.Ordinal)];
            expected.Add(row);
            actual.Add(input + " => " + await RunAsync(input[0], input[2..]).ConfigureAwait(true));
        }

        string dump = Environment.GetEnvironmentVariable("CARBON_DUMP_COMMAND_TABLE") ?? string.Empty;
        if (dump.Length > 0)
        {
            await File.WriteAllLinesAsync(dump, actual).ConfigureAwait(true);
        }

        actual.Should().Equal(expected);
    }

    private static async Task<string> RunAsync(char who, string line)
    {
        using CommandHarness harness = new();
        CommandCaller caller = who switch
        {
            'c' => harness.Console,
            'g' => harness.Guest,
            _ => harness.Owner,
        };
        CommandOutcome outcome = await harness.Dispatcher.ExecuteAsync(caller, line).ConfigureAwait(true);

        StringBuilder text = new(Describe(outcome));
        foreach (string effect in harness.Effects)
        {
            _ = text.Append(" | ").Append(effect);
        }

        return text.ToString();
    }

    private static string Describe(CommandOutcome outcome)
    {
        // The lines of /help are the usage of each command; the table of the commands below covers those.
        string args = outcome.Code == CommandFeedbackCode.HelpEntry ? "…" : string.Join(';', outcome.Args ?? []);
        string text = $"{outcome.Code}{(outcome.IsError ? "!" : string.Empty)}({args})";
        return outcome.AdditionalLines is { Count: > 0 } more
            ? text + " +" + string.Join(" +", more.Select(Describe))
            : text;
    }
}
