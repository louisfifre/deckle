"""LoRA fine-tuning of Parakeet TDT 0.6b v3 (encoder only) on a NeMo manifest, short hand-written loop.

Usage (venv of setup-env.ps1):
  python train_lora.py --manifest DATA\\manifest-train.jsonl --base-nemo DATA\\base\\parakeet-tdt-0.6b-v3-ultra.nemo
                       --out-dir DATA\\models\\<run-id> [--smoke] [--allow-cpu]

What it does: freezes the whole model, injects LoRA (peft) on the encoder Linear layers
  layers.N.self_attn.{linear_q,linear_k,linear_v,linear_out}   (NeMo multi_head_attention.py)
  layers.N.feed_forward{1,2}.{linear1,linear2}                 (NeMo conformer_modules.py)
trains them with the model's own TDT loss, keeps the epoch with the lowest validation loss
(validation = 5 % of the TAKES, never of the segments), then peft merge_and_unload and saves a
merged FP32 .nemo (merged.nemo) plus train-log.json in --out-dir.

TDT loss: NeMo's CUDA/numba TDT loss (loss_name "tdt") needs NVIDIA CUDA. When the device is not
NVIDIA CUDA (ROCm shows up as torch "cuda" with torch.version.hip set, or CPU), the pure PyTorch
implementation is used: loss_name "tdt_pytorch" (nemo/collections/asr/losses/rnnt.py,
RNNT_LOSS_RESOLVER["tdt_pytorch"] -> TDTLossPytorch in rnnt_pytorch.py). --loss overrides.

PRIVACY: the manifest holds personal text and audio paths. This script prints counts, losses and
timings only: no text, no ids, no file names.
"""
import argparse
import json
import math
import os
import random
import re
import sys
import time
from datetime import datetime

DATA = os.path.join(os.environ.get("LOCALAPPDATA", "."), "Deckle", "benchmark", "asr-lora")

# Names inside ConformerEncoder (the module peft receives), relative to model.encoder.
LORA_REGEX = r"layers\.\d+\.(self_attn\.(linear_q|linear_k|linear_v|linear_out)|feed_forward[12]\.(linear1|linear2))"
MODULES_PER_LAYER = 8  # 4 attention + 2 x 2 feed-forward


def take_of(entry):
    """The take a segment belongs to: explicit key, else the file name minus the segment index."""
    for k in ("take", "transcription_id"):
        if entry.get(k):
            return str(entry[k])
    path = entry["audio_filepath"]
    stem = os.path.splitext(os.path.basename(path))[0]
    if os.path.basename(os.path.dirname(path)).lower() == "segments":
        stem = re.sub(r"_\d+$", "", stem)  # select_pairs writes segments/<transcription_id>_<k>.wav
    return stem


def read_manifest(path, max_seg):
    import soundfile as sf
    rows, too_long, unreadable = [], 0, 0
    with open(path, encoding="utf-8") as f:
        for line in f:
            if not line.strip():
                continue
            e = json.loads(line)
            try:
                info = sf.info(e["audio_filepath"])
            except Exception:
                unreadable += 1
                continue
            if info.samplerate != 16000 or info.channels != 1:
                unreadable += 1
                continue
            dur = info.frames / info.samplerate
            if dur > max_seg:
                too_long += 1
                continue
            if not (e.get("text") or "").strip():
                unreadable += 1
                continue
            rows.append({"path": e["audio_filepath"], "text": e["text"], "dur": dur, "take": take_of(e)})
    return rows, too_long, unreadable


def split_by_take(rows, seed, fraction=0.05):
    takes = sorted({r["take"] for r in rows})
    random.Random(seed).shuffle(takes)
    n_val = max(1, round(fraction * len(takes))) if len(takes) >= 2 else 0
    val_takes = set(takes[:n_val])
    return [r for r in rows if r["take"] not in val_takes], [r for r in rows if r["take"] in val_takes], len(takes)


def make_batches(rows, batch_seconds, rng):
    order = list(range(len(rows)))
    rng.shuffle(order)
    batches, cur, secs = [], [], 0.0
    for i in order:
        cur.append(i)
        secs += rows[i]["dur"]
        if secs >= batch_seconds:
            batches.append(cur)
            cur, secs = [], 0.0
    if cur:
        batches.append(cur)
    return batches


