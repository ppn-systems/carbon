// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;
using System.Globalization;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Abstractions.Commands;
using Carbon.Abstractions.Modding;
using Carbon.Abstractions.Permissions;
using Carbon.Configuration.Modding;
using Carbon.Contracts.Social;

namespace Carbon.Application.Commands.Handlers;

/// <summary>
/// Built-in <c>/mods</c> inspection slash command handler reading from <see cref="IModPackCatalog"/> (ADR-069).
/// </summary>
public sealed class ModInspectionCommands
{
    private readonly IModPackCatalog? _modCatalog;

    /// <summary>Initializes a new instance of the <see cref="ModInspectionCommands"/> class.</summary>
    public ModInspectionCommands(IModPackCatalog? modCatalog) => _modCatalog = modCatalog;

    /// <summary>Creates the built-in <c>/mods</c> slash command.</summary>
    public List<ISlashCommand> CreateCommands() =>
    [
        new DelegateSlashCommand(new CommandDescriptor("mods", [], "/mods", CommandPermissions.Mods), this.ExecuteModsListAsync),
    ];

    private Task<CommandOutcome> ExecuteModsListAsync(CommandInvocation invocation, CancellationToken ct)
    {
        _ = ct;
        _ = invocation;
        IReadOnlyList<ModPackEntry> mods = _modCatalog?.LoadedMods ?? [];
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
