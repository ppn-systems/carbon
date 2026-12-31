// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;
using System.Globalization;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Abstractions.Commands;
using Carbon.Abstractions.Modding;
using Carbon.Abstractions.Permissions;
using Carbon.Application.Commands.Binding;
using Carbon.Configuration.Modding;
using Carbon.Contracts.Social.Commands;

namespace Carbon.Application.Commands.BuiltIn;

/// <summary>
/// Built-in <c>/mods</c> inspection slash command handler reading from <see cref="IModCatalog"/> (ADR-069).
/// </summary>
public sealed class ModInspectionCommands
{
    private readonly IModCatalog? _modCatalog;

    /// <summary>Initializes a new instance of the <see cref="ModInspectionCommands"/> class.</summary>
    public ModInspectionCommands(IModCatalog? modCatalog) => _modCatalog = modCatalog;

    /// <summary>Creates the built-in <c>/mods</c> slash command.</summary>
    internal IReadOnlyList<ISlashCommand> CreateCommands(CommandBinder binder) =>
    [
        new BuiltInSlashCommand(binder, "mods", CommandPermissions.Mods, CommandGrammar.Bare, this.ExecuteModsListAsync),
    ];

    private Task<CommandOutcome> ExecuteModsListAsync(CommandInvocation invocation, CommandArguments arguments, CancellationToken ct)
    {
        IReadOnlyList<ModPack> mods = _modCatalog?.LoadedMods ?? [];
        if (mods.Count == 0)
        {
            return Task.FromResult(CommandOutcome.Ok(CommandFeedbackCode.ModList, "0", string.Empty));
        }

        string[] formatted = new string[mods.Count];
        for (int i = 0; i < mods.Count; i++)
        {
            ModManifest m = mods[i].Manifest;
            formatted[i] = $"{m.Id}@{m.Version}";
        }

        return Task.FromResult(CommandOutcome.Ok(
            CommandFeedbackCode.ModList,
            mods.Count.ToString(CultureInfo.InvariantCulture),
            string.Join(", ", formatted)));
    }
}
