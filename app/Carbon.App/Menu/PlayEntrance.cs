// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Threading.Tasks;
using Carbon.App.Abstractions.Identity;

namespace Carbon.App.Menu;

/// <summary>
/// How the player gets into a world and back out of it: where they play, the sign-in they use, the hero they enter with and
/// what the next screen has to tell about it.
/// </summary>
internal sealed class PlayEntrance(
    IAuthenticationGateway gateway,
    PlayTarget target,
    RememberedSignIns signIns,
    HeroWorldEntry hero,
    MenuNotice notice,
    LocalWorlds worlds)
{
    /// <summary>Gets what signs the player in and out.</summary>
    public IAuthenticationGateway Gateway { get; } = gateway ?? throw new ArgumentNullException(nameof(gateway));

    /// <summary>Gets where the player plays: the chosen server or the local world.</summary>
    public PlayTarget Target { get; } = target ?? throw new ArgumentNullException(nameof(target));

    /// <summary>Gets the sign-ins remembered per server.</summary>
    public RememberedSignIns SignIns { get; } = signIns ?? throw new ArgumentNullException(nameof(signIns));

    /// <summary>Gets the way into the world with the saved hero.</summary>
    public HeroWorldEntry Hero { get; } = hero ?? throw new ArgumentNullException(nameof(hero));

    /// <summary>Gets what the next screen has to tell the player.</summary>
    public MenuNotice Notice { get; } = notice ?? throw new ArgumentNullException(nameof(notice));

    /// <summary>
    /// Gets the sign-in being ended behind a screen that was left; the next one waits for it, so it cannot be ended too.
    /// </summary>
    internal Task Leaving { get; private set; } = Task.CompletedTask;

    /// <summary>Signs out once <paramref name="pending"/>, the cancelled sign-in or world entry, has stopped.</summary>
    internal void EndSignIn(Task pending) => this.Leaving = this.EndSignInAsync(Task.WhenAll(this.Leaving, pending));

    private async Task EndSignInAsync(Task pending)
    {
        await pending.ConfigureAwait(ConfigureAwaitOptions.SuppressThrowing);
        try
        {
            await this.Gateway.LogoutAsync().ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            await Console.Error.WriteLineAsync($"[Auth] Sign-out after leaving failed: {ex.Message}").ConfigureAwait(false);
        }
    }

    /// <summary>Disconnects the active game session cleanly, stopping the local sidecar if running in singleplayer.</summary>
    public async Task ReturnToTitleAsync()
    {
        try
        {
            await this.Gateway.LogoutAsync().ConfigureAwait(false);
        }
        finally
        {
            if (this.Target.IsOwnWorld || worlds.Host?.IsRunning == true)
            {
                await worlds.StopAsync().ConfigureAwait(false);
                this.Target.LeaveLocalWorld();
            }
        }
    }
}
