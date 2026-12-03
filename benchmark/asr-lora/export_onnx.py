"""Export a merged FP32 .nemo to the ONNX folder layout Deckle loads, following Olicorne's recipe.

Usage (venv of setup-env.ps1):
  python export_onnx.py --merged-nemo DATA\\models\\<run-id>\\merged.nemo --out-dir DATA\\models\\<run-id>\\onnx

Olicorne's recipe (README of parakeet-tdt-0.6b-v3-ultra-onnx, revision db1fd7a2...): NeMo
export_onnx.py --web-optimized, then scripts/build-from-nemo-export.sh. The part Deckle's fp32
runtime needs is reproduced here with the same scripts, downloaded at that revision by
setup-env.ps1 into DATA\\base\\olicorne-scripts:
  1. NeMo model.export() -> encoder-model.onnx + decoder_joint-model.onnx (one file per tensor)
  2. consolidate-external-data.py : one .data sidecar per graph
  3. zero-mantissa-bits.py (12 bits): the rounding applied to the base model's weights, so base
     and tuned differ by the training only (--mantissa-bits 0 skips it)
  4. shard-fp32.py : encoder-model.onnx.data.000 / .001 (under 1.5 GB each)
  5. decoder: round, consolidate, ban-unk.py (joint <unk> bias -1e4)
  6. vocab.txt, nemo128.onnx, config.json copied from the base folder
NOT reproduced (graph speed-ups for WebGPU, not used by Deckle): fold + rel_shift rewrite (they
need onnxsim), decoder LSE/top-K surgery (Deckle never requests those outputs), int8/fp16/w4a8.
Then a parity check with onnxruntime (CPU) when it is installed.

PRIVACY: prints counts, shapes and figures only.
"""
import argparse
import glob
import os
import shutil
import subprocess
import sys

DATA = os.path.join(os.environ.get("LOCALAPPDATA", "."), "Deckle", "benchmark", "asr-lora")
def base_model_dir():
    """The Parakeet folder Deckle's dictation loads, read from its transcription settings."""
    path = os.path.join(os.environ.get("LOCALAPPDATA", "."), "Deckle", "modules", "transcription", "settings.json")
    try:
        import json
        with open(path, encoding="utf-8-sig") as f:
            return (json.load(f).get("engine") or {}).get("parakeetModelDirectory") or None
    except (OSError, ValueError):
        return None


BASE_MODEL_DIR = base_model_dir()


def run(script, *args):
    cmd = [sys.executable, os.path.join(SCRIPTS, script), *map(str, args)]
    print("  $ %s %s" % (script, " ".join(os.path.basename(str(x)) if os.sep in str(x) else str(x) for x in args)), flush=True)
    r = subprocess.run(cmd, cwd=WORK_CWD)
    if r.returncode != 0:
        raise SystemExit("step failed: %s (exit %d)" % (script, r.returncode))