def main(argv=None):
    ap = argparse.ArgumentParser(description=__doc__.split("\n")[0])
    ap.add_argument("--manifest", default=os.path.join(DATA, "manifest-train.jsonl"))
    ap.add_argument("--base-nemo", default=os.path.join(DATA, "base", "parakeet-tdt-0.6b-v3-ultra.nemo"))
    ap.add_argument("--out-dir", default=os.path.join(DATA, "models", datetime.now().strftime("%Y%m%d-%H%M%S")))
    ap.add_argument("--epochs", type=int, default=3)
    ap.add_argument("--lr", type=float, default=1e-4)
    ap.add_argument("--rank", type=int, default=16)
    ap.add_argument("--alpha", type=int, default=32)
    ap.add_argument("--dropout", type=float, default=0.05)
    ap.add_argument("--batch-seconds", type=float, default=120.0)
    ap.add_argument("--max-seg", type=float, default=20.0)
    ap.add_argument("--warmup", type=float, default=0.10)
    ap.add_argument("--seed", type=int, default=1234)
    ap.add_argument("--loss", choices=["auto", "tdt", "tdt_pytorch"], default="auto")
    ap.add_argument("--allow-cpu", action="store_true")
    ap.add_argument("--smoke", action="store_true", help="10 steps on 8 segments, to prove the pipeline end to end")
    a = ap.parse_args(argv)

    import numpy as np
    import torch

    device = "cuda" if torch.cuda.is_available() else "cpu"
    if device == "cpu" and not a.allow_cpu:
        print("No GPU visible to torch; refusing to train on the CPU without --allow-cpu.")
        return 2
    nvidia = device == "cuda" and getattr(torch.version, "hip", None) is None
    loss_name = a.loss if a.loss != "auto" else ("tdt" if nvidia else "tdt_pytorch")
    bf16 = device == "cuda" and torch.cuda.is_bf16_supported()
    print("device: %s%s; loss: %s; bf16 autocast: %s" % (
        device, " (%s)" % torch.cuda.get_device_name(0) if device == "cuda" else "", loss_name, bf16))

    random.seed(a.seed)
    np.random.seed(a.seed)
    torch.manual_seed(a.seed)

    rows, too_long, unreadable = read_manifest(a.manifest, a.max_seg)
    train, val, n_takes = split_by_take(rows, a.seed)
    print("manifest: %d segments usable (%d over %gs, %d unreadable/empty), %d takes; train %d, validation %d (by take)"
          % (len(rows), too_long, a.max_seg, unreadable, n_takes, len(train), len(val)))
    if not train:
        print("No training segment.")
        return 2
    if a.smoke:
        train = train[:8]
        val = val[:2]
        print("smoke: %d training segments, %d validation segments, 10 steps" % (len(train), len(val)))

    from nemo.collections.asr.models import ASRModel
    from nemo.collections.asr.losses.rnnt import RNNTLoss
    from peft.tuners.lora import LoraConfig, LoraModel
    import nemo
    import peft

    t_start = time.time()
    model = ASRModel.restore_from(a.base_nemo, map_location="cpu")
    model.freeze()
    model.spec_augmentation = None  # SpecAugment off (it is also inactive in eval mode)
    model.eval()  # BatchNorm and dropout of the base stay as trained; only LoRA dropout is switched on below

    # The model's own TDT loss, rebuilt with the implementation that fits the device.
    cfg_loss = model.cfg.get("loss", None)
    kw = None
    if cfg_loss is not None and cfg_loss.get("tdt_kwargs", None) is not None:
        kw = dict(cfg_loss.tdt_kwargs)
    durations = list(kw["durations"]) if kw and kw.get("durations") else list(model.cfg.model_defaults.tdt_durations)
    sigma = float(kw.get("sigma", 0.0)) if kw else 0.0
    loss_kwargs = {"durations": durations, "sigma": sigma}
    if loss_name == "tdt":
        loss_kwargs["omega"] = float(kw.get("omega", 0.0)) if kw else 0.0
    # Same class count as EncDecRNNTModel.__init__: for "tdt" the duration outputs are removed too
    # (the same rule applies to tdt_pytorch, whose `blank` argument is this number).
    num_classes = model.joint.num_classes_with_blank - 1 - model.joint.num_extra_outputs
    model.loss = RNNTLoss(num_classes=num_classes, reduction="mean_batch", loss_name=loss_name, loss_kwargs=loss_kwargs)
    if getattr(model.joint, "fuse_loss_wer", False):
        print("note: joint.fuse_loss_wer is on in this checkpoint; the loop calls joint and loss separately anyway")
    print("tdt durations %s, sigma %g, blank id %d" % (durations, sigma, num_classes))

    # LoRA on the encoder Linear layers only.
    n_layers = len(model.encoder.layers)
    targets = [n for n, m in model.encoder.named_modules()
               if re.fullmatch(LORA_REGEX, n) and isinstance(m, torch.nn.Linear)]
    if len(targets) != MODULES_PER_LAYER * n_layers:
        print("LoRA targets matched: %d, expected %d (%d layers x %d): stopping."
              % (len(targets), MODULES_PER_LAYER * n_layers, n_layers, MODULES_PER_LAYER))
        return 3
    lcfg = LoraConfig(r=a.rank, lora_alpha=a.alpha, lora_dropout=a.dropout, target_modules=LORA_REGEX, bias="none")
    lora = LoraModel(model.encoder, lcfg, "default")  # injects into model.encoder in place
    for n, p in model.named_parameters():
        p.requires_grad = "lora_" in n
    params = [p for p in model.parameters() if p.requires_grad]
    n_trainable = sum(p.numel() for p in params)
    n_total = sum(p.numel() for p in model.parameters())
    print("LoRA: %d modules, rank %d, alpha %d, dropout %g; trainable parameters %d of %d (%.2f %%)"
          % (len(targets), a.rank, a.alpha, a.dropout, n_trainable, n_total, 100.0 * n_trainable / n_total))
    model.to(device)
    model.eval()
    for name, m in model.encoder.named_modules():
        if name.endswith("lora_dropout.default"):  # peft: lora_dropout is a ModuleDict keyed by adapter name
            m.train()

    tok = model.tokenizer

    def load(row):
        import soundfile as sf
        x, _ = sf.read(row["path"], dtype="float32")
        sig = torch.from_numpy(np.ascontiguousarray(x))[None].to(device)
        slen = torch.tensor([sig.shape[1]], device=device)
        ids = tok.text_to_ids(row["text"])
        tgt = torch.tensor([ids], dtype=torch.long, device=device)
        return sig, slen, tgt, torch.tensor([len(ids)], device=device), len(ids)

    def segment_loss(row):
        """Summed negative log-likelihood of one segment (the model's TDT loss) and its token count."""
        sig, slen, tgt, tlen, n_tok = load(row)
        ctx = torch.autocast("cuda", dtype=torch.bfloat16) if bf16 else torch.autocast("cpu", enabled=False)
        with ctx:
            enc, enc_len = model(input_signal=sig, input_signal_length=slen)
        enc = enc.float()
        dec, tlen2, _ = model.decoder(targets=tgt, target_length=tlen)
        joint = model.joint(encoder_outputs=enc, decoder_outputs=dec.float())
        loss = model.loss(log_probs=joint, targets=tgt, input_lengths=enc_len, target_lengths=tlen2)
        return loss, n_tok

    def tok_count(row):
        return max(1, len(tok.text_to_ids(row["text"])))

    @torch.no_grad()
    def validate():
        if not val:
            return None
        tot, ntok = 0.0, 0
        for r in val:
            loss, n = segment_loss(r)
            tot += float(loss)
            ntok += n
        return tot / ntok

    rng = random.Random(a.seed)
    if a.smoke:
        epochs = 1
        batches_by_epoch = [[[i] for i in (list(range(len(train))) * 2)[:10]]]
    else:
        epochs = a.epochs
        batches_by_epoch = [make_batches(train, a.batch_seconds, rng) for _ in range(epochs)]
    total_steps = sum(len(b) for b in batches_by_epoch)
    warm = max(1, int(a.warmup * total_steps))
    opt = torch.optim.AdamW(params, lr=a.lr, weight_decay=0.01)

    def lr_at(step):  # linear warmup then cosine decay to 0
        if step < warm:
            return a.lr * (step + 1) / warm
        prog = (step - warm) / max(1, total_steps - warm)
        return a.lr * 0.5 * (1 + math.cos(math.pi * prog))

    print("%d epoch(s), %d optimizer steps, warmup %d steps, target batch %g s of audio"
          % (epochs, total_steps, warm, a.batch_seconds if not a.smoke else 0))
    log = {"epochs": [], "settings": {k: v for k, v in vars(a).items() if k not in ("manifest", "base_nemo", "out_dir")}}
    best = (float("inf"), -1, None)
    step = 0
    audio_seen = 0.0
    t_train = time.time()
    v0 = validate()
    if v0 is not None:
        print("validation loss per token before training: %.4f" % v0)
    log["val_loss_before"] = v0
    for ep in range(epochs):
        ep_loss, ep_tok = 0.0, 0
        for batch in batches_by_epoch[ep]:
            rows_b = [train[i] for i in batch]
            n_tok_batch = sum(tok_count(r) for r in rows_b)
            for g in opt.param_groups:
                g["lr"] = lr_at(step)
            for r in rows_b:
                loss, n = segment_loss(r)
                (loss / n_tok_batch).backward()
                ep_loss += float(loss)
                ep_tok += n
                audio_seen += r["dur"]
            torch.nn.utils.clip_grad_norm_(params, 1.0)
            opt.step()
            opt.zero_grad(set_to_none=True)
            step += 1
            if a.smoke:
                print("step %d/%d: loss per token %.4f" % (step, total_steps, ep_loss / ep_tok))
        v = validate()
        tr = ep_loss / max(1, ep_tok)
        print("epoch %d/%d: train loss per token %.4f; validation %s; audio seen %.0f s; %.0f s elapsed"
              % (ep + 1, epochs, tr, "%.4f" % v if v is not None else "n/a", audio_seen, time.time() - t_train))
        log["epochs"].append({"epoch": ep + 1, "train_loss_per_token": tr, "val_loss_per_token": v,
                              "steps": len(batches_by_epoch[ep])})
        score = v if v is not None else -ep  # without validation the last epoch wins
        if score < best[0]:
            best = (score, ep + 1, {n: p.detach().cpu().clone() for n, p in model.named_parameters() if p.requires_grad})
    train_seconds = time.time() - t_train
    print("best epoch: %d (validation %s)" % (best[1], "%.4f" % best[0] if val else "n/a"))
    with torch.no_grad():
        for n, p in model.named_parameters():
            if n in best[2]:
                p.copy_(best[2][n].to(p.device))

    # merge_and_unload: LoRA deltas folded into the base Linear weights, FP32, then back to plain modules.
    model.encoder = lora.merge_and_unload()
    left = [n for n, _ in model.named_parameters() if "lora_" in n]
    if left:
        print("merge left %d LoRA parameters in the model: stopping." % len(left))
        return 3
    model.cpu().float().eval()
    os.makedirs(a.out_dir, exist_ok=True)
    out_nemo = os.path.join(a.out_dir, "merged.nemo")
    model.save_to(out_nemo)
    log.update({
        "best_epoch": best[1], "best_val_loss_per_token": best[0] if val else None,
        "device": device, "device_name": torch.cuda.get_device_name(0) if device == "cuda" else None,
        "bf16_autocast": bf16, "loss_name": loss_name, "tdt_durations": durations, "tdt_sigma": sigma,
        "lora_regex": LORA_REGEX, "lora_modules": len(targets), "trainable_parameters": n_trainable,
        "segments_train": len(train), "segments_validation": len(val), "takes": n_takes,
        "segments_over_max_seg": too_long, "segments_unreadable": unreadable,
        "audio_seconds_train": sum(r["dur"] for r in train), "audio_seconds_seen": audio_seen,
        "optimizer_steps": step, "train_seconds": train_seconds, "total_seconds": time.time() - t_start,
        "torch": torch.__version__, "hip": getattr(torch.version, "hip", None), "nemo": nemo.__version__,
        "peft": peft.__version__, "smoke": a.smoke, "merged_nemo_bytes": os.path.getsize(out_nemo),
    })
    with open(os.path.join(a.out_dir, "train-log.json"), "w", encoding="utf-8") as f:
        json.dump(log, f, indent=2)
    print("saved merged FP32 .nemo (%.2f GB) and train-log.json; train %.0f s, total %.0f s"
          % (log["merged_nemo_bytes"] / 1e9, train_seconds, log["total_seconds"]))
    return 0


if __name__ == "__main__":
    sys.exit(main())
