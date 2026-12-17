using Deckle.Diagnostics;
using Microsoft.UI.Text;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Windows.ApplicationModel.DataTransfer;

namespace Deckle.App;

public sealed partial class TranscribeRewriteWindow
{
    private string ReadText()
    {
        Editor.Document.GetText(TextGetOptions.UseCrlf, out string text);
        return text.EndsWith("\r\n", StringComparison.Ordinal) ? text[..^2] : text;
    }

    private void WriteText(string text)
        => Programmatic(() => Editor.Document.SetText(TextSetOptions.None, text));

    private void AppendText(string piece)
        => Programmatic(() =>
        {
            ITextRange end = Editor.Document.GetRange(0, 0);
            end.EndOf(TextRangeUnit.Story, false);
            end.Text = piece;
        });

    private void Programmatic(Action edit)
    {
        bool readOnly = Editor.IsReadOnly;
        Editor.IsReadOnly = false;
        try { edit(); }
        finally { Editor.IsReadOnly = readOnly; }
    }

    private void OnEditorTextChanged(object sender, RoutedEventArgs e)
    {
        if (_running) return;
        UpdateCommands();
        ScheduleAutoSave();
    }

    private async void OnEditorPaste(object sender, TextControlPasteEventArgs e)
    {
        e.Handled = true;
        try
        {
            DataPackageView view = Clipboard.GetContent();
            if (!view.Contains(StandardDataFormats.Text)) return;
            string text = await view.GetTextAsync();
            ITextSelection selection = Editor.Document.Selection;
            selection.SetText(TextSetOptions.None, text);
            selection.Collapse(false);
        }
        catch (Exception ex)
        {
            DeckleWindowingSource.Log.WindowOperationFailed(
                "transcribe-rewrite", "paste", "exception", ExceptionTypeName.Of(ex), ex.Message);
        }
    }
}
