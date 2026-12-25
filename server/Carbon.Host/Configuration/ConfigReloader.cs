// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Infrastructure.Config;
using Microsoft.Extensions.Logging;

namespace Carbon.Host.Configuration;

/// <summary>Reloads the config for the file watcher and <c>/reload</c> alike, and puts the answer in the log.</summary>
internal sealed class ConfigReloader
{
    private readonly GameConfigStore _config;
    private readonly ILogger _logger;

    /// <summary>Initializes a new instance of the <see cref="ConfigReloader"/> class.</summary>
    public ConfigReloader(GameConfigStore config, ILogger logger)
    {
        _config = config ?? throw new ArgumentNullException(nameof(config));
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
    }

    /// <summary>Reloads once.</summary>
    /// <returns>The store's answer.</returns>
    public ConfigReloadResult Reload()
    {
        ConfigReloadResult result = _config.Reload();
        if (result.Refusal is { } refusal)
        {
            _logger.LogError(
                "Config reload refused, {File}: {Reason} Manifest v{Version} stays.",
                refusal.File,
                refusal.Reason,
                result.Outcome.ManifestVersion);
        }

        OperatorOverlayLog.Write(_config, _logger);
        foreach (Exception fault in result.Faults)
        {
            _logger.LogError(fault, "A reloaded part of the config failed to take over; the server goes on.");
        }

        return result;
    }
}
