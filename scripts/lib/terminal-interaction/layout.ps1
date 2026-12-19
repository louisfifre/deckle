function New-TerminalFramePlan {
    param(
        [Parameter(Mandatory)][object]$View,
        [Parameter(Mandatory)][ValidateRange(20, 1000)][int]$Width,
        [Parameter(Mandatory)][ValidateRange(8, 1000)][int]$Height,
        [ValidateSet('Supported', 'Unsupported', 'Unknown')][string]$ColorCapability = 'Supported'
    )

    return [pscustomobject][ordered]@{
        PSTypeName = 'DeckleScripts.TerminalInteraction.Frame'
        ViewId = $View.ViewId
        Width = $Width
        Height = $Height
        Lines = [System.Collections.Generic.List[object]]::new()
        Targets = [System.Collections.Generic.List[object]]::new()
        BodyPageSize = 0
        BodyLineCount = 0
        JournalPageSize = 0
        JournalLineCount = 0
        ColorCapability = $ColorCapability
        DefaultTargetId = if ($View.PSObject.Properties['DefaultTargetId']) { $View.DefaultTargetId } else { $null }
    }
}

function New-TerminalFrameLine {
    param([Parameter(Mandatory)][int]$Width)

    return [pscustomobject][ordered]@{
        Width = $Width
        Segments = [System.Collections.Generic.List[object]]::new()
    }
}

function Add-TerminalFrameLine {
    param([Parameter(Mandatory)][PSTypeName('DeckleScripts.TerminalInteraction.Frame')][object]$Frame)

    if ($Frame.Lines.Count -ge $Frame.Height) { return -1 }
    $line = New-TerminalFrameLine -Width $Frame.Width
    $Frame.Lines.Add($line)
    return $Frame.Lines.Count - 1
}

function Add-TerminalFrameSegment {
    param(
        [Parameter(Mandatory)][PSTypeName('DeckleScripts.TerminalInteraction.Frame')][object]$Frame,
        [Parameter(Mandatory)][int]$LineIndex,
        [Parameter(Mandatory)][int]$X,
        [AllowEmptyString()][string]$Text,
        [ValidateSet(
            'Banner', 'Context', 'Section', 'SectionSeparator',
            'Action', 'ActionLabel', 'ActionVariant', 'Access', 'Adjust', 'Navigation', 'Exit', 'Danger',
            'PanelTitle', 'Body', 'Supporting', 'PrimarySeparator', 'PanelSeparator', 'PagingSeparator', 'Separator',
            'CommandKey', 'CommandLabel', 'Success', 'Warning', 'Error'
        )]
        [string]$PresentationRole = 'Body',
        [ValidateSet('Normal', 'Focused', 'Disabled')][string]$State = 'Normal'
    )

    if ($LineIndex -lt 0 -or $LineIndex -ge $Frame.Lines.Count) { return }
    if ($X -ge $Frame.Width -or [string]::IsNullOrEmpty($Text)) { return }
    if ($X -lt 0) {
        $skip = -$X
        if ($skip -ge $Text.Length) { return }
        $Text = $Text.Substring($skip)
        $X = 0
    }
    $available = $Frame.Width - $X
    if ($Text.Length -gt $available) { $Text = $Text.Substring(0, $available) }
    if ($Text.Length -eq 0) { return }
    $Frame.Lines[$LineIndex].Segments.Add([pscustomobject][ordered]@{
        X = $X
        Text = $Text
        PresentationRole = $PresentationRole
        State = $State
    })
}

function Add-TerminalTargetPlacement {
    param(
        [Parameter(Mandatory)][PSTypeName('DeckleScripts.TerminalInteraction.Frame')][object]$Frame,
        [Parameter(Mandatory)][PSTypeName('DeckleScripts.TerminalInteraction.Target')][object]$Target,
        [Parameter(Mandatory)][int]$X,
        [Parameter(Mandatory)][int]$Y,
        [Parameter(Mandatory)][ValidateRange(1, 1000)][int]$Width
    )

    if ($Y -lt 0 -or $Y -ge $Frame.Height) { return }
    $Frame.Targets.Add([pscustomobject][ordered]@{
        TargetId = $Target.TargetId
        Target = $Target
        X = $X
        Y = $Y
        Width = $Width
        Height = 1
        CenterX = $X + (($Width - 1) / 2.0)
    })
}

