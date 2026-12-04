#Requires -Version 7
<#
.SYNOPSIS
Proof 4: runs this MCP locally against the live Penpot and tries every drawing feature through the MCP's own tools (rounded corners, alpha fills, strokes, shadows, background blur, gradients, text alignment, team-font text, icon, components, variant sets).

It needs the dotnet SDK and a machine that trusts the certificate of deb-serv. The Penpot access token comes only from the environment variable PENPOT_ACCESS_TOKEN (Penpot, Your account > Access tokens); it is copied to a temporary folder that is deleted at the end, together with random MCP tokens. The MCP listens on 127.0.0.1 only.

It creates a project "Essais MCP <stamp>" with a design system and an application, draws in them, reads them back and checks the result. Nothing is ever deleted in Penpot: the person may delete the test project afterwards. Replies are saved in proofs/out/Proof4-Draw-Components-<stamp>.

.EXAMPLE
$env:PENPOT_ACCESS_TOKEN = '<token>'; pwsh -NoProfile -File .\proofs\Proof4-Draw-Components.ps1
#>
param(
    [string]$BaseUrl = 'https://deb-serv.home:8443',
    [int]$Port = 5199
)

if ([string]::IsNullOrWhiteSpace($env:PENPOT_ACCESS_TOKEN)) {
    Write-Host "Set the token first: `$env:PENPOT_ACCESS_TOKEN = '<token from Penpot, Your account > Access tokens>'"
    exit 1
}

Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'

$BaseUrl = $BaseUrl.TrimEnd('/')
$script:Port = $Port
$script:Step = 0
$script:McpProcess = $null
$script:ManagerToken = $null
$script:OutDir = $null
$script:LogFiles = @()

function Get-Prop($object, $name) {
    if ($null -eq $object) { return $null }
    $p = $object.PSObject.Properties[$name]
    if ($null -eq $p) { return $null }
    return $p.Value
}

function Assert-Check($label, $condition) {
    if (-not $condition) { throw "check failed: $label" }
    Write-Host "check: $label ok"
}

function Read-ResponseText($response) {
    $stream = $response.RawContentStream
    $stream.Position = 0
    $reader = [IO.StreamReader]::new($stream, [Text.UTF8Encoding]::new($false))
    return $reader.ReadToEnd()
}

function Save-Reply($label, $text) {
    Set-Content -LiteralPath (Join-Path $script:OutDir ("{0:D3}-{1}.json" -f $script:Step, $label)) -Value $text -Encoding utf8
}

function Invoke-Penpot($command, $body) {
    $script:Step++
    $response = Invoke-WebRequest -Method Post -Uri "$BaseUrl/api/main/methods/$command" `
        -Headers @{ Authorization = "Token $($env:PENPOT_ACCESS_TOKEN.Trim())"; Accept = 'application/json' } `
        -Body ([Text.Encoding]::UTF8.GetBytes(($body | ConvertTo-Json -Depth 50 -Compress))) -ContentType 'application/json' `
        -SkipHttpErrorCheck
    $content = Read-ResponseText $response
    if ([int]$response.StatusCode -ge 400) {
        throw "$command answered $([int]$response.StatusCode): $content"
    }
    # get-profile carries an email: it is not saved.
    if ($command -ne 'get-profile') { Save-Reply $command $content }
    if ([string]::IsNullOrWhiteSpace($content)) { return $null }
    return $content | ConvertFrom-Json -Depth 100
}

function Start-Mcp($repoRoot, $penpotBaseUrl, $penpotTokenFile, $sessionTokenFile, $managerTokenFile, $listenPort, $logDir) {
    $env:PENPOT_BASE_URL = $penpotBaseUrl
    $env:PENPOT_ACCESS_TOKEN_FILE = $penpotTokenFile
    $env:PENPOT_MCP_SESSION_TOKEN_FILE = $sessionTokenFile
    $env:PENPOT_MCP_MANAGER_TOKEN_FILE = $managerTokenFile
    $env:Penpot__DrawThroughApi = 'true'
    $env:ASPNETCORE_URLS = "http://127.0.0.1:$listenPort"
    Remove-Item Env:\MSBuildSDKsPath -ErrorAction SilentlyContinue
    $out = Join-Path $logDir 'mcp-out.log'
    $err = Join-Path $logDir 'mcp-err.log'
    $script:LogFiles = @($out, $err)
    $script:McpProcess = Start-Process -FilePath 'dotnet' -PassThru -NoNewWindow `
        -ArgumentList @('run', '--no-launch-profile', '--project', (Join-Path $repoRoot 'src/PenpotMcp'), '-c', 'Debug') `
        -RedirectStandardOutput $out -RedirectStandardError $err
    $deadline = (Get-Date).AddSeconds(120)
    while ((Get-Date) -lt $deadline) {
        if ($script:McpProcess.HasExited) { break }
        try {
            $health = Invoke-RestMethod -Uri "http://127.0.0.1:$listenPort/health" -TimeoutSec 2
            if ($health.status -eq 'ok') { return }
        } catch { }
        Start-Sleep -Milliseconds 500
    }
    $tail = ($script:LogFiles | ForEach-Object { if (Test-Path $_) { Get-Content -LiteralPath $_ -Tail 20 } }) -join "`n"
    throw "The MCP did not answer /health within 120 s. Last output:`n$tail"
}

