<#
.SYNOPSIS
    Find the heading, link and button of a page in a window, as a screen reader's client would
.DESCRIPTION
    The UI Automation client of D9.10 of the Deckle Browser quality rubric: a process outside the browser's own, as NVDA or Narrator is. It takes the browser's process id and its window handle, walks the window's UI Automation tree with System.Windows.Automation (UIAutomationClient, part of Windows; run it with powershell.exe, Windows PowerShell 5.1, when pwsh cannot load the assembly), and prints one JSON object: under the part of the tree that holds the page (the Chromium render widget, or the document it exposes), the elements that are headings, hyperlinks and buttons, each with its name. It reads only: no key, no pointer, no focus, no window. The page's content is written by the walk that starts this script; the script names no page.
    The tree is read again each second until a heading, a link and a button are all found, or the time is up: the page's accessibility tree is built by the engine once a client has asked for it, so the first reads may find the shell only.
.PARAMETER ProcessId
    The browser's process id: the window's element must belong to it.
.PARAMETER WindowHandle
    The browser's top-level window handle, decimal or 0x-prefixed hexadecimal.
.PARAMETER TimeoutSeconds
    How long to keep reading the tree before printing what was found. 20 by default.
.PARAMETER OutlineFile
    Where to write an outline of the page's part of the tree (control type, class name, role; no name). Nothing is written without it.
.NOTES
    order: 135
#>

[CmdletBinding()]
param(
    [Parameter(Mandatory)][int]$ProcessId,
    [Parameter(Mandatory)][string]$WindowHandle,
    [int]$TimeoutSeconds = 20,
    [string]$OutlineFile
)

$ErrorActionPreference = 'Stop'
$clock = [Diagnostics.Stopwatch]::StartNew()

$result = [ordered]@{
    processId = $ProcessId
    windowHandle = $WindowHandle
    windowFound = $false
    sameProcess = $false
    pageRoots = 0
    reads = 0
    elapsedMs = 0
    found = @()
    error = ''
}