function Limit-TerminalText {
    param(
        [AllowEmptyString()][string]$Text,
        [Parameter(Mandatory)][int]$Width
    )

    if ($Width -le 0) { return '' }
    if ($null -eq $Text) { return '' }
    if ($Text.Length -le $Width) { return $Text }
    if ($Width -eq 1) { return [string][char]0x2026 }
    return $Text.Substring(0, $Width - 1) + [char]0x2026
}

function Split-TerminalText {
    param(
        [Parameter(Mandatory)][AllowEmptyString()][string]$Text,
        [Parameter(Mandatory)][ValidateRange(1, 2147483647)][int]$Width
    )

    if ($Text.Length -le $Width) { return @($Text) }

    $lines = [System.Collections.Generic.List[string]]::new()
    $current = ''
    foreach ($wordValue in @($Text -split '\s+')) {
        $word = [string]$wordValue
        if ([string]::IsNullOrEmpty($word)) { continue }
        while ($word.Length -gt $Width) {
            if ($current.Length -gt 0) {
                $lines.Add($current)
                $current = ''
            }
            $lines.Add($word.Substring(0, $Width))
            $word = $word.Substring($Width)
        }
        if ($word.Length -eq 0) { continue }
        if ($current.Length -eq 0) {
            $current = $word
        } elseif (($current.Length + 1 + $word.Length) -le $Width) {
            $current += " $word"
        } else {
            $lines.Add($current)
            $current = $word
        }
    }
    if ($current.Length -gt 0) { $lines.Add($current) }
    if ($lines.Count -eq 0) { $lines.Add('') }
    return @($lines)
}

function Get-TerminalTargetPresentationRole {
    param(
        [Parameter(Mandatory)][PSTypeName('DeckleScripts.TerminalInteraction.Target')][object]$Target,
        [switch]$AsActionVariant
    )

    if ($Target.PresentationRole -eq 'Action' -and $AsActionVariant) { return 'ActionVariant' }
    return $Target.PresentationRole
}

function Add-TerminalTarget {
    param(
        [Parameter(Mandatory)][PSTypeName('DeckleScripts.TerminalInteraction.Frame')][object]$Frame,
        [Parameter(Mandatory)][PSTypeName('DeckleScripts.TerminalInteraction.Target')][object]$Target,
        [Parameter(Mandatory)][int]$LineIndex,
        [Parameter(Mandatory)][int]$X,
        [Parameter(Mandatory)][int]$Width,
        [string]$FocusedTargetId,
        [switch]$AsActionVariant,
        [bool]$ShowDisabledReason = $true,
        [ValidateLength(1, 1)][string]$DisabledMarker = 'x'
    )

    if ($LineIndex -lt 0) { return }
    $focused = $Target.TargetId -eq $FocusedTargetId
    $focusMarker = if (-not $Target.Enabled) {
        $DisabledMarker
    } elseif ($focused -and $Frame.ColorCapability -ne 'Supported') {
        '>'
    } else {
        ' '
    }
    $selectionMarker = switch ($Target.SelectionMode) {
        'Single' { if ($Target.Selected) { '(*)' } else { '( )' } }
        'Multiple' { if ($Target.Selected) { '[x]' } else { '[ ]' } }
        default { '' }
    }
    $prefix = if ($selectionMarker) { "$focusMarker $selectionMarker " } else { "$focusMarker " }
    $labelWidth = [Math]::Max(0, $Width - $prefix.Length)
    $label = Limit-TerminalText -Text $Target.Label -Width $labelWidth
    $text = ("$prefix$label").PadRight($Width)
    $state = if (-not $Target.Enabled) { 'Disabled' } elseif ($focused) { 'Focused' } else { 'Normal' }
    $role = Get-TerminalTargetPresentationRole -Target $Target -AsActionVariant:$AsActionVariant
    Add-TerminalFrameSegment -Frame $Frame -LineIndex $LineIndex -X $X -Text $text -PresentationRole $role -State $state
    Add-TerminalTargetPlacement -Frame $Frame -Target $Target -X $X -Y $LineIndex -Width $Width

    if (-not $Target.Enabled -and $ShowDisabledReason -and $Width -ge 24) {
        $reasonStart = $X + 2 + $label.Length + 2
        $reasonWidth = $X + $Width - $reasonStart
        if ($reasonWidth -ge 8) {
            $reason = Limit-TerminalText -Text $Target.DisabledReason -Width $reasonWidth
            Add-TerminalFrameSegment -Frame $Frame -LineIndex $LineIndex -X $reasonStart -Text $reason -PresentationRole Supporting -State Disabled
        }
    }
}

