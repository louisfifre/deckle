using System.Text.Json;
using Microsoft.UI.Xaml;
using Microsoft.Web.WebView2.Core;

namespace Deckle.Browser.Views;

// ─── Browser window: typing opens the search of the page ─────────────────────
//
// When the user types while no field of the page has the focus, the search of
// the page opens with what they typed (TypeToFind). The engine's input window
// tells the window of each character typed in the page (EngineZoomKeys); the
// window then asks the page, through a script registered at each document's
// creation, what those keys were. The page answers with the characters that
// went to no field and that the page did not keep for itself (a site's own
// one-key shortcut calls preventDefault, as in Firefox's search as you type).
// The page cannot send anything on its own: web messages stay off, and the
// window only reads the answer when a key was typed.
//
// What was typed is never logged.
public sealed partial class BrowserWindow
{
    // The page's side. Each printable key the person typed (never one a script
    // dispatched) without Ctrl, Alt or Meta, or with AltGr (Ctrl and Alt together,
    // as Windows sends it), counts as waiting until the page has
    // run its own handlers (a timeout of 0), then adds its character when the
    // focus was on no field and the page did not keep the key. A key that comes
    // more than a second after the one before starts the text again, so keys
    // nobody asked for (typed while the find bar was open) never come back.
    // take() answers null while a key is still waiting or none came, "" when the
    // keys were not for the search, else the characters.
    private const string TypedScript =
        "(function(){if(window.__deckleTypedTake)return;var typed=null,waiting=0,at=0;"
        + "function inField(el){if(document.designMode==='on')return true;"
        + "while(el&&el.shadowRoot&&el.shadowRoot.activeElement)el=el.shadowRoot.activeElement;"
        + "return !!el&&(el.isContentEditable||/^(INPUT|TEXTAREA|SELECT|IFRAME|FRAME|OBJECT|EMBED)$/.test(el.tagName));}"
        + "window.addEventListener('keydown',function(e){"
        + "var altGr=e.getModifierState('AltGraph')||(e.ctrlKey&&e.altKey);"
        + "if(!e.isTrusted||((e.ctrlKey||e.altKey)&&!altGr)||e.metaKey||e.isComposing||!e.key||e.key.length!==1)return;"
        + "var field=inField(document.activeElement);waiting++;"
        + "setTimeout(function(){waiting--;var now=Date.now();if(typed===null||now-at>1000)typed='';at=now;"
        + "if(!field&&!e.defaultPrevented&&!(typed===''&&/\\s/.test(e.key)))typed+=e.key;},0);},true);"
        + "Object.defineProperty(window,'__deckleTypedTake',{configurable:true,value:function(){"
        + "if(waiting>0||typed===null)return null;var t=Date.now()-at>1000?'':typed;typed=null;return t;}});})()";

    private const string TakeTypedScript = "window.__deckleTypedTake?window.__deckleTypedTake():''";

    private bool _typedAsking;

    private static async Task RegisterTypedScriptAsync(CoreWebView2 core) =>
        await core.AddScriptToExecuteOnDocumentCreatedAsync(TypedScript);

    // A character reached the page. One question at a time: the keys typed
    // while it runs are in the page's answer.
    private void OnPageTyped(char c)
    {
        if (_typedAsking || FindBar.Visibility == Visibility.Visible) return;
        _ = AskTypedAsync();
    }

    private async Task AskTypedAsync()
    {
        if (ShownCore is not { } core) return;
        _typedAsking = true;
        try
        {
            // The key reaches the page's process after the window saw it: ask
            // again for a short while until the page has an answer.
            for (int attempt = 0; attempt < 12; attempt++)
            {
                string? text = JsonSerializer.Deserialize<string?>(await core.ExecuteScriptAsync(TakeTypedScript));
                if (text is not null)
                {
                    if (text.Length > 0 && ReferenceEquals(core, ShownCore)) OpenFindWith(text);
                    return;
                }
                await Task.Delay(25);
            }
        }
        catch (Exception ex) when (ex is System.Runtime.InteropServices.COMException or InvalidOperationException
                                       or ObjectDisposedException or JsonException)
        {
            // The page went away or answered nothing readable: no search opens.
        }
        finally
        {
            _typedAsking = false;
        }
    }

    // The bar opens as Ctrl+F opens it, with the typed text in its box in place
    // of the last search (set first, so the last search never runs), and the
    // caret after it, so the next keys go on with the word.
    private void OpenFindWith(string text)
    {
        if (FindBar.Visibility == Visibility.Visible) return;
        FindBox.Text = text;
        OpenFind();
        FindBox.Select(text.Length, 0);
    }
}
