// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.Ui.Skin.Elements;

namespace Carbon.Desktop.Ui.Controls.Layout;

/// <summary>What a <see cref="UiConfirmDialog"/> asks. The window keeps the strings, so a frame builds none.</summary>
/// <param name="Title">The question's title.</param>
/// <param name="Subject">The thing asked about, drawn in <paramref name="SubjectColor"/> beside its cell; may be empty.</param>
/// <param name="SubjectColor">Colour of the subject.</param>
/// <param name="Body">The wrapped text.</param>
/// <param name="ConfirmLabel">The action.</param>
/// <param name="CancelLabel">The way out.</param>
/// <param name="ConfirmKind">Danger for what destroys, primary for what spends or changes.</param>
/// <param name="HasCell">Whether the caller draws a Medium cell.</param>
/// <param name="HasStepper">Whether there is a stepper for an amount.</param>
/// <param name="HasMax">Whether the stepper has a Max button.</param>
/// <param name="ConfirmDisabled">Whether the action cannot be taken; the body or the subject says why.</param>
internal readonly record struct UiDialogContent(
    string Title,
    string Subject,
    Carbon.Graphics.Batching.Common.ColorRgba SubjectColor,
    string Body,
    string ConfirmLabel,
    string CancelLabel,
    UiButtonKind ConfirmKind,
    bool HasCell = false,
    bool HasStepper = false,
    bool HasMax = false,
    bool ConfirmDisabled = false);
