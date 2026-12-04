using Microsoft.Web.WebView2.Core;

namespace Deckle.Browser.Views;

// ─── Browser window: what the product's rules ask of the page's fields ───────
//
// One script, added to every page web view at each document's creation (the
// browser's window and the apps' windows are the same window). The rules are
// the spec's: the product does not check spelling (rule 14), and redo is
// Ctrl+Shift+Z, never Ctrl+Y (rule 10).
public sealed partial class BrowserWindow
{
    // Spelling: the standard spellcheck attribute is set to false on the root
    // element as soon as it exists (the script runs before the document has
    // one), so every field inherits it. A field a site marks spellcheck="true"
    // itself keeps its own choice: the rule is the default, not a veto on what
    // a page asks of its own fields.
    private const string SpellcheckOffScript =
        "(function(){function off(){var r=document.documentElement;if(!r)return false;"
        + "r.setAttribute('spellcheck','false');return true;}"
        + "if(off())return;var o=new MutationObserver(function(){if(off())o.disconnect();});"
        + "o.observe(document,{childList:true});})()";

    // Translation needs nothing here: the engine has none (WebViewSettings).
    private const string PageRulesScript = SpellcheckOffScript;

    private static async Task RegisterPageRulesAsync(CoreWebView2 core) =>
        await core.AddScriptToExecuteOnDocumentCreatedAsync(PageRulesScript);
}