function Stop-Mcp {
    if ($null -ne $script:McpProcess -and -not $script:McpProcess.HasExited) {
        try { $script:McpProcess.Kill($true) } catch { }
    }
}

# The server is stateless: tools/call works without initialize. The reply is JSON or one SSE "data:" line.
function Invoke-Tool($name, $arguments) {
    $script:Step++
    $request = @{ jsonrpc = '2.0'; id = $script:Step; method = 'tools/call'; params = @{ name = $name; arguments = $arguments } }
    $response = Invoke-WebRequest -Method Post -Uri "http://127.0.0.1:$($script:Port)/mcp" `
        -Headers @{ Authorization = "Bearer $($script:ManagerToken)"; Accept = 'application/json, text/event-stream' } `
        -Body ([Text.Encoding]::UTF8.GetBytes(($request | ConvertTo-Json -Depth 50 -Compress))) -ContentType 'application/json' `
        -SkipHttpErrorCheck
    $content = Read-ResponseText $response
    if ([int]$response.StatusCode -ge 400) { throw "tool $name answered HTTP $([int]$response.StatusCode): $content" }
    $json = $content.Trim()
    if (-not $json.StartsWith('{')) {
        $lines = @($json -split "`r?`n" | Where-Object { $_.StartsWith('data:') } | ForEach-Object { $_.Substring(5).Trim() } | Where-Object { $_.StartsWith('{') })
        if ($lines.Count -eq 0) { throw "tool ${name}: no JSON in the reply: $content" }
        $json = $lines[-1]
    }
    Save-Reply "tool-$name" $json
    $message = $json | ConvertFrom-Json -Depth 100
    $rpcError = Get-Prop $message 'error'
    if ($null -ne $rpcError) { throw "tool $name failed: $($rpcError.message)" }
    $result = $message.result
    $text = (@(Get-Prop $result 'content') | Where-Object { $_ -and (Get-Prop $_ 'text') } | ForEach-Object { $_.text }) -join "`n"
    if ((Get-Prop $result 'isError') -eq $true) { throw "tool $name failed: $text" }
    return $text
}

function Find-Shapes($file, $name, $type) {
    $found = @()
    foreach ($index in $file.data.pagesIndex.PSObject.Properties) {
        foreach ($o in $index.Value.objects.PSObject.Properties) {
            if ($o.Value.name -ceq $name -and ($null -eq $type -or $o.Value.type -eq $type)) { $found += $o.Value }
        }
    }
    return $found
}

