<#
.SYNOPSIS
  Sets up the Python environment of the ASR LoRA trial (benchmark/asr-lora): venv, ROCm PyTorch, NeMo, peft, base checkpoint.
.DESCRIPTION
  Without -Apply it only prints the plan: every step, its URL and the expected download size (HTTP HEAD
  requests, nothing is installed or downloaded). With -Apply it does the work. -Check prints the torch
  build, the GPU, bf16 support and runs a 2-second matmul test (it does load the GPU for 2 seconds).
  Everything lands in %LOCALAPPDATA%\Deckle\benchmark\asr-lora (DATA): venv\ and base\.
  The Python packages are the ones named in AMD's page
  https://rocm.docs.amd.com/projects/radeon-ryzen/en/latest/docs/install/installrad/windows/install-pytorch.html
  (ROCm 7.2.1 wheels, Python 3.12, graphics driver 26.2.2).
#>
[CmdletBinding()]
param(
    [switch]$Apply,
    [switch]$Check,
    # Python 3.12 interpreter; defaults to Scoop's python312.
    [string]$Python
)
$ErrorActionPreference = 'Stop'

$Data = Join-Path $env:LOCALAPPDATA 'Deckle\benchmark\asr-lora'
$Venv = Join-Path $Data 'venv'
$VenvPy = Join-Path $Venv 'Scripts\python.exe'
$Py312 = if ($Python) { $Python } else { Join-Path (scoop prefix python312) 'python.exe' }
$Rocm = 'https://repo.radeon.com/rocm/windows/rocm-rel-7.2.1'
$Rev = 'db1fd7a2d89672e8e52383505f0149076faab6f7'
$Hf = 'https://huggingface.co/Olicorne/parakeet-tdt-0.6b-v3-ultra-onnx'
$NemoUrl = "$Hf/resolve/$Rev/parakeet-tdt-0.6b-v3-ultra.nemo"
$NemoBytes = 2509281280
$NemoPath = Join-Path $Data 'base\parakeet-tdt-0.6b-v3-ultra.nemo'
$ScriptsDir = Join-Path $Data 'base\olicorne-scripts'
$OlicorneScripts = 'consolidate-external-data.py', 'shard-fp32.py', 'zero-mantissa-bits.py', 'ban-unk.py'

if ($Check) {
    if (-not (Test-Path $VenvPy)) { Write-Host "Pas d'environnement : lancer d'abord setup-env.ps1 -Apply."; exit 1 }
    $code = "import torch,time,importlib.metadata as m; print('torch',torch.__version__,'hip',torch.version.hip,'cuda',torch.version.cuda); ok=torch.cuda.is_available(); print('cuda_available',ok); d='cuda' if ok else 'cpu'; print('device',torch.cuda.get_device_name(0) if ok else 'none'); print('bf16_supported',torch.cuda.is_bf16_supported() if ok else False); a=torch.randn(2048,2048,device=d); t0=time.time(); n=[]; [(torch.mm(a,a), torch.cuda.synchronize() if ok else None, n.append(1)) for _ in iter(lambda: time.time()-t0<2, False)]; print('matmul_2s_iterations',len(n),'on',d); print({k: (m.version(k) if k in [x.metadata['Name'] for x in m.distributions()] else 'absent') for k in ['nemo_toolkit','peft','soundfile','onnx','onnxruntime','loguru']})"
    & $VenvPy -c $code
    exit $LASTEXITCODE
}

function Get-RemoteSize([string]$Url) {
    $len = & curl.exe -sIL $Url 2>$null | Where-Object { $_ -match '^(?i)content-length:' } | Select-Object -Last 1
    if ($len -match '(\d+)') { return [long]$Matches[1] }
    return $null
}
function Format-Size($b) { if ($null -eq $b) { 'size unknown' } elseif ($b -ge 1e9) { '{0:N2} GB' -f ($b / 1e9) } elseif ($b -ge 1e6) { '{0:N1} MB' -f ($b / 1e6) } else { '{0:N1} KB' -f ($b / 1e3) } }

$rocmPkgs = @(
    "$Rocm/rocm_sdk_core-7.2.1-py3-none-win_amd64.whl",
    "$Rocm/rocm_sdk_devel-7.2.1-py3-none-win_amd64.whl",
    "$Rocm/rocm_sdk_libraries_custom-7.2.1-py3-none-win_amd64.whl",
    "$Rocm/rocm-7.2.1.tar.gz")
