// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Abstractions.Commands;
using Carbon.Abstractions.Permissions;
using Carbon.Contracts.Social.Commands;
using Microsoft.Extensions.Logging;

namespace Carbon.Host.Lifecycle.Operations;

/// <summary>
/// Interactive dedicated-server <c>stdin</c> command loop (ADR-065). Never started in singleplayer mode and exits
/// silently when <c>stdin</c> hits EOF (Docker, systemd, background services).
/// </summary>
internal sealed class ServerConsoleCommandLoop
{
    private readonly ICommandDispatcher _dispatcher;
    private readonly ICommandAuthorization _authorization;
    private readonly ILogger _logger;
    private readonly TextReader _input;
    private readonly TextWriter _output;

    public ServerConsoleCommandLoop(
        ICommandDispatcher dispatcher,
        ICommandAuthorization authorization,
        ILogger logger,
        TextReader? input = null,
        TextWriter? output = null)
    {
        _dispatcher = dispatcher ?? throw new ArgumentNullException(nameof(dispatcher));
        _authorization = authorization ?? throw new ArgumentNullException(nameof(authorization));
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
        _input = input ?? Console.In;
        _output = output ?? Console.Out;
    }

    /// <summary>Starts the interactive console reader on a dedicated background thread so EOF/ReadLine never blocks shutdown.</summary>
    public Thread StartBackground(CancellationToken cancellationToken)
    {
        Thread thread = new(() => this.RunAsync(cancellationToken).GetAwaiter().GetResult())
        {
            Name = "carbon-console-cmd",
            IsBackground = true,
        };
        thread.Start();
        return thread;
    }

    /// <summary>Runs the console loop until EOF or <paramref name="cancellationToken"/> fires.</summary>
    public async Task RunAsync(CancellationToken cancellationToken)
    {
        try
        {
            while (!cancellationToken.IsCancellationRequested)
            {
                string? line;
                try
                {
                    line = await _input.ReadLineAsync(cancellationToken).ConfigureAwait(false);
                }
                catch (OperationCanceledException)
                {
                    break;
                }
                catch (ObjectDisposedException)
                {
                    break;
                }
                catch (IOException)
                {
                    break;
                }

                if (line is null)
                {
                    // Non-interactive container/daemon stdin EOF: exit cleanly without stopping the host.
                    break;
                }

                string trimmed = line.Trim();
                if (trimmed.Length == 0)
                {
                    continue;
                }

                CompiledRole ownerRole = _authorization.ResolveRole("owner");
                CommandCaller caller = CommandCaller.CreateConsole(ownerRole);
                CommandOutcome outcome = await _dispatcher.ExecuteAsync(caller, trimmed, cancellationToken).ConfigureAwait(false);
                await this.WriteOutcomeAsync(outcome).ConfigureAwait(false);
                if (outcome.AdditionalLines is { Count: > 0 } extra)
                {
                    for (int i = 0; i < extra.Count; i++)
                    {
                        await this.WriteOutcomeAsync(extra[i]).ConfigureAwait(false);
                    }
                }

                outcome.AfterAnswer?.Invoke();
            }
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            if (_logger.IsEnabled(LogLevel.Warning))
            {
                _logger.LogWarning(ex, "Dedicated console loop terminated unexpectedly.");
            }
        }
    }

    private async Task WriteOutcomeAsync(CommandOutcome outcome)
    {
        if (outcome.Code == CommandFeedbackCode.None)
        {
            return;
        }

        string prefix = outcome.IsError ? "ERR" : "OK";
        string argsText = outcome.Args.Length > 0 ? $" [{string.Join(", ", outcome.Args)}]" : string.Empty;
        await _output.WriteLineAsync($"[Console:{prefix}] {outcome.Code}{argsText}").ConfigureAwait(false);
    }
}
