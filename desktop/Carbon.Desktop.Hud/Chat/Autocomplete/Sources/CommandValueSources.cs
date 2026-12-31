// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Contracts.Social.Commands;
using Carbon.Maps.Landmarks;

namespace Carbon.Desktop.Hud.Chat.Autocomplete.Sources;

/// <summary>Gives each kind of argument its source (ADR-132).</summary>
internal static class CommandValueSources
{
    private static readonly string[] s_selectors = ["@s", "@p", "@a", "@r"];
    private static readonly string[] s_singleSelectors = ["@s", "@p", "@r"];
    private static readonly string[] s_entitySelectors = ["@e", "@e[type=monster]", "@e[type=monster,r=20]", "@e[type=!player]"];

    public static ICommandValueSource For(CommandArgumentKind kind, in CommandCompletionContext context)
    {
        WordListSource players = new(context.Players);
        return kind switch
        {
            CommandArgumentKind.Player => new CompositeSource(players, new WordListSource(s_singleSelectors)),
            CommandArgumentKind.Players => new CompositeSource(players, new WordListSource(s_selectors)),
            CommandArgumentKind.Name => players,
            CommandArgumentKind.Targets => new CompositeSource(
                new WordListSource(s_entitySelectors), players, new WordListSource(s_selectors)),
            CommandArgumentKind.Destination => new CompositeSource(
                new WordListSource(context.Worlds), players, new WordListSource(s_singleSelectors)),
            CommandArgumentKind.Item => new WordListSource(context.Items),
            CommandArgumentKind.Monster => new WordListSource(context.Monsters),
            CommandArgumentKind.Effect => new WordListSource(context.StatusEffects),
            CommandArgumentKind.Enchantment => new WordListSource(context.Enchantments),
            CommandArgumentKind.World => new WordListSource(context.Worlds),
            CommandArgumentKind.Place => new WordListSource(PlaceNames.All),
            CommandArgumentKind.Coordinate => new CoordinateSource(),
            CommandArgumentKind.Number => new NumberSource(),
            CommandArgumentKind.Account or CommandArgumentKind.Text or CommandArgumentKind.None => new FreeWordSource(),
            _ => new FreeWordSource(),
        };
    }
}