function Add-TerminalSectionHeading {
    param(
        [Parameter(Mandatory)][PSTypeName('DeckleScripts.TerminalInteraction.Frame')][object]$Frame,
        [Parameter(Mandatory)][ValidateNotNullOrEmpty()][string]$Label
    )

    $line = Add-TerminalFrameLine -Frame $Frame
    if ($line -lt 0) { return }
    $title = $Label.ToUpperInvariant() + ' '
    $titleX = 1
    Add-TerminalFrameSegment -Frame $Frame -LineIndex $line -X $titleX -Text $title -PresentationRole Section
    $ruleX = $titleX + $title.Length
    $ruleWidth = [Math]::Max(0, $Frame.Width - 2 - $ruleX)
    if ($ruleWidth -le 0) { return }
    $rule = ('- ' * [Math]::Ceiling($ruleWidth / 2.0)).Substring(0, $ruleWidth)
    Add-TerminalFrameSegment `
        -Frame $Frame `
        -LineIndex $line `
        -X $ruleX `
        -Text $rule `
        -PresentationRole SectionSeparator
}

function ConvertTo-TerminalMenuLayoutSections {
    param(
        [Parameter(Mandatory)][object[]]$Sections,
        [switch]$Nested
    )

    $layoutSections = [System.Collections.Generic.List[object]]::new()
    foreach ($section in $Sections) {
        $rows = [System.Collections.Generic.List[object]]::new()
        $pendingTargets = [System.Collections.Generic.List[object]]::new()
        $trailingTargets = @(if ($section.PSObject.Properties['Trailing']) { $section.Trailing })
        $flushTargets = {
            if ($pendingTargets.Count -eq 0) { return }
            $rows.Add([pscustomobject]@{
                Kind = 'TargetRow'
                Label = ''
                Targets = @($pendingTargets)
                TrailingTargets = @()
                Spaced = $rows.Count -gt 0 -and $rows[$rows.Count - 1].Kind -eq 'ActionRow'
            })
            $pendingTargets.Clear()
        }

        for ($itemIndex = 0; $itemIndex -lt $section.Items.Count; $itemIndex++) {
            $item = $section.Items[$itemIndex]
            $isActionRow = $item.PSObject.Properties['Kind'] -and $item.Kind -eq 'ActionRow'
            if ($isActionRow) {
                & $flushTargets
                $rows.Add([pscustomobject]@{
                    Kind = 'ActionRow'
                    Label = $item.Label
                    Variants = @($item.Variants)
                    TrailingTargets = @()
                    Spaced = $false
                })
                continue
            }

            if ($trailingTargets.Count -eq 0 -and $item.PresentationRole -eq 'Exit' -and $itemIndex -eq ($section.Items.Count - 1)) {
                $trailingTargets = @($item)
                continue
            }
            $pendingTargets.Add($item)
        }
        & $flushTargets
        if ($trailingTargets.Count -gt 0) {
            if ($rows.Count -eq 0) {
                $rows.Add([pscustomobject]@{ Kind = 'TargetRow'; Label = ''; Targets = @(); TrailingTargets = @(); Spaced = $false })
            }
            $rows[$rows.Count - 1].TrailingTargets = $trailingTargets
        }
        $layoutSections.Add([pscustomobject]@{
            Label = if ($Nested) { '' } else { $section.Label }
            Rows = @($rows)
        })
    }
    return @($layoutSections)
}

function Get-TerminalActionLabelWidth {
    param([Parameter(Mandatory)][AllowEmptyCollection()][object[]]$LayoutSections)

    $maximum = 0
    foreach ($section in $LayoutSections) {
        foreach ($row in $section.Rows) {
            if ($row.Label -and $row.Label.Length -gt $maximum) { $maximum = $row.Label.Length }
        }
    }
    return [Math]::Min(20, [Math]::Max(12, $maximum))
}

function Get-TerminalMinimumColumnWidth {
    param([AllowEmptyCollection()][object[]]$LayoutSections = @())

    $longest = 0
    foreach ($section in $LayoutSections) {
        foreach ($row in $section.Rows) {
            if ($row.Kind -ne 'ActionRow') { continue }
            foreach ($variant in $row.Variants) {
                if ($variant.Label.Length -gt $longest) { $longest = $variant.Label.Length }
            }
        }
    }
    return [Math]::Max(22, $longest + 4)
}

function Get-TerminalMenuGrid {
    param(
        [AllowEmptyCollection()][object[]]$LayoutSections = @(),
        [Parameter(Mandatory)][int]$Width
    )

    $columnCount = 2
    $trailingWidth = 0
    foreach ($section in $LayoutSections) {
        foreach ($row in $section.Rows) {
            if ($row.Kind -eq 'ActionRow') { $columnCount = [Math]::Max($columnCount, @($row.Variants).Count) }
            foreach ($trailing in $row.TrailingTargets) {
                $trailingWidth = [Math]::Max($trailingWidth, [Math]::Max(8, $trailing.Label.Length + 2))
            }
        }
    }

    $left = 3
    $right = $Width - 2
    $labelWidth = Get-TerminalActionLabelWidth -LayoutSections $LayoutSections
    $targetX = $left + $labelWidth + 3
    $gap = 2
    $targetAreaWidth = [Math]::Max(1, $right - $targetX)
    $columnWidth = [Math]::Max(1, [Math]::Floor(($targetAreaWidth - (($columnCount - 1) * $gap)) / $columnCount))
    $minimumColumnWidth = Get-TerminalMinimumColumnWidth -LayoutSections $LayoutSections
    if ($columnWidth -lt $minimumColumnWidth) {
        $columnCount = [Math]::Max(1, [Math]::Floor(($targetAreaWidth + $gap) / ($minimumColumnWidth + $gap)))
        $columnWidth = [Math]::Max(1, [Math]::Floor(($targetAreaWidth - (($columnCount - 1) * $gap)) / $columnCount))
    }

    return [pscustomobject][ordered]@{
        Left = $left
        Right = $right
        LabelWidth = $labelWidth
        TargetX = $targetX
        Gap = $gap
        ColumnCount = $columnCount
        ColumnWidth = $columnWidth
        TrailingWidth = $trailingWidth
    }
}

function Add-TerminalMenuRow {
    param(
        [Parameter(Mandatory)][PSTypeName('DeckleScripts.TerminalInteraction.Frame')][object]$Frame,
        [Parameter(Mandatory)][object]$Row,
        [Parameter(Mandatory)][object]$Grid,
        [Parameter(Mandatory)][bool]$Wide,
        [string]$FocusedTargetId
    )

    $left = $Grid.Left
    if ($Row.Spaced) { [void](Add-TerminalFrameLine -Frame $Frame) }
    if ($Wide) {
        $targets = @(if ($Row.Kind -eq 'ActionRow') { $Row.Variants } else { $Row.Targets })
        $trailing = @($Row.TrailingTargets)
        $columns = [Math]::Max(1, $Grid.ColumnCount)
        $exitX = if ($trailing.Count -gt 0) { $Grid.Right - $Grid.TrailingWidth } else { $Grid.Right + 1 }

        $cells = [System.Collections.Generic.List[object]]::new()
        $lineOffset = 0
        $lastLineStart = [Math]::Floor(($targets.Count - 1) / $columns) * $columns
        $column = 0
        for ($i = 0; $i -lt $targets.Count; $i++) {
            if ($i -gt 0) { $column++ }
            if ($i -gt 0 -and $column -eq $columns) {
                $lineOffset++
                $column = 0
            }
            $x = $Grid.TargetX + ($column * ($Grid.ColumnWidth + $Grid.Gap))
            $width = $Grid.ColumnWidth
            if ($i -ge $lastLineStart -and ($x + $width) -gt ($exitX - $Grid.Gap)) {
                $width = $exitX - $Grid.Gap - $x
                if ($width -lt 8) {
                    $lineOffset++
                    $column = 0
                    $x = $Grid.TargetX
                    $width = $Grid.ColumnWidth
                    $lastLineStart = $i
                }
            }
            $cells.Add([pscustomobject]@{ Target = $targets[$i]; Line = $lineOffset; X = $x; Width = $width })
        }
        $lineCount = $lineOffset + 1

        $above = [Math]::Max(0, $trailing.Count - $lineCount)
        $blank = 0
        for ($index = $Frame.Lines.Count - 1; $index -ge 0 -and $blank -lt $above; $index--) {
            if ($Frame.Lines[$index].Segments.Count -gt 0) { break }
            $blank++
        }
        for ($missing = $above - $blank; $missing -gt 0; $missing--) { [void](Add-TerminalFrameLine -Frame $Frame) }
        foreach ($cell in $cells) {
            $fromLast = $lineCount - 1 - $cell.Line
            if ($fromLast -ge 1 -and $fromLast -lt $trailing.Count -and ($cell.X + $cell.Width) -gt ($exitX - $Grid.Gap)) {
                $cell.Width = [Math]::Max(1, $exitX - $Grid.Gap - $cell.X)
            }
        }

        $start = $Frame.Lines.Count
        for ($index = 0; $index -lt $lineCount; $index++) {
            if ((Add-TerminalFrameLine -Frame $Frame) -lt 0) { break }
        }
        if ($Row.Label) {
            Add-TerminalFrameSegment -Frame $Frame -LineIndex $start -X $left -Text (Limit-TerminalText -Text $Row.Label -Width $Grid.LabelWidth) -PresentationRole ActionLabel
        }
        foreach ($cell in $cells) {
            if (($start + $cell.Line) -ge $Frame.Lines.Count) { continue }
            Add-TerminalTarget `
                -Frame $Frame `
                -Target $cell.Target `
                -LineIndex ($start + $cell.Line) `
                -X $cell.X `
                -Width $cell.Width `
                -FocusedTargetId $FocusedTargetId `
                -AsActionVariant:($Row.Kind -eq 'ActionRow')
        }
        for ($index = 0; $index -lt $trailing.Count; $index++) {
            $line = $start + $lineCount - $trailing.Count + $index
            if ($line -ge $Frame.Lines.Count) { continue }
            Add-TerminalTarget -Frame $Frame -Target $trailing[$index] -LineIndex $line -X $exitX -Width $Grid.TrailingWidth -FocusedTargetId $FocusedTargetId
        }
        return
    }

    if ($Row.Label) {
        $labelLine = Add-TerminalFrameLine -Frame $Frame
        Add-TerminalFrameSegment -Frame $Frame -LineIndex $labelLine -X $left -Text $Row.Label -PresentationRole ActionLabel
    }
    $targets = @(if ($Row.Kind -eq 'ActionRow') { $Row.Variants } else { $Row.Targets })
    $targets += @($Row.TrailingTargets)
    foreach ($target in $targets) {
        $line = Add-TerminalFrameLine -Frame $Frame
        Add-TerminalTarget `
            -Frame $Frame `
            -Target $target `
            -LineIndex $line `
            -X ($left + 2) `
            -Width ([Math]::Max(1, $Frame.Width - $left - 4)) `
            -FocusedTargetId $FocusedTargetId `
            -AsActionVariant:($Row.Kind -eq 'ActionRow')
    }
}

function Add-TerminalActionMenuBody {
    param(
        [Parameter(Mandatory)][PSTypeName('DeckleScripts.TerminalInteraction.Frame')][object]$Frame,
        [Parameter(Mandatory)][PSTypeName('DeckleScripts.TerminalInteraction.ActionMenuView')][object]$View,
        [Parameter(Mandatory)][object]$NavigationGrid,
        [string]$FocusedTargetId
    )

    $wide = $Frame.Width -ge 72
    $layoutSections = @(
        ConvertTo-TerminalMenuLayoutSections `
            -Sections $View.Sections `
            -Nested:($null -ne $View.BackTarget)
    )
    $grid = Get-TerminalMenuGrid -LayoutSections $layoutSections -Width $Frame.Width

    [void](Add-TerminalFrameLine -Frame $Frame)
    if ($null -ne $View.BackTarget) {
        $backLine = Add-TerminalFrameLine -Frame $Frame
        Add-TerminalNavigationTarget -Frame $Frame -Target $View.BackTarget -LineIndex $backLine -Grid $NavigationGrid -FocusedTargetId $FocusedTargetId
        [void](Add-TerminalFrameLine -Frame $Frame)
    }

    for ($sectionIndex = 0; $sectionIndex -lt $layoutSections.Count; $sectionIndex++) {
        $section = $layoutSections[$sectionIndex]
        $hasHeading = -not [string]::IsNullOrEmpty($section.Label)
        $previousHasHeading = $sectionIndex -gt 0 -and -not [string]::IsNullOrEmpty($layoutSections[$sectionIndex - 1].Label)
        if ($sectionIndex -gt 0 -and ($hasHeading -or $previousHasHeading)) {
            [void](Add-TerminalFrameLine -Frame $Frame)
        }
        if (-not [string]::IsNullOrEmpty($section.Label)) {
            Add-TerminalSectionHeading -Frame $Frame -Label $section.Label
        }
        foreach ($row in $section.Rows) {
            Add-TerminalMenuRow -Frame $Frame -Row $row -Grid $grid -Wide $wide -FocusedTargetId $FocusedTargetId
        }
    }
}

function Add-TerminalContentBody {
    param(
        [Parameter(Mandatory)][PSTypeName('DeckleScripts.TerminalInteraction.Frame')][object]$Frame,
        [Parameter(Mandatory)][PSTypeName('DeckleScripts.TerminalInteraction.ContentView')][object]$View,
        [Parameter(Mandatory)][object]$NavigationGrid,
        [string]$FocusedTargetId
    )

    [void](Add-TerminalFrameLine -Frame $Frame)
    if ($null -ne $View.BackTarget) {
        $backLine = Add-TerminalFrameLine -Frame $Frame
        Add-TerminalNavigationTarget -Frame $Frame -Target $View.BackTarget -LineIndex $backLine -Grid $NavigationGrid -FocusedTargetId $FocusedTargetId
        [void](Add-TerminalFrameLine -Frame $Frame)
    }
    foreach ($contentLine in $View.Lines) {
        $line = Add-TerminalFrameLine -Frame $Frame
        Add-TerminalFrameSegment -Frame $Frame -LineIndex $line -X 2 -Text (Limit-TerminalText -Text ([string]$contentLine) -Width ($Frame.Width - 4)) -PresentationRole Body
    }
    if ($View.Targets.Count -gt 0) { [void](Add-TerminalFrameLine -Frame $Frame) }
    foreach ($target in $View.Targets) {
        $line = Add-TerminalFrameLine -Frame $Frame
        Add-TerminalTarget -Frame $Frame -Target $target -LineIndex $line -X 2 -Width ([Math]::Max(1, $Frame.Width - 4)) -FocusedTargetId $FocusedTargetId
    }
}

function Add-TerminalPagedBody {
    param(
        [Parameter(Mandatory)][PSTypeName('DeckleScripts.TerminalInteraction.Frame')][object]$Frame,
        [Parameter(Mandatory)][PSTypeName('DeckleScripts.TerminalInteraction.Frame')][object]$BodyFrame,
        [Parameter(Mandatory)][int]$BodyOffset,
        [string]$FocusedTargetId
    )

    $available = [Math]::Max(0, $Frame.Height - $Frame.Lines.Count)
    $Frame.BodyLineCount = $BodyFrame.Lines.Count
    if ($available -eq 0) { return }

    $hasPages = $BodyFrame.Lines.Count -gt $available
    $pageSize = if ($hasPages) {
        [Math]::Max(1, $available - (Get-TerminalPagingFooterHeight))
    } else {
        $available
    }
    $lastOffset = [Math]::Max(0, $BodyFrame.Lines.Count - $pageSize)
    $offset = if ($hasPages) { [Math]::Max(0, [Math]::Min($BodyOffset, $lastOffset)) } else { 0 }
    $Frame.BodyPageSize = $pageSize

    $copyCount = [Math]::Min($pageSize, $BodyFrame.Lines.Count - $offset)
    $destinationTop = $Frame.Lines.Count
    for ($index = 0; $index -lt $copyCount; $index++) {
        $Frame.Lines.Add($BodyFrame.Lines[$offset + $index])
    }
    foreach ($placement in $BodyFrame.Targets) {
        if ($placement.Y -lt $offset -or $placement.Y -ge $offset + $copyCount) { continue }
        $Frame.Targets.Add([pscustomobject][ordered]@{
            TargetId = $placement.TargetId
            Target = $placement.Target
            X = $placement.X
            Y = $destinationTop + $placement.Y - $offset
            Width = $placement.Width
            Height = $placement.Height
            CenterX = $placement.CenterX
        })
    }
    if ($hasPages) {
        Add-TerminalPagingFooter `
            -Frame $Frame `
            -Offset $offset `
            -PageSize $pageSize `
            -LineCount $BodyFrame.Lines.Count `
            -FocusedTargetId $FocusedTargetId
    }
}