$torchPkgs = @(
    "$Rocm/torch-2.9.1%2Brocm7.2.1-cp312-cp312-win_amd64.whl",
    "$Rocm/torchaudio-2.9.1%2Brocm7.2.1-cp312-cp312-win_amd64.whl",
    "$Rocm/torchvision-0.24.1%2Brocm7.2.1-cp312-cp312-win_amd64.whl")
# nemo_toolkit is pinned to the last 2.x release: train_lora.py and export_onnx.py use the 2.x module layout.
$pipPkgs = 'nemo_toolkit[asr]==2.7.3', 'peft', 'soundfile', 'onnx', 'onnxruntime', 'loguru'

$steps = @(
    @{ Title = '1. Python 3.12 venv'; Cmd = "$Py312 -m venv `"$Venv`""; Urls = @() },
    @{ Title = '2. AMD ROCm 7.2.1 SDK wheels (AMD page, step 1)'; Cmd = 'pip install --no-cache-dir <4 files>'; Urls = $rocmPkgs },
    @{ Title = '3. AMD PyTorch 2.9.1 for ROCm 7.2.1 (AMD page, step 2)'; Cmd = 'pip install --no-cache-dir <3 files>'; Urls = $torchPkgs },
    @{ Title = '4. NeMo, peft, soundfile, onnx, onnxruntime (CPU, parity check), loguru (Olicorne scripts) from PyPI'; Cmd = "pip install $($pipPkgs -join ' ')"; Urls = @() },
    @{ Title = '5. Base checkpoint at the revision Deckle pins'; Cmd = "curl.exe -L -C - -o `"$NemoPath`" <url>"; Urls = @($NemoUrl) },
    @{ Title = '6. Olicorne export scripts at the same revision (small, run by export_onnx.py)'; Cmd = "curl.exe -L -o <DATA>\base\olicorne-scripts\<name> <url>"; Urls = @($OlicorneScripts | ForEach-Object { "$Hf/resolve/$Rev/scripts/$_" }) }
)

if (-not $Apply) {
    Write-Host "PLAN ONLY (nothing is installed or downloaded). Data folder: $Data"
    $total = 0L
    foreach ($s in $steps) {
        Write-Host ''
        Write-Host $s.Title
        Write-Host "  command: $($s.Cmd)"
        foreach ($u in $s.Urls) {
            $n = Get-RemoteSize $u
            if ($null -ne $n) { $total += $n }
            Write-Host ("  {0}  {1}" -f (Format-Size $n), $u)
        }
    }
    Write-Host ''
    Write-Host ("Known downloads above: {0}. Step 4 sizes depend on pip's resolution of NeMo's dependencies (not measured by a HEAD request)." -f (Format-Size $total))
    Write-Host 'Prerequisites: AMD graphics driver 26.2.2 or newer (AMD page), Python 3.12 present (Scoop python312, or -Python).'
    Write-Host 'Run again with -Apply to do it, then with -Check.'
    exit 0
}

if (-not (Test-Path $Py312)) { throw "Python 3.12 not found at $Py312" }
New-Item -ItemType Directory -Force -Path $Data, (Join-Path $Data 'base'), $ScriptsDir | Out-Null
if (-not (Test-Path $VenvPy)) { & $Py312 -m venv $Venv; if ($LASTEXITCODE) { throw 'venv failed' } }
& $VenvPy -m pip install --upgrade pip
function Invoke-Pip { & $VenvPy -m pip install @args; if ($LASTEXITCODE) { throw 'pip install failed' } }
Invoke-Pip --no-cache-dir @rocmPkgs
Invoke-Pip --no-cache-dir @torchPkgs
# Pin the AMD torch builds so that resolving NeMo's dependencies cannot replace them with CUDA or CPU builds.
$Pins = Join-Path $Data 'torch-pins.txt'
& $VenvPy -m pip freeze | Where-Object { $_ -match '^(torch|torchaudio|torchvision)(==| @ )' } | Set-Content -Encoding utf8 $Pins
Invoke-Pip -c $Pins @pipPkgs
foreach ($n in $OlicorneScripts) {
    & curl.exe -sfL -o (Join-Path $ScriptsDir $n) "$Hf/resolve/$Rev/scripts/$n"
    if ($LASTEXITCODE) { throw "download of $n failed" }
}
if (-not (Test-Path $NemoPath) -or (Get-Item $NemoPath).Length -ne $NemoBytes) {
    & curl.exe -fL -C - -o $NemoPath $NemoUrl
    if ($LASTEXITCODE) { throw 'checkpoint download failed' }
}
if ((Get-Item $NemoPath).Length -ne $NemoBytes) { throw "checkpoint size is not $NemoBytes bytes" }
Write-Host 'Done. Run setup-env.ps1 -Check.'
