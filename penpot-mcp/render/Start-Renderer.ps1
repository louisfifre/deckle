<#
.SYNOPSIS
Starts the renderer of show_boards on this machine, so that it outlives the SSH session that starts it.

.DESCRIPTION
Run on win-serv, as main, from the folder that holds the published renderer (PenpotRender.dll) and
the public root certificate of Penpot's Caddy. The renderer token comes on standard input, from the
machine that starts it, and reaches the renderer through a named pipe: it is never written to disk.
The renderer is created through WMI, outside the SSH session's job, so it keeps running after the
session closes, until the machine restarts or -Stop is given. Its log goes to renderer.log beside it.

Example, from the main desktop:
  ssh deb-serv 'sudo cat /srv/penpot/work-mcp/secrets/render-token' |
    ssh win-serv 'pwsh -NoProfile -File $env:TEMP\penpot-render\Start-Renderer.ps1'

.PARAMETER Stop
Stops the renderer started from this folder, and starts nothing.
#>
param(
    [string]$Mcp = 'https://deb-serv.home:8443/work-mcp',
    [string]$Penpot = 'https://deb-serv.home:8443',
    [string]$Root = 'penpot-root-ca.crt',
    [switch]$Stop
)
$ErrorActionPreference = 'Stop'
$here = $PSScriptRoot
$dll = Join-Path $here 'PenpotRender.dll'

$running = Get-CimInstance Win32_Process -Filter "Name = 'dotnet.exe'" |
    Where-Object { $_.CommandLine -like "*PenpotRender.dll*" }
foreach ($p in $running) { Stop-Process -Id $p.ProcessId -Force; "stopped renderer $($p.ProcessId)" }
if ($Stop) { return }

$token = [Console]::In.ReadLine()
if ([string]::IsNullOrWhiteSpace($token)) { throw 'Give the renderer token on standard input.' }

$dotnet = (Get-Command dotnet).Source
$pipe = "penpot-render-$([guid]::NewGuid().ToString('N'))"
$log = Join-Path $here 'renderer.log'
$command = "cmd.exe /c `"`"$dotnet`" `"$dll`" --mcp $Mcp --penpot $Penpot --root `"$(Join-Path $here $Root)`" --token-pipe $pipe 2>> `"$log`"`""
$created = Invoke-CimMethod -ClassName Win32_Process -MethodName Create -Arguments @{ CommandLine = $command; CurrentDirectory = $here }
if ($created.ReturnValue -ne 0) { throw "WMI could not start the renderer (code $($created.ReturnValue))." }

$client = [System.IO.Pipes.NamedPipeClientStream]::new('.', $pipe, [System.IO.Pipes.PipeDirection]::Out)
$client.Connect(30000)
$writer = [System.IO.StreamWriter]::new($client)
$writer.WriteLine($token.Trim())
$writer.Dispose()
"started renderer (cmd $($created.ProcessId)); log: $log"
