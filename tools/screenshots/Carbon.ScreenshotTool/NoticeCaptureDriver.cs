// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Contracts.Items;
using Carbon.Desktop.Abstractions.Session;
using Carbon.Desktop.Abstractions.World.Smelting;
using Carbon.Items.Catalog;

namespace Carbon.ScreenshotTool;

/// <summary>
/// Screenshot driver for notices (<c>CARBON_CAPTURE_STEPS</c>), with REAL requests the server answers:
/// <c>furnace-take</c> takes the ingots and then the ore out of the open furnace, <c>craft:N</c> asks for recipe
/// <c>N</c>, and <c>bag-full</c> drops the first bag stack and takes the worn helmet off into its place.
/// </summary>
/// <param name="session">World session.</param>
internal sealed class NoticeCaptureDriver(IWorldSession session)
{
    private const int FirstFrame = 60;
    private const int FramesBetweenSteps = 10;
    private const int FramesToSettle = 40;
    private const int GiveUpFrame = 900;

    private readonly string _steps = Environment.GetEnvironmentVariable("CARBON_CAPTURE_STEPS") ?? string.Empty;
    private int _next = FirstFrame;
    private int _step;
    private int _doneFrame = -1;

    /// <summary>Gets whether a capture should wait for the steps (up to a safety frame).</summary>
    /// <param name="frame">Rendered frame count.</param>
    /// <returns><see langword="true"/> until the last step has had time to show.</returns>
    public bool IsCaptureWaiting(int frame) => _steps.Length > 0 && frame < GiveUpFrame && (_doneFrame < 0 || frame < _doneFrame + FramesToSettle);

    /// <summary>Gets what the driver was asked to do and has not, or <see langword="null"/>.</summary>
    public string? Failure => _steps.Length > 0 && _doneFrame < 0 ? $"the notice of '{_steps}'" : null;

    /// <summary>Advances the driver one frame.</summary>
    /// <param name="frame">Rendered frame count.</param>
    public void Update(int frame)
    {
        if (_steps.Length == 0 || _doneFrame >= 0 || frame < _next)
        {
            return;
        }

        _next = frame + FramesBetweenSteps;
        bool done = _steps switch
        {
            "furnace-take" => this.TakeFromFurnace(),
            "bag-full" => this.FillBagAroundADrop(),
            _ => this.Craft(),
        };
        if (done)
        {
            _doneFrame = frame;
            Console.WriteLine($"[Steps] {_steps} done");
        }
    }

    private bool TakeFromFurnace()
    {
        if (session.Smelting.Active is not FurnaceView furnace)
        {
            return false;
        }

        if (_step++ == 0)
        {
            _ = session.Smelting.TryTake(FurnaceSlot.Output, furnace.OutputItemId);
            return false;
        }

        _ = session.Smelting.TryTake(FurnaceSlot.Input, furnace.InputItemId);
        return true;
    }

    private bool FillBagAroundADrop()
    {
        if (_step++ == 0)
        {
            _ = session.Bag.TryDropInventoryItem(0, 1);
            return false;
        }

        _ = session.Bag.TryMoveInventorySlot(PlayerInventoryLayout.HeadSlot, 0);
        return true;
    }

    private bool Craft()
    {
        if (_steps.StartsWith("craft:", StringComparison.Ordinal) && ushort.TryParse(_steps.AsSpan(6), out ushort recipe))
        {
            _ = session.Bag.TryCraftRecipe(recipe);
        }

        return true;
    }
}
