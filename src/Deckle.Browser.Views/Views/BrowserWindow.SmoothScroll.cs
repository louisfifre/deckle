using Microsoft.Web.WebView2.Core;
using Windows.UI.ViewManagement;

namespace Deckle.Browser.Views;

public sealed partial class BrowserWindow
{
    private const string SmoothScrollScript =
        "(function(){var s=document.createElement('style');"
        + "s.textContent='html:not(#_),html:not(#_) *{scroll-behavior:auto !important}';"
        + "function add(){var h=document.head||document.documentElement;if(!h)return false;h.appendChild(s);return true;}"
        + "if(!add()){var o=new MutationObserver(function(){if(add())o.disconnect();});o.observe(document,{childList:true});}"
        + "function plain(a){if(a&&typeof a==='object'&&a.behavior==='smooth'){var c={};for(var k in a)c[k]=a[k];c.behavior='auto';return c;}return a;}"
        + "function wrap(t,n){var f=t[n];if(typeof f!=='function')return;"
        + "t[n]=function(){var a=Array.prototype.slice.call(arguments);if(a.length)a[0]=plain(a[0]);return f.apply(this,a);};}"
        + "['scrollTo','scrollBy','scrollIntoView'].forEach(function(n){wrap(Element.prototype,n);});"
        + "['scrollTo','scrollBy'].forEach(function(n){wrap(window,n);});})();";

    private readonly Dictionary<CoreWebView2, string> _scrollScriptIds = [];
    private readonly SemaphoreSlim _scrollGate = new(1, 1);
    private bool? _scrollFlattened;

    private Task _scrollRulesApplied = Task.CompletedTask;

    private bool FlattenScroll => SmoothScrollRule.Flatten(_settings.SmoothScrolling, new UISettings().AnimationsEnabled);

    private async Task RegisterScrollRuleAsync(CoreWebView2 core)
    {
        await _scrollGate.WaitAsync();
        try
        {
            await SetScrollRuleAsync(core, FlattenScroll);
        }
        finally
        {
            _scrollGate.Release();
        }
    }

    private async Task SetScrollRuleAsync(CoreWebView2 core, bool flatten)
    {
        if (_scrollScriptIds.Remove(core, out string? old)) core.RemoveScriptToExecuteOnDocumentCreated(old);
        if (flatten) _scrollScriptIds[core] = await core.AddScriptToExecuteOnDocumentCreatedAsync(SmoothScrollScript);
    }

    private void ApplyScrollRules()
    {
        bool flatten = FlattenScroll;
        if (_scrollFlattened == flatten) return;
        _scrollFlattened = flatten;
        _scrollRulesApplied = ReapplyScrollRulesAsync(flatten);
    }

    private async Task ReapplyScrollRulesAsync(bool flatten)
    {
        await _scrollGate.WaitAsync();
        try
        {
            List<CoreWebView2> live = [.. _byId.Values.Select(p => p.View?.CoreWebView2).OfType<CoreWebView2>()];
            foreach (CoreWebView2 gone in _scrollScriptIds.Keys.Except(live).ToList()) _scrollScriptIds.Remove(gone);
            foreach (CoreWebView2 core in live) await SetScrollRuleAsync(core, flatten);
        }
        catch (Exception ex) when (ex is System.Runtime.InteropServices.COMException or InvalidOperationException)
        {
            _scrollFlattened = null;
        }
        finally
        {
            _scrollGate.Release();
        }
    }

    public bool ScrollFlattenedForReview => FlattenScroll;

    public Task ScrollRulesAppliedForReview() => _scrollRulesApplied;
}
