<#
.SYNOPSIS
  The one command of the ASR LoRA trial: model pass, pair selection, LoRA training, ONNX export, base-vs-tuned WER.
.DESCRIPTION
  Each step is skipped when its output already exists, unless -Force. Outputs live in
  %LOCALAPPDATA%\Deckle\benchmark\asr-lora (DATA), never in the repository. The console shows counts,
  losses and WER figures only. -Smoke runs train_lora.py --smoke (10 steps on 8 segments) to prove the
  pipeline and measure the GPU time. -SkipModelPass reuses an existing model-pass.jsonl as is.
#>
[CmdletBinding()]
param(
    [string]$RunId = (Get-Date -Format 'yyyyMMdd-HHmmss'),
    [switch]$Smoke,
    [switch]$SkipModelPass,
    [switch]$Force
)
$ErrorActionPreference = 'Stop'

$Here = $PSScriptRoot
$Repo = (Resolve-Path (Join-Path $Here '..\..')).Path
$Data = Join-Path $env:LOCALAPPDATA 'Deckle\benchmark\asr-lora'
$Py = Join-Path $Data 'venv\Scripts\python.exe'
# The base is the Parakeet folder Deckle's dictation loads, read from its transcription settings.
$TranscriptionSettings = Join-Path $env:LOCALAPPDATA 'Deckle\modules\transcription\settings.json'
$BaseModel = (Get-Content -Raw $TranscriptionSettings | ConvertFrom-Json).engine.parakeetModelDirectory
if (-not $BaseModel -or -not (Test-Path $BaseModel)) { throw "Dossier du modèle Parakeet introuvable dans $TranscriptionSettings." }
$Exe = Join-Path $Repo 'artifacts\bin\Transcribe\debug\Transcribe.exe'
if ($Smoke -and -not $PSBoundParameters.ContainsKey('RunId')) { $RunId = "smoke-$RunId" }
$ModelDir = Join-Path $Data "models\$RunId"
$RunDir = Join-Path $Data "runs\$RunId"

# Step 0: prerequisites, one French line each.
if (-not (Test-Path $Py)) { Write-Host "Étape manquante : l'environnement Python n'existe pas, lancer d'abord benchmark\asr-lora\setup-env.ps1 -Apply."; exit 1 }
if (-not (Test-Path (Join-Path $Data 'base\parakeet-tdt-0.6b-v3-ultra.nemo'))) { Write-Host "Étape manquante : le checkpoint .nemo de base n'est pas téléchargé, lancer setup-env.ps1 -Apply."; exit 1 }
if (-not (Test-Path (Join-Path $Data 'heldout-ref.jsonl'))) {
    $Dl = Join-Path ([Environment]::GetFolderPath('UserProfile')) 'Downloads'
    $Found = if (Test-Path $Dl) { Get-ChildItem -Path $Dl -Filter 'heldout-ref*.jsonl' -File -ErrorAction SilentlyContinue | Sort-Object LastWriteTime -Descending | Select-Object -First 1 }
    if ($Found) {
        Copy-Item -LiteralPath $Found.FullName -Destination (Join-Path $Data 'heldout-ref.jsonl')
        Write-Host "La référence relue a été reprise depuis Téléchargements ($($Found.Name))."
    }
}
if (-not (Test-Path (Join-Path $Data 'heldout-ref.jsonl'))) { Write-Host "Étape manquante : heldout-ref.jsonl n'existe pas, produire d'abord la référence relue des prises mises de côté."; exit 1 }
if (-not (Test-Path (Join-Path $Data 'heldout.jsonl'))) { Write-Host "Étape manquante : heldout.jsonl (liste des prises mises de côté) n'existe pas, le produire d'abord."; exit 1 }

function Invoke-Checked {
    param([string]$What, [scriptblock]$Block)
    & $Block
    if ($LASTEXITCODE -ne 0) { Write-Host "Échec à l'étape : $What (code $LASTEXITCODE)."; exit 1 }
}
function Step([string]$Text) { Write-Host ''; Write-Host "== $Text" }
function Needed([string]$Path) { return $Force -or -not (Test-Path $Path) }

if (-not (Test-Path $Exe)) {
    Step 'Compilation du harnais Transcribe'
    Push-Location $Repo
    try { Invoke-Checked 'compilation de Transcribe' { & (Join-Path $Repo 'scripts\build-locked.ps1') -Project 'benchmark\asr-lora\Transcribe\Transcribe.csproj' } }
    finally { Pop-Location }
    if (-not (Test-Path $Exe)) { Write-Host "Échec : Transcribe.exe est introuvable après la compilation."; exit 1 }
}