try {
    Add-Type -AssemblyName UIAutomationClient, UIAutomationTypes
    $handle = if ($WindowHandle -match '^0x') { [Convert]::ToInt64($WindowHandle.Substring(2), 16) } else { [Convert]::ToInt64($WindowHandle) }
    $window = [Windows.Automation.AutomationElement]::FromHandle([IntPtr]$handle)
    $result.windowFound = $null -ne $window
    $result.sameProcess = $result.windowFound -and ($window.Current.ProcessId -eq $ProcessId)
    if (-not $result.sameProcess) { throw 'the window is not the given process''s' }

    $all = [Windows.Automation.Condition]::TrueCondition
    $descendants = [Windows.Automation.TreeScope]::Descendants
    $documentType = [Windows.Automation.ControlType]::Document
    # A screen reader listens: the engine builds a page's tree for a process that
    # has a UI Automation event handler registered (UiaClientsAreListening), so one
    # is registered here, as a reader's is, and removed at the end. It reads events
    # only; it sends nothing to the window.
    Add-Type -ReferencedAssemblies UIAutomationClient, UIAutomationTypes -TypeDefinition @"
using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows.Automation;
public static class UiaListener
{
    private delegate bool EnumProc(IntPtr hwnd, IntPtr state);
    [DllImport("user32.dll")] private static extern bool EnumChildWindows(IntPtr parent, EnumProc proc, IntPtr state);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern int GetClassNameW(IntPtr hwnd, StringBuilder text, int max);
    [DllImport("user32.dll")] private static extern bool IsWindowVisible(IntPtr hwnd);
    [DllImport("user32.dll")] private static extern uint GetWindowThreadProcessId(IntPtr hwnd, out uint pid);

    // The window handles under a window: class, visible, process id.
    public static List<string> Children(IntPtr parent)
    {
        var list = new List<string>();
        EnumChildWindows(parent, (h, s) =>
        {
            var name = new StringBuilder(256);
            GetClassNameW(h, name, 256);
            uint pid; GetWindowThreadProcessId(h, out pid);
            list.Add(name + " | visible=" + IsWindowVisible(h) + " | pid=" + pid + " | hwnd=" + h.ToInt64());
            return true;
        }, IntPtr.Zero);
        return list;
    }

    // Handlers that do nothing: being registered is the point.
    public static void Start(AutomationElement window)
    {
        Automation.AddAutomationFocusChangedEventHandler(new AutomationFocusChangedEventHandler(OnFocus));
        Automation.AddStructureChangedEventHandler(window, TreeScope.Subtree, new StructureChangedEventHandler(OnStructure));
    }
    private static void OnFocus(object sender, AutomationFocusChangedEventArgs e) { }
    private static void OnStructure(object sender, StructureChangedEventArgs e) { }
}
"@
    [UiaListener]::Start($window)
    $lastOutline = $null

    while ($true) {
        $result.reads++
        # The page's part of the tree: the render widget's element, or a document.
        $roots = New-Object System.Collections.ArrayList
        foreach ($e in $window.FindAll($descendants, $all)) {
            if ($e.Current.ClassName -eq 'Chrome_RenderWidgetHostHWND' -or $e.Current.ControlType.Id -eq $documentType.Id) {
                [void]$roots.Add($e)
            }
        }
        $result.pageRoots = $roots.Count
        $whole = New-Object Text.StringBuilder
        foreach ($e in $window.FindAll($descendants, $all)) { $w = $e.Current; [void]$whole.AppendLine(('{0} | {1} | {2} | {3}' -f ($w.ControlType.ProgrammaticName -replace '^ControlType\.', ''), $w.ClassName, $w.AutomationId, $w.FrameworkId)) }

        $paneInfo = ''
        foreach ($e in $window.FindAll($descendants, $all)) {
            if ($e.Current.ClassName -eq 'Microsoft.UI.Xaml.Controls.WebView2') {
                $kid = [Windows.Automation.TreeWalker]::RawViewWalker.GetFirstChild($e)
                $paneInfo += ('pane rect={0} offscreen={1} pid={2} nativeHwnd={3} firstChild={4}' -f $e.Current.BoundingRectangle, $e.Current.IsOffscreen, $e.Current.ProcessId, $e.Current.NativeWindowHandle, ($null -ne $kid)) + "`r`n"
            }
        }        foreach ($line in [UiaListener]::Children([IntPtr]$handle)) {
            if ($line -match 'Chrome_WidgetWin_0.*hwnd=(\d+)') {
                try {
                    $x = [Windows.Automation.AutomationElement]::FromHandle([IntPtr][long]$Matches[1])
                    $paneInfo += ('chrome widget {0}: descendants={1} name-empty={2}' -f $Matches[1], $x.FindAll($descendants, $all).Count, [string]::IsNullOrEmpty($x.Current.Name)) + "`r`n"
                } catch { $paneInfo += ('chrome widget error ' + $_.Exception.Message) + "`r`n" }
            }
        }        $found = New-Object System.Collections.ArrayList
        $outline = New-Object Text.StringBuilder
        $seen = New-Object 'System.Collections.Generic.HashSet[string]'
        foreach ($root in $roots) {
            foreach ($e in $root.FindAll($descendants, $all)) {
                $c = $e.Current
                $role = ''
                try { $role = [string]$e.GetCurrentPropertyValue([Windows.Automation.AutomationElement]::AriaRoleProperty) } catch { }
                $localized = [string]$c.LocalizedControlType
                $ct = $c.ControlType.ProgrammaticName -replace '^ControlType\.', ''
                [void]$outline.AppendLine(('{0} | {1} | {2} | {3}' -f $ct, $c.ClassName, $role, $localized))
                $kind = $null
                if ($role -eq 'heading' -or $localized -eq 'heading' -or $ct -eq 'Header') { $kind = 'heading' }
                elseif ($ct -eq 'Hyperlink') { $kind = 'link' }
                elseif ($ct -eq 'Button') { $kind = 'button' }
                if ($kind) {
                    $key = '{0}|{1}|{2}' -f $kind, $c.Name, $c.BoundingRectangle.ToString()
                    if ($seen.Add($key)) {
                        [void]$found.Add([ordered]@{ kind = $kind; name = [string]$c.Name; controlType = $ct; ariaRole = $role; localizedControlType = $localized; offscreen = [bool]$c.IsOffscreen })
                    }
                }
            }
        }
        $result.found = @($found)
        $lastOutline = $paneInfo + $outline.ToString() + "`r`n--- the whole window ---`r`n" + $whole.ToString() + "`r`n--- the child windows ---`r`n" + (([UiaListener]::Children([IntPtr]$handle)) -join "`r`n")

        $kinds = @($found | ForEach-Object { $_.kind } | Select-Object -Unique)
        $complete = ($kinds -contains 'heading') -and ($kinds -contains 'link') -and ($kinds -contains 'button')
        if ($complete -or $clock.Elapsed.TotalSeconds -ge $TimeoutSeconds) { break }
        Start-Sleep -Milliseconds 1000
    }
    [Windows.Automation.Automation]::RemoveAllEventHandlers()
    if ($OutlineFile -and $lastOutline) { [IO.File]::WriteAllText($OutlineFile, $lastOutline) }
}
catch {
    $result.error = '{0} (line {1})' -f $_.Exception.Message, $_.InvocationInfo.ScriptLineNumber
}

$result.elapsedMs = [int]$clock.ElapsedMilliseconds
$result | ConvertTo-Json -Depth 5 -Compress