def main(argv=None):
    global SCRIPTS, WORK_CWD
    ap = argparse.ArgumentParser(description=__doc__.split("\n")[0])
    ap.add_argument("--merged-nemo", required=True)
    ap.add_argument("--out-dir", required=True)
    ap.add_argument("--base-model-dir", default=BASE_MODEL_DIR, help="folder with vocab.txt, nemo128.onnx, config.json")
    ap.add_argument("--scripts-dir", default=os.path.join(DATA, "base", "olicorne-scripts"))
    ap.add_argument("--mantissa-bits", type=int, default=12)
    ap.add_argument("--tolerance", type=float, default=5e-2, help="max abs encoder difference accepted by the parity check")
    ap.add_argument("--keep-work", action="store_true")
    a = ap.parse_args(argv)
    SCRIPTS = a.scripts_dir
    out = os.path.abspath(a.out_dir)
    work = os.path.join(os.path.dirname(out), "onnx-work")
    WORK_CWD = os.path.dirname(out)
    need = ["consolidate-external-data.py", "shard-fp32.py", "ban-unk.py"] + (["zero-mantissa-bits.py"] if a.mantissa_bits else [])
    missing = [n for n in need if not os.path.isfile(os.path.join(SCRIPTS, n))]
    if missing:
        print("Missing Olicorne scripts %s in the scripts folder: run setup-env.ps1 -Apply." % missing)
        return 2
    if not os.path.isfile(os.path.join(a.base_model_dir, "vocab.txt")):
        print("The base model folder has no vocab.txt.")
        return 2

    for d in (out, work):
        if os.path.isdir(d):
            shutil.rmtree(d)
    raw = os.path.join(work, "raw")
    enc_dir = os.path.join(work, "enc")
    os.makedirs(raw)
    os.makedirs(enc_dir)
    os.makedirs(os.path.join(out, "fp32"))

    import torch
    from nemo.collections.asr.models import ASRModel
    print("1. NeMo export of the merged model (CPU, FP32)")
    model = ASRModel.restore_from(a.merged_nemo, map_location="cpu")
    model.eval()
    model.export(os.path.join(raw, "model.onnx"))
    enc_raw = glob.glob(os.path.join(raw, "encoder-*.onnx"))
    dec_raw = glob.glob(os.path.join(raw, "decoder_joint-*.onnx"))
    if len(enc_raw) != 1 or len(dec_raw) != 1:
        print("The NeMo export did not produce one encoder and one decoder_joint graph: found %d and %d."
              % (len(enc_raw), len(dec_raw)))
        return 3
    print("   encoder graph and decoder_joint graph written")

    print("2-4. encoder: consolidate, round, shard")
    enc_one = os.path.join(enc_dir, "encoder-model.onnx")
    run("consolidate-external-data.py", enc_raw[0], enc_one)
    if a.mantissa_bits:
        run("zero-mantissa-bits.py", enc_one, "--inplace", "--no-compression-test", "--bits", a.mantissa_bits)
    run("shard-fp32.py", "--model-dir", enc_dir, "--out-dir", os.path.join(out, "fp32"), "--encoder", "encoder-model.onnx")

    print("5. decoder: round, consolidate, ban <unk>")
    dec_src = dec_raw[0]
    if a.mantissa_bits:
        dec_src = os.path.join(work, "dec.zm.onnx")
        run("zero-mantissa-bits.py", dec_raw[0], "-o", dec_src, "--no-compression-test", "--bits", a.mantissa_bits)
    dec_out = os.path.join(out, "fp32", "decoder_joint-model.onnx")
    run("consolidate-external-data.py", dec_src, dec_out)
    shutil.copy2(os.path.join(a.base_model_dir, "vocab.txt"), os.path.join(out, "vocab.txt"))
    run("ban-unk.py", dec_out, dec_out, "--vocab", os.path.join(out, "vocab.txt"))

    print("6. root files from the base folder")
    for n in ("nemo128.onnx", "config.json"):
        src = os.path.join(a.base_model_dir, n)
        if os.path.isfile(src):
            shutil.copy2(src, os.path.join(out, n))
    # the tokenizer is untouched by LoRA: the base vocabulary must still match the model's
    with open(os.path.join(out, "vocab.txt"), encoding="utf-8") as f:
        n_vocab = sum(1 for _ in f)
    print("   vocab.txt lines: %d; model tokenizer size: %d" % (n_vocab, model.tokenizer.vocab_size))

    expected = ["vocab.txt", "nemo128.onnx", "config.json", "fp32/encoder-model.onnx", "fp32/encoder-model.onnx.data.000",
                "fp32/decoder_joint-model.onnx", "fp32/decoder_joint-model.onnx.data"]
    for rel in expected + ["fp32/encoder-model.onnx.data.001"]:
        p = os.path.join(out, *rel.split("/"))
        print("   %-40s %s" % (rel, "%.1f MB" % (os.path.getsize(p) / 1e6) if os.path.isfile(p) else "MISSING"))
    if any(not os.path.isfile(os.path.join(out, *r.split("/"))) for r in expected):
        print("Layout incomplete.")
        return 3
    extra = glob.glob(os.path.join(out, "fp32", "encoder-model.onnx.data.*"))
    if len(extra) != 2:
        print("WARNING: %d encoder shards instead of 2: Deckle names data.000 and data.001 (ParakeetModelFiles)." % len(extra))

    print("Parity check (onnxruntime CPU)")
    try:
        import onnxruntime as ort
        import numpy as np
    except ImportError:
        print("   skipped: onnxruntime is not installed in this environment")
        ort = None
    status = 0
    if ort is not None:
        so = ort.SessionOptions()
        so.intra_op_num_threads = 4
        enc = ort.InferenceSession(os.path.join(out, "fp32", "encoder-model.onnx"), so, providers=["CPUExecutionProvider"])
        rng = np.random.default_rng(0)
        feats = rng.standard_normal((1, 128, 400)).astype("float32")
        lens = np.array([400], dtype="int64")
        o_enc, o_len = enc.run(["outputs", "encoded_lengths"], {"audio_signal": feats, "length": lens})
        with torch.no_grad():
            t_enc, t_len = model.encoder(audio_signal=torch.from_numpy(feats), length=torch.from_numpy(lens))
        diff = float(np.abs(o_enc - t_enc.numpy()).max())
        print("   encoder: onnx %s vs torch %s, lengths %s vs %s, max abs diff %.2e, mean abs diff %.2e"
              % (tuple(o_enc.shape), tuple(t_enc.shape), o_len.tolist(), t_len.tolist(), diff,
                 float(np.abs(o_enc - t_enc.numpy()).mean())))
        if diff > a.tolerance or o_len.tolist() != t_len.tolist():
            print("   PARITY FAILED (tolerance %g)" % a.tolerance)
            status = 4
        del enc
        dec = ort.InferenceSession(dec_out, so, providers=["CPUExecutionProvider"])
        z = np.zeros((2, 1, 640), dtype="float32")
        res = dec.run(["outputs"], {"encoder_outputs": rng.standard_normal((1, 1024, 1)).astype("float32"),
                                    "targets": np.array([[7]], dtype="int32"), "target_length": np.array([1], dtype="int32"),
                                    "input_states_1": z, "input_states_2": z})[0]
        unk = float(res.reshape(-1)[0])
        ok = bool(np.isfinite(res).all()) and res.shape[-1] == 8198 and unk < -1000
        print("   decoder_joint: outputs %s finite %s, <unk> logit %.0f -> %s"
              % (tuple(res.shape), bool(np.isfinite(res).all()), unk, "ok" if ok else "FAILED"))
        if not ok:
            status = 4
    if not a.keep_work:
        shutil.rmtree(work, ignore_errors=True)
    print("export %s: %s" % ("done" if status == 0 else "finished with a failed check", out))
    return status


SCRIPTS = WORK_CWD = ""

if __name__ == "__main__":
    sys.exit(main())
