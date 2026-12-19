using Microsoft.Web.WebView2.Core;

namespace Deckle.Browser.Views;

public sealed partial class BrowserWindow
{
    private const string SpellcheckOffScript =
        "(function(){function off(){var r=document.documentElement;if(!r)return false;"
        + "r.setAttribute('spellcheck','false');return true;}"
        + "if(off())return;var o=new MutationObserver(function(){if(off())o.disconnect();});"
        + "o.observe(document,{childList:true});})();";

    private const string RedoRuleScript =
        "window.addEventListener('keydown',function(e){"
        + "if(!e.ctrlKey||e.shiftKey||e.altKey||e.metaKey||!e.key||e.key.toLowerCase()!=='y')return;"
        + "var t=e.composedPath&&e.composedPath()[0]||e.target;"
        + "if(t&&(t.isContentEditable||/^(INPUT|TEXTAREA)$/.test(t.tagName)))e.preventDefault();},true);";

    private const string PageRulesScript = "(function(){" + SpellcheckOffScript + RedoRuleScript + "})()";

    private static async Task RegisterPageRulesAsync(CoreWebView2 core) =>
        await core.AddScriptToExecuteOnDocumentCreatedAsync(PageRulesScript);
}
