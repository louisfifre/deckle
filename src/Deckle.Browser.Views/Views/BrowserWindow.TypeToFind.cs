using System.Text.Json;
using Microsoft.UI.Xaml;
using Microsoft.Web.WebView2.Core;

namespace Deckle.Browser.Views;

public sealed partial class BrowserWindow
{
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
        }
        finally
        {
            _typedAsking = false;
        }
    }

    private void OpenFindWith(string text)
    {
        if (FindBar.Visibility == Visibility.Visible) return;
        FindBox.Text = text;
        OpenFind();
        FindBox.Select(text.Length, 0);
    }
}
