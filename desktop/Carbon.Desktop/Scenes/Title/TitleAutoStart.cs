// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Threading.Tasks;
using Carbon.Graphics.Scenes.Abstractions;
using Carbon.Graphics.Scenes.Base;

namespace Carbon.Desktop.Scenes.Title;

/// <summary>
/// What the client does by itself, once, at the title: the scene of a capture, or the automatic sign-in and what its end
/// leads to.
/// </summary>
/// <param name="autoLogin">Whether the client signs in by itself.</param>
/// <param name="signIn">Signs in.</param>
/// <param name="capture">Starts a capture.</param>
/// <param name="enterWorld">Goes into the world once signed in.</param>
internal sealed class TitleAutoStart(bool autoLogin, Func<Task> signIn, TitleCapture capture, Action<SceneContext> enterWorld)
{
    private Task? _pending;
    private bool _started;

    /// <summary>Gets whether a sign-in is running.</summary>
    public bool IsSigningIn => _pending is not null;

    /// <summary>
    /// Starts what there is to start, the first time only. Returns the scene a capture switches to, or
    /// <see langword="null"/>.
    /// </summary>
    public Func<GameScene>? Start()
    {
        if (_started)
        {
            return null;
        }

        _started = true;
        if (capture(out Func<GameScene>? scene))
        {
            return scene;
        }

        if (autoLogin)
        {
            _pending = signIn();
        }

        return null;
    }

    /// <summary>Takes the sign-in that has ended, going into the world when it succeeded.</summary>
    public TitleSignIn Poll(SceneContext context)
    {
        if (_pending is not { IsCompleted: true } ended)
        {
            return TitleSignIn.None;
        }

        _pending = null;
        try
        {
            ended.GetAwaiter().GetResult();
            enterWorld(context);
            return TitleSignIn.Entered;
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            Console.Error.WriteLine($"[Auth] Automatic sign-in failed: {ex.Message}");
            return TitleSignIn.Failed;
        }
    }
}
