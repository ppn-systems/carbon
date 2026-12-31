// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Carbon.Abstractions.Commands;
using Carbon.Contracts.Social.Commands;
using Carbon.Host.Tests.Fakes;
using FluentAssertions;
using Xunit;

namespace Carbon.Host.Tests;

/// <summary>What the server tells a client of its commands is what it reads (ADR-132).</summary>
public sealed class CommandShapeTests
{
    [Fact]
    public async Task EveryBuiltInShape_IsReadBackAsItWasWritten()
    {
        using CommandHarness harness = new();
        List<string> usages = [];
        foreach (string wire in harness.Dispatcher.BuildCommandTree(harness.Owner))
        {
            CommandTreeWireCodec.TryDecode(wire, out string name, out string[] aliases, out CommandShape? shape, out _)
                .Should().BeTrue();
            shape.Should().NotBeNull($"the shape of /{name} has to be readable");
            CommandTreeWireCodec.Encode(name, aliases, shape!).Should().Be(wire);
            usages.Add(CommandUsageText.Of(name, shape!));
        }

        // /help says the usage of what the server holds; the client derives the same from what it was sent.
        List<string> help = [];
        for (int page = 1; help.Count < usages.Count; page++)
        {
            CommandOutcomeLines(await harness.Dispatcher.ExecuteAsync(harness.Owner, $"/help {page}").ConfigureAwait(true), help);
        }

        usages.Should().BeEquivalentTo(help);
    }

    [Fact]
    public async Task EveryWordAShapeOffers_IsAcceptedByItsCommand()
    {
        List<string> refused = [];
        int offered = 0;
        using CommandHarness treeHarness = new();
        foreach (string wire in treeHarness.Dispatcher.BuildCommandTree(treeHarness.Owner))
        {
            _ = CommandTreeWireCodec.TryDecode(wire, out string name, out _, out CommandShape? shape, out _);
            foreach (CommandForm form in shape!.Forms)
            {
                for (int at = 0; at < form.Arguments.Count; at++)
                {
                    foreach (string word in form.Arguments[at].Words)
                    {
                        offered++;
                        string line = LineWith(name, form, at, word);
                        using CommandHarness harness = new();
                        // Something to cancel, for the word that cancels it.
                        _ = await harness.Dispatcher.ExecuteAsync(harness.Owner, "/stop 60").ConfigureAwait(true);
                        CommandFeedbackCode code = (await harness.Dispatcher.ExecuteAsync(harness.Owner, line).ConfigureAwait(true)).Code;
                        if (code is CommandFeedbackCode.InvalidSyntax or CommandFeedbackCode.InvalidArgument or
                            CommandFeedbackCode.RoleNotFound or CommandFeedbackCode.UnknownCommand)
                        {
                            refused.Add($"{line} => {code}");
                        }
                    }
                }
            }
        }

        offered.Should().BeGreaterThan(30);
        refused.Should().BeEmpty();
    }

    private static void CommandOutcomeLines(CommandOutcome outcome, List<string> usages) =>
        usages.AddRange(outcome.AdditionalLines!.Select(static line => line.Args[0]));

    // The word at its place, what is before it filled in, what may be left out after it left out.
    private static string LineWith(string name, CommandForm form, int at, string word)
    {
        List<string> line = ["/" + name];
        for (int i = 0; i < form.Arguments.Count; i++)
        {
            if (i == at)
            {
                line.Add(word);
            }
            else if (i < at || !form.Arguments[i].IsOptional)
            {
                line.Add(Sample(form.Arguments[i]));
            }
        }

        return string.Join(' ', line);
    }

    private static string Sample(CommandArgument argument) => argument.Words.Count > 0 && argument.Kind == CommandArgumentKind.None
        ? argument.Words[0]
        : argument.Kind switch
        {
            CommandArgumentKind.Player or CommandArgumentKind.Players or CommandArgumentKind.Name or
                CommandArgumentKind.Account or CommandArgumentKind.Targets => "Alice",
            CommandArgumentKind.Item => "iron_sword",
            CommandArgumentKind.Monster => "slime",
            CommandArgumentKind.Effect => "burn",
            CommandArgumentKind.Enchantment => "sharpness",
            CommandArgumentKind.World => "overworld",
            CommandArgumentKind.Destination => "Bob",
            CommandArgumentKind.Place => "RiverVillage",
            CommandArgumentKind.Coordinate or CommandArgumentKind.Number => "1",
            CommandArgumentKind.Text => "hello",
            CommandArgumentKind.None => throw new InvalidOperationException(argument.Name),
            _ => throw new InvalidOperationException(argument.Name),
        };
}