# Step 1: model pass (base model on every candidate take).
$CandList = Join-Path $Data 'candidates-list.jsonl'
$ModelPass = Join-Path $Data 'model-pass.jsonl'
if (-not $SkipModelPass) {
    Step '1. Passe du modèle de base sur les prises candidates'
    if (Needed $ModelPass) {
        if (-not (Test-Path $CandList)) {
            if (-not (Test-Path (Join-Path $Data 'candidates.jsonl'))) {
                Invoke-Checked 'select_pairs (liste des candidats)' { & $Py (Join-Path $Here 'select_pairs.py') }
            }
            # Only the id and the wav path are kept; the corpus text in candidates.jsonl is never shown.
            $n = 0
            $lines = foreach ($l in [System.IO.File]::ReadLines((Join-Path $Data 'candidates.jsonl'))) {
                if (-not $l.Trim()) { continue }
                $c = $l | ConvertFrom-Json
                $n++
                @{ transcription_id = $c.transcription_id; audio_filepath = $c.wav } | ConvertTo-Json -Compress
            }
            [System.IO.File]::WriteAllLines($CandList, [string[]]@($lines), (New-Object System.Text.UTF8Encoding($false)))
            Write-Host "   $n prises dans candidates-list.jsonl"
        }
        Invoke-Checked 'passe du modèle' { & $Exe --model-dir $BaseModel --list $CandList --out $ModelPass --device dml }
    } else { Write-Host '   déjà faite, ignorée' }
}

# Step 2: segments and training manifest.
Step '2. Segments et manifeste d''entraînement'
$Manifest = Join-Path $Data 'manifest-train.jsonl'
if ((Needed $Manifest) -or ((Test-Path $ModelPass) -and ((Get-Item $ModelPass).LastWriteTime -gt (Get-Item $Manifest).LastWriteTime))) {
    Invoke-Checked 'select_pairs' { & $Py (Join-Path $Here 'select_pairs.py') }
} else { Write-Host '   déjà fait, ignoré' }

# Step 3: training.
Step "3. Entraînement LoRA ($RunId)"
$Merged = Join-Path $ModelDir 'merged.nemo'
if (Needed $Merged) {
    $trainArgs = @('--manifest', $Manifest, '--base-nemo', (Join-Path $Data 'base\parakeet-tdt-0.6b-v3-ultra.nemo'), '--out-dir', $ModelDir)
    if ($Smoke) { $trainArgs += '--smoke' }
    Invoke-Checked 'entraînement' { & $Py (Join-Path $Here 'train_lora.py') @trainArgs }
} else { Write-Host '   déjà fait, ignoré' }

# Step 4: ONNX export.
Step '4. Export ONNX FP32'
$OnnxDir = Join-Path $ModelDir 'onnx'
if (Needed (Join-Path $OnnxDir 'fp32\encoder-model.onnx')) {
    Invoke-Checked 'export ONNX' { & $Py (Join-Path $Here 'export_onnx.py') --merged-nemo $Merged --out-dir $OnnxDir --base-model-dir $BaseModel }
} else { Write-Host '   déjà fait, ignoré' }

# Step 5: held-out transcription with Deckle's own runtime, base then tuned.
Step '5. Transcription des prises mises de côté (modèle de base puis modèle ajusté)'
New-Item -ItemType Directory -Force -Path $RunDir | Out-Null
$Held = Join-Path $Data 'heldout.jsonl'
$HypBase = Join-Path $RunDir 'hyp-base.jsonl'
$HypTuned = Join-Path $RunDir 'hyp-tuned.jsonl'
if (Needed $HypBase) { Invoke-Checked 'transcription (base)' { & $Exe --model-dir $BaseModel --list $Held --out $HypBase --device dml --lexicon-from-settings } }
if (Needed $HypTuned) { Invoke-Checked 'transcription (ajusté)' { & $Exe --model-dir $OnnxDir --list $Held --out $HypTuned --device dml --lexicon-from-settings } }

# Step 6: WER.
Step '6. Taux d''erreur de mots'
$Result = Join-Path $RunDir 'result.txt'
$out = & $Py (Join-Path $Here 'wer.py') --ref (Join-Path $Data 'heldout-ref.jsonl') --hyp "base=$HypBase" "tuned=$HypTuned"
if ($LASTEXITCODE -ne 0) { Write-Host "Échec à l'étape : calcul du WER."; exit 1 }
$out | Out-File -FilePath $Result -Encoding utf8
$out | ForEach-Object { Write-Host $_ }
$wb = ($out | Where-Object { $_ -match '^wer_percent base (\S+)' } | ForEach-Object { $Matches[1] })
$wt = ($out | Where-Object { $_ -match '^wer_percent tuned (\S+)' } | ForEach-Object { $Matches[1] })
Write-Host ''
$tag = if ($Smoke) { ' (essai court, 10 pas : seul le fonctionnement du circuit compte)' } else { '' }
Write-Host "Résumé $RunId$tag : WER base $wb %, WER ajusté $wt % ; détail dans runs\$RunId\result.txt."
