---
name: ASR LoRA trial
description: Fine-tunes Deckle's dictation model (Parakeet TDT 0.6b v3) with a LoRA on the maintainer's own voice, exports it to FP32 ONNX and measures base against tuned word error rate through Deckle's own runtime.
module: benchmark
---

# ASR LoRA trial

One trial, run by one command, to learn whether a LoRA on the encoder of Parakeet TDT 0.6b v3, trained on
the maintainer's kept dictations, lowers the word error rate on held-out takes. Measurement goes through
Deckle's own runtime (the `Transcribe` harness: same mel front end, DirectML, greedy TDT decoder, lexicon
boost), not through NeMo.

## Privacy rule

The dictation corpus and the audio Deckle keeps are personal data. Every output of this folder (manifests,
segments, hypotheses, models, results) lands in `%LOCALAPPDATA%\Deckle\benchmark\asr-lora` (DATA), never in
the repository, and nothing is sent anywhere: the only network traffic is the downloads of `setup-env.ps1`
(wheels, the base checkpoint, six small scripts). Every script prints counts, losses and WER figures only,
never text, ids or file names. Do not open the files in DATA to look at them.

## Steps

0. `setup-env.ps1 -Apply` has been run, `heldout.jsonl` (the take list) and `heldout-ref.jsonl` (the reviewed
   reference, `{transcription_id, ref, status}`) exist in DATA.
1. Model pass: the base ONNX model through `Transcribe` on every candidate take → `model-pass.jsonl`
   (per-token probabilities, used by the selection).
2. `select_pairs.py`: segments of at most 20 s and `manifest-train.jsonl` (Whisper text kept where Parakeet agrees).
3. `train_lora.py`: LoRA rank 16, alpha 32, dropout 0.05 on the encoder Linear layers `self_attn.linear_q/k/v/out`
   and `feed_forward1/2.linear1/linear2` of the 24 conformer layers (192 modules; decoder, joint and
   preprocessor frozen). AdamW 1e-4, 10 % warmup then cosine, 3 epochs, 120 s of audio per optimizer step,
   SpecAugment off, 5 % of the takes held out as validation, best validation epoch kept, then `peft`
   `merge_and_unload` and a merged FP32 `merged.nemo`. The TDT loss is NeMo's own; off NVIDIA CUDA (this
   machine's AMD GPU, ROCm shows up as torch "cuda") the pure PyTorch implementation `tdt_pytorch` is used.
   bf16 autocast only if `torch.cuda.is_bf16_supported()`.
4. `export_onnx.py`: `merged.nemo` → FP32 ONNX in the layout Deckle loads (`vocab.txt`, `nemo128.onnx`,
   `config.json`, `fp32/encoder-model.onnx` + `.data.000/.001`, `fp32/decoder_joint-model.onnx` + `.data`),
   with the scripts of Olicorne's recipe; then an onnxruntime parity check.
5. `Transcribe` on `heldout.jsonl` with the base and the tuned folder, `--device dml --lexicon-from-settings`.
6. `wer.py`: substitutions, deletions, insertions, WER, relative change and a paired bootstrap 95 % interval of
   the difference over takes → `runs\<run-id>\result.txt`.

## The one command

```powershell
.\benchmark\asr-lora\run-trial.ps1                # full trial
.\benchmark\asr-lora\run-trial.ps1 -Smoke         # 10 steps on 8 segments: proves the pipeline, measures GPU time
```

Options: `-RunId`, `-Smoke`, `-SkipModelPass`, `-Force`. A step whose output exists is skipped unless `-Force`.
It ends with a French summary line holding the two WER figures. `wer.py` and `test_wer.py` need only the
standard library (`python -m unittest test_wer`).

## What must be installed first

`setup-env.ps1` without `-Apply` prints the plan with sizes. In short: a Python 3.12 venv in DATA; AMD's
ROCm 7.2.1 SDK wheels and PyTorch 2.9.1 for ROCm 7.2.1 (about 2.2 GB, from repo.radeon.com, needing AMD
graphics driver 26.2.2 or newer); `nemo_toolkit[asr]==2.7.3`, `peft`, `soundfile`, `onnx`, `onnxruntime` (CPU,
for the parity check), `loguru` from PyPI; the base `parakeet-tdt-0.6b-v3-ultra.nemo` (2.51 GB, revision
`db1fd7a2…`, the one Deckle pins); Olicorne's export scripts at the same revision. `setup-env.ps1 -Check`
prints the torch build, the GPU, bf16 support and a 2-second matmul test.

## GPU time

Not estimated here: the first `run-trial.ps1 -Smoke` measures the seconds per step on this machine (the pure
PyTorch TDT loss is slow, and `train-log.json` records `train_seconds`), and the full duration is that figure
times the optimizer steps of the manifest.

## Result and what to do with it

The tuned model is a merged FP32 ONNX folder, `DATA\models\<run-id>\onnx`. Deckle loads it by pointing
`parakeetModelDirectory` at that folder; whether to do so is the maintainer's decision, taken on `result.txt`.