$repoRoot = Split-Path -Parent $PSScriptRoot
$tempDir = Join-Path ([IO.Path]::GetTempPath()) ([guid]::NewGuid().ToString())
$stamp = Get-Date -Format 'yyyyMMdd-HHmmss'
$passedWithoutFonts = $false
try {
    New-Item -ItemType Directory -Force -Path $tempDir | Out-Null
    $penpotTokenFile = Join-Path $tempDir 'penpot-token.txt'
    $sessionTokenFile = Join-Path $tempDir 'session-token.txt'
    $managerTokenFile = Join-Path $tempDir 'manager-token.txt'
    $script:ManagerToken = [guid]::NewGuid().ToString()
    Set-Content -LiteralPath $penpotTokenFile -Value $env:PENPOT_ACCESS_TOKEN.Trim() -Encoding utf8NoBOM
    Set-Content -LiteralPath $sessionTokenFile -Value ([guid]::NewGuid().ToString()) -Encoding utf8NoBOM
    Set-Content -LiteralPath $managerTokenFile -Value $script:ManagerToken -Encoding utf8NoBOM

    $script:OutDir = Join-Path $PSScriptRoot ("out\Proof4-Draw-Components-" + $stamp)
    New-Item -ItemType Directory -Force -Path $script:OutDir | Out-Null

    Write-Host 'Starting the MCP locally (dotnet run)...'
    Start-Mcp $repoRoot $BaseUrl $penpotTokenFile $sessionTokenFile $managerTokenFile $Port $tempDir
    Write-Host "MCP answers on http://127.0.0.1:$Port"

    # a. Penpot side: project and the seed file
    $zero = '00000000-0000-0000-0000-000000000000'
    $profile = Invoke-Penpot 'get-profile' @{}
    if ($profile.id -eq $zero) {
        throw 'The token was refused: create a new access token in Penpot, Your account > Access tokens.'
    }
    Write-Host 'get-profile: token accepted'
    $teams = @(Invoke-Penpot 'get-teams' @{})
    $team = @($teams | Where-Object { (Get-Prop $_ 'isDefault') -eq $true })[0]
    if ($null -eq $team) { throw 'get-teams: no default team.' }
    $projectName = "Essais MCP $stamp"
    $project = Invoke-Penpot 'create-project' @{ teamId = $team.id; name = $projectName }
    $seedName = "Essai amorce $stamp"
    $seed = Invoke-Penpot 'create-file' @{ name = $seedName; projectId = $project.id }
    $null = Invoke-Penpot 'set-file-shared' @{ id = $seed.id; isShared = $true }
    Write-Host "project $projectName, seed file $seedName"

    # b. design system and application, through new_application
    $dsName = "Essai DS $stamp"
    $appName = "Essai app $stamp"
    Write-Host (Invoke-Tool 'new_application' @{ name = $dsName; project = $projectName; design_system = $seedName })
    $projectFiles = @(Invoke-Penpot 'get-project-files' @{ projectId = $project.id })
    $dsFile = @($projectFiles | Where-Object { $_.name -ceq $dsName })[0]
    if ($null -eq $dsFile) { throw "get-project-files: no file named $dsName." }
    $null = Invoke-Penpot 'set-file-shared' @{ id = $dsFile.id; isShared = $true }
    Write-Host (Invoke-Tool 'new_application' @{ name = $appName; project = $projectName; design_system = $dsName })
    $projectFiles = @(Invoke-Penpot 'get-project-files' @{ projectId = $project.id })
    $appFile = @($projectFiles | Where-Object { $_.name -ceq $appName })[0]
    if ($null -eq $appFile) { throw "get-project-files: no file named $appName." }

    # c. a reference page "Composants" in the design system
    $taskId = 'bafyrei' + ('a' * 52)
    Write-Host (Invoke-Tool 'open_exploration' @{ application = $dsName; task_id = $taskId; task_title = 'Composants' })
    Write-Host (Invoke-Tool 'put_in_reference' @{ application = $dsName; exploration_page = 'Composants' })

    # d. fonts
    $variants = @(Invoke-Penpot 'get-font-variants' @{ fileId = $dsFile.id })
    function Test-Font($family, $weight) {
        foreach ($v in $variants) {
            $w = 0
            if ([string](Get-Prop $v 'fontFamily') -ieq $family -and [int]::TryParse([string](Get-Prop $v 'fontWeight'), [ref]$w) -and $w -eq $weight) { return $true }
        }
        return $false
    }
    $fonts = (Test-Font 'Segoe Fluent Icons' 400) -and (Test-Font 'Segoe UI' 400) -and (Test-Font 'Segoe UI' 600)
    if (-not $fonts) { Write-Host 'WARN: fonts not uploaded, the icon and the team-font text are skipped' }

    # e. one draw_shapes call with every feature
    $titre = [ordered]@{
        kind = 'text'; name = 'Titre'; x = 20; y = 280; width = 200; height = 40; inside = 'Formes'
        text = 'Bonjour'; text_align = 'center'; vertical_align = 'center'
    }
    if ($fonts) { $titre.font = 'Segoe UI'; $titre.font_weight = 600; $titre.fill = '#E4000000' }
    $shapes = @(
        [ordered]@{ kind = 'board'; name = 'Formes'; x = 0; y = 0; width = 800; height = 400 },
        [ordered]@{
            kind = 'rectangle'; name = 'Carte'; x = 20; y = 20; width = 200; height = 120; inside = 'Formes'
            radius = 8; fill = '#B3FFFFFF'; stroke = '#0F000000'; stroke_width = 1; opacity = 0.9
            shadow = @(@{ x = 0; y = 8; blur = 16; color = '#24000000' }); background_blur = 30
        },
        [ordered]@{ kind = 'rectangle'; name = 'Onglet'; x = 260; y = 20; width = 120; height = 40; inside = 'Formes'; radius = @(8, 8, 0, 0); fill = '#FF0067C0' },
        [ordered]@{
            kind = 'ellipse'; name = 'Rond'; x = 420; y = 20; width = 100; height = 100; inside = 'Formes'
            stroke_gradient = @{ from = @(0.5, 1); to = @(0.5, 0); stops = @(@{ offset = 0; color = '#29000000' }, @{ offset = 1; color = '#0F000000' }) }
        },
        [ordered]@{
            kind = 'rectangle'; name = 'Dégradé'; x = 560; y = 20; width = 200; height = 120; inside = 'Formes'
            fill_gradient = @{ from = @(0, 0); to = @(1, 1); stops = @(@{ offset = 0; color = '#FF0067C0' }, @{ offset = 1; color = '#FF003E92' }) }
        },
        $titre
    )
    if ($fonts) {
        $shapes += [ordered]@{ kind = 'icon'; name = 'Réglages'; x = 260; y = 280; width = 24; height = 24; inside = 'Formes'; glyph = 'E713'; font_size = 24 }
    }
    Write-Host (Invoke-Tool 'draw_shapes' @{ application = $dsName; page = 'Composants'; shapes = $shapes })

    # f. a button, a variant set, and their components
    $shapes = @(
        [ordered]@{ kind = 'board'; name = 'Bouton'; x = 0; y = 500; width = 120; height = 32 },
        [ordered]@{ kind = 'rectangle'; name = 'Fond bouton'; x = 0; y = 500; width = 120; height = 32; inside = 'Bouton'; radius = 4; fill = '#FF0067C0' },
        [ordered]@{ kind = 'text'; name = 'Libellé bouton'; x = 0; y = 500; width = 120; height = 32; inside = 'Bouton'; text = 'Bouton'; fill = '#FFFFFFFF'; text_align = 'center'; vertical_align = 'center' },
        [ordered]@{ kind = 'board'; name = 'Bouton / Accent'; x = 200; y = 500; width = 500; height = 60 },
        [ordered]@{ kind = 'board'; name = 'Rest'; x = 210; y = 510; width = 120; height = 32; inside = 'Bouton / Accent' },
        [ordered]@{ kind = 'board'; name = 'Hover'; x = 340; y = 510; width = 120; height = 32; inside = 'Bouton / Accent' },
        [ordered]@{ kind = 'board'; name = 'Disabled'; x = 470; y = 510; width = 120; height = 32; inside = 'Bouton / Accent' },
        [ordered]@{ kind = 'rectangle'; name = 'Fond rest'; x = 210; y = 510; width = 120; height = 32; inside = 'Rest'; radius = 4; fill = '#FF0067C0' },
        [ordered]@{ kind = 'rectangle'; name = 'Fond hover'; x = 340; y = 510; width = 120; height = 32; inside = 'Hover'; radius = 4; fill = '#FF003E92' },
        [ordered]@{ kind = 'rectangle'; name = 'Fond disabled'; x = 470; y = 510; width = 120; height = 32; inside = 'Disabled'; radius = 4; fill = '#33000000' }
    )
    Write-Host (Invoke-Tool 'draw_shapes' @{ application = $dsName; page = 'Composants'; shapes = $shapes })
    Write-Host (Invoke-Tool 'make_component' @{ application = $dsName; page = 'Composants'; board = 'Bouton' })
    Write-Host (Invoke-Tool 'make_component' @{
            application = $dsName; page = 'Composants'; board = 'Bouton / Accent'
            variants = @(
                @{ board = 'Rest'; properties = @{ State = 'Rest' } },
                @{ board = 'Hover'; properties = @{ State = 'Hover' } },
                @{ board = 'Disabled'; properties = @{ State = 'Disabled' } }
            )
        })

    # g. the application uses the components
    Write-Host (Invoke-Tool 'open_exploration' @{ application = $appName; task_id = $taskId; task_title = 'Essai preuve' })
    $shapes = @(
        [ordered]@{ kind = 'board'; name = 'Écran'; x = 0; y = 0; width = 600; height = 300 },
        [ordered]@{ kind = 'component'; name = 'Bouton'; component = 'Bouton'; x = 20; y = 20; width = 120; height = 32; inside = 'Écran' },
        [ordered]@{ kind = 'component'; name = 'Bouton / Accent'; component = 'Bouton / Accent'; variant = @{ State = 'Hover' }; x = 200; y = 20; width = 120; height = 32; inside = 'Écran' }
    )
    Write-Host (Invoke-Tool 'draw_shapes' @{ application = $appName; page = 'Essai preuve'; shapes = $shapes })

    # h. read back and check
    $ds = Invoke-Penpot 'get-file' @{ id = $dsFile.id }
    $app = Invoke-Penpot 'get-file' @{ id = $appFile.id }

    $carte = @(Find-Shapes $ds 'Carte' 'rect')[0]
    Assert-Check 'Carte exists' ($null -ne $carte)
    Assert-Check 'Carte corners are all 8' ($carte.r1 -eq 8 -and $carte.r2 -eq 8 -and $carte.r3 -eq 8 -and $carte.r4 -eq 8)
    Assert-Check 'Carte has one inner stroke of opacity ~0.059' (@($carte.strokes).Count -eq 1 -and $carte.strokes[0].strokeAlignment -eq 'inner' -and [math]::Abs($carte.strokes[0].strokeOpacity - 0.059) -lt 0.005)
    Assert-Check 'Carte opacity is 0.9' ([math]::Abs($carte.opacity - 0.9) -lt 0.001)
    Assert-Check 'Carte has a drop shadow' (@($carte.shadow).Count -ge 1 -and $carte.shadow[0].style -eq 'drop-shadow')
    Assert-Check 'Carte background blur is 30' ((Get-Prop (Get-Prop $carte 'backgroundBlur') 'value') -eq 30)
    Assert-Check 'Carte fill opacity is ~0.702' ([math]::Abs($carte.fills[0].fillOpacity - 0.702) -lt 0.005)

    $onglet = @(Find-Shapes $ds 'Onglet' 'rect')[0]
    Assert-Check 'Onglet has top corners 8 and bottom corners 0' ($null -ne $onglet -and $onglet.r1 -eq 8 -and $onglet.r3 -eq 0)

    $rond = @(Find-Shapes $ds 'Rond' $null)[0]
    Assert-Check 'Rond is a circle with a gradient stroke' ($null -ne $rond -and $rond.type -eq 'circle' -and $null -ne (Get-Prop $rond.strokes[0] 'strokeColorGradient'))

    $degrade = @(Find-Shapes $ds 'Dégradé' 'rect')[0]
    Assert-Check 'Dégradé has a linear gradient fill and no plain color' ($null -ne $degrade -and (Get-Prop (Get-Prop $degrade.fills[0] 'fillColorGradient') 'type') -eq 'linear' -and $null -eq (Get-Prop $degrade.fills[0] 'fillColor'))

    $titreShape = @(Find-Shapes $ds 'Titre' 'text')[0]
    Assert-Check 'Titre is centred horizontally and vertically' ($null -ne $titreShape -and
        $titreShape.content.children[0].children[0].textAlign -eq 'center' -and $titreShape.content.verticalAlign -eq 'center')

    if ($fonts) {
        $icon = @(Find-Shapes $ds 'Réglages' 'text')[0]
        $leaf = $icon.content.children[0].children[0].children[0]
        Assert-Check 'the icon is the character U+E713' ($leaf.text -ceq [string][char]0xE713)
        Assert-Check 'the icon font is a custom team font' (([string]$leaf.fontId).StartsWith('custom-'))
    }

    $components = @($ds.data.components.PSObject.Properties | ForEach-Object { $_.Value })
    $bouton = @($components | Where-Object { $_.name -ceq 'Bouton' })
    Assert-Check 'the design system holds the component Bouton, not a variant' ($bouton.Count -ge 1 -and $null -eq (Get-Prop $bouton[0] 'variantId'))
    $accents = @($components | Where-Object { $_.name -ceq 'Accent' -and (Get-Prop $_ 'path') -ceq 'Bouton' })
    Assert-Check 'three components Accent under the path Bouton' ($accents.Count -eq 3)
    $container = @(Find-Shapes $ds 'Bouton / Accent' 'frame')[0]
    Assert-Check 'the board Bouton / Accent is a variant container' ($null -ne $container -and $container.isVariantContainer -eq $true)
    Assert-Check 'the three variants point at that container' (@($accents | Where-Object { (Get-Prop $_ 'variantId') -eq $container.id }).Count -eq 3)

    # The Hover component: its variant properties name Hover, or else its main board is called Hover.
    $hover = @($accents | Where-Object { (ConvertTo-Json (Get-Prop $_ 'variantProperties') -Depth 10 -Compress) -match '"Hover"' })
    if ($hover.Count -ne 1) {
        $hover = @($accents | Where-Object {
                $mainId = Get-Prop $_ 'mainInstanceId'
                @(Find-Shapes $ds 'Hover' $null | Where-Object { $_.id -eq $mainId }).Count -eq 1
            })
    }
    Assert-Check 'the Hover variant component is found' ($hover.Count -eq 1)
    $instances = @()
    foreach ($index in $app.data.pagesIndex.PSObject.Properties) {
        if ($index.Value.name -ceq 'Essai preuve') {
            foreach ($o in $index.Value.objects.PSObject.Properties) {
                if ((Get-Prop $o.Value 'componentId') -eq $hover[0].id) { $instances += $o.Value }
            }
        }
    }
    Assert-Check 'the page Essai preuve holds an instance of the Hover component' ($instances.Count -ge 1)

    # i. what to look at
    Write-Host ''
    Write-Host "Open in Penpot, project ""$projectName"":"
    Write-Host "  - $dsName, page Composants: the shadow and the blur of Carte, the gradients of Rond and Dégradé, the centred text Titre, the icon Réglages, and in the Assets panel the component Bouton and the variant set Bouton / Accent (Rest, Hover, Disabled)."
    Write-Host "  - $appName, page Essai preuve: the board Écran with the button and the Hover variant."
    Write-Host 'Nothing was deleted in Penpot: you may delete the test project afterwards.'
    Write-Host "Replies saved in $($script:OutDir)"
    $passedWithoutFonts = -not $fonts
    if ($passedWithoutFonts) { Write-Host 'PROOF PASSED WITHOUT FONTS' } else { Write-Host 'PROOF PASSED' }
}
finally {
    Stop-Mcp
    if (Test-Path -LiteralPath $tempDir) {
        for ($i = 0; $i -lt 10; $i++) {
            try { Remove-Item -LiteralPath $tempDir -Recurse -Force -ErrorAction Stop; break } catch { Start-Sleep -Milliseconds 500 }
        }
    }
}