function Get-TerminalInteractionFrame {
    [CmdletBinding()]
    param(
        [Parameter(Mandatory)][object]$View,
        [Parameter(Mandatory)][ValidateRange(20, 1000)][int]$Width,
        [Parameter(Mandatory)][ValidateRange(8, 1000)][int]$Height,
        [object]$OwnerActionMenu,
        [string]$FocusedTargetId,
        [bool]$SupportsUnicode = $true,
        [ValidateSet('Supported', 'Unsupported', 'Unknown')][string]$ColorCapability = 'Supported',
        [ValidateRange(0, 2147483647)][int]$BodyOffset = 0,
        [ValidateRange(0, 2147483647)][int]$JournalOffset = 0,
        [AllowEmptyCollection()][string[]]$Logo = @()
    )

    if ($View.Kind -eq 'ActionMenu') {
        $OwnerActionMenu = $View
    } elseif ($null -eq $OwnerActionMenu) {
        throw "View '$($View.ViewId)' requires its owning Action Menu for navigation layout."
    } elseif ($OwnerActionMenu.Kind -ne 'ActionMenu' -or $OwnerActionMenu.ViewId -ne $View.OwnerActionMenuId) {
        throw "View '$($View.ViewId)' does not belong to Action Menu '$($OwnerActionMenu.ViewId)'."
    }

    $navigationGrid = Get-TerminalNavigationGrid -OwnerActionMenu $OwnerActionMenu -Width $Width
    $frame = New-TerminalFramePlan -View $View -Width $Width -Height $Height -ColorCapability $ColorCapability
    Add-TerminalHeader -Frame $frame -View $View -SupportsUnicode $SupportsUnicode -Logo $Logo
    switch ($View.Kind) {
        'ActionMenu' {
            $bodyFrame = New-TerminalFramePlan -View $View -Width $Width -Height 1000 -ColorCapability $ColorCapability
            Add-TerminalActionMenuBody -Frame $bodyFrame -View $View -NavigationGrid $navigationGrid -FocusedTargetId $FocusedTargetId
            Add-TerminalPagedBody -Frame $frame -BodyFrame $bodyFrame -BodyOffset $BodyOffset -FocusedTargetId $FocusedTargetId
        }
        'Content' {
            $bodyFrame = New-TerminalFramePlan -View $View -Width $Width -Height 1000 -ColorCapability $ColorCapability
            Add-TerminalContentBody -Frame $bodyFrame -View $View -NavigationGrid $navigationGrid -FocusedTargetId $FocusedTargetId
            Add-TerminalPagedBody -Frame $frame -BodyFrame $bodyFrame -BodyOffset $BodyOffset -FocusedTargetId $FocusedTargetId
        }
        'Preparation' {
            $bodyFrame = New-TerminalFramePlan -View $View -Width $Width -Height 1000 -ColorCapability $ColorCapability
            Add-TerminalPreparationBody -Frame $bodyFrame -View $View -NavigationGrid $navigationGrid -FocusedTargetId $FocusedTargetId
            Add-TerminalPagedBody -Frame $frame -BodyFrame $bodyFrame -BodyOffset $BodyOffset -FocusedTargetId $FocusedTargetId
        }
        'Execution' { Add-TerminalExecutionBody -Frame $frame -View $View -NavigationGrid $navigationGrid -FocusedTargetId $FocusedTargetId -JournalOffset $JournalOffset }
        default { throw "Unknown View kind '$($View.Kind)'." }
    }
    while ($frame.Lines.Count -lt $frame.Height) { [void](Add-TerminalFrameLine -Frame $frame) }
    return $frame
}
