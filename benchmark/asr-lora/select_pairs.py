"""Build and score (audio, text) LoRA training candidates for the Deckle ASR model.

Reads the local telemetry corpus (raw + rewrite records) and the kept WAV files,
computes quality signals that never leave the machine, writes candidates.jsonl and
manifest-train.jsonl (NeMo format) under %LOCALAPPDATA%\\Deckle\\benchmark\\asr-lora,
and prints ONLY aggregate figures.

PRIVACY: the corpus is personal data. This script prints no text, no ids and no
file names. The files it writes hold corpus text: never print or read them back.
Standard library only.
"""
import argparse
import glob
import json
import os
import re
import struct
import sys
import unicodedata
import wave
from collections import Counter, defaultdict

LOCAL = os.environ.get("LOCALAPPDATA", "")
TELE = os.path.join(LOCAL, "Deckle", "telemetry")
OUT = os.path.join(LOCAL, "Deckle", "benchmark", "asr-lora")


def norm(t):
    t = unicodedata.normalize("NFC", t or "").lower().replace("\u2019", "'")
    t = re.sub(r"[^\w\s'-]|_", " ", t)
    t = re.sub(r"(?<!\w)['-]|['-](?!\w)", " ", t)
    return t.split()


def edit_distance(a, b):
    prev = list(range(len(b) + 1))
    for i, x in enumerate(a, 1):
        cur = [i] + [0] * len(b)
        for j, y in enumerate(b, 1):
            cur[j] = min(prev[j] + 1, cur[j - 1] + 1, prev[j - 1] + (x != y))
        prev = cur
    return prev[-1]


def wer(ref, hyp):
    return edit_distance(ref, hyp) / max(1, len(ref))


def wav_duration(path):
    """Duration in seconds from the RIFF header (data bytes / byte rate)."""
    with open(path, "rb") as f:
        h = f.read(12)
        if h[:4] != b"RIFF":
            return None
        rate = 32000
        while True:
            ch = f.read(8)
            if len(ch) < 8:
                return None
            cid, size = ch[:4], struct.unpack("<I", ch[4:])[0]
            if cid == b"fmt ":
                d = f.read(size)
                rate = struct.unpack("<I", d[8:12])[0] or 32000
            elif cid == b"data":
                if size == 0xFFFFFFFF or size == 0:
                    size = os.path.getsize(path) - f.tell()
                return size / rate
            else:
                f.seek(size + (size & 1), 1)


def read_jsonl(path):
    with open(path, encoding="utf-8") as f:
        for line in f:
            line = line.strip()
            if line:
                try:
                    yield json.loads(line)
                except ValueError:
                    pass


def has_loop(words):
    """4 identical consecutive 3-grams (i, i+3, i+6, i+9) or one word 5 times in a row."""
    n = len(words)
    for i in range(n - 11):
        g = words[i:i + 3]
        if words[i + 3:i + 6] == g and words[i + 6:i + 9] == g and words[i + 9:i + 12] == g:
            return True
    for i in range(n - 4):
        if words[i] == words[i + 1] == words[i + 2] == words[i + 3] == words[i + 4]:
            return True
    return False


def decide(c, a):
    """Return list of drop reasons for candidate c under thresholds a (take level)."""
    s, r = c["signals"], []
    if s["too_short"]:
        r.append("too_short")
    if s["rate"] < a.min_rate or s["rate"] > a.max_rate:
        r.append("rate_out")
    if s["loop"]:
        r.append("loop")
    ratio = s.get("dur_ratio")
    if ratio is not None and ratio > a.max_dur_ratio:
        r.append("dur_mismatch")
    g = s.get("rewrite_gap")
    if g is not None and a.max_rewrite_gap is not None and g > a.max_rewrite_gap:
        r.append("rewrite_gap")
    # A label written by the model being tuned is its own output: training on it
    # teaches nothing, so such takes need a second model's text before they count.
    if (s.get("backend") or "").lower() == "parakeet" and not a.allow_self_labels:
        r.append("self_label")
    return r


# ---------------------------------------------------------------- segment level

def parakeet_words(tokens, audio_s):
    """SentencePiece tokens -> [{text, start, end, prob, norm}]. A piece starting with
    U+2581 begins a new word; Deckle's vocabulary already turns that mark into a space, so a
    leading space does too. Words whose normalised form is empty merge into the previous."""
    raw = []
    for t in tokens:
        piece = t.get("piece", "")
        p = float(t.get("prob", 0.0))
        txt = piece.replace("\u2581", "").lstrip(" ")
        if piece.startswith(("\u2581", " ")) or not raw:
            raw.append({"text": txt, "start": float(t.get("start_s", 0.0)), "prob": p})
        else:
            raw[-1]["text"] += txt
            raw[-1]["prob"] = min(raw[-1]["prob"], p)
    words = []
    for w in raw:
        n = " ".join(norm(w["text"]))
        if not n and words:
            words[-1]["prob"] = min(words[-1]["prob"], w["prob"])
            continue
        if not n:
            continue
        w["norm"] = n
        words.append(w)
    for i, w in enumerate(words):
        w["end"] = words[i + 1]["start"] if i + 1 < len(words) else float(audio_s)
    return words


def whisper_words(text):
    """-> (raw_groups, words) where words = [(norm_word, group_index)] and raw_groups holds the
    original whitespace tokens (a token that normalises to empty attaches to the previous one)."""
    groups, words, pending = [], [], ""
    for tok in (text or "").split():
        nw = norm(tok)
        if not nw:
            if groups:
                groups[-1] += " " + tok
            else:
                pending = (pending + " " + tok).strip()
            continue
        groups.append((pending + " " + tok).strip() if pending else tok)
        pending = ""
        for x in nw:
            words.append((x, len(groups) - 1))
    return groups, words


def align(ref, hyp):
    """Levenshtein backtrace. ops: ('M'|'S', i, j), ('D', i, None), ('I', None, j)."""
    n, m = len(ref), len(hyp)
    d = [[0] * (m + 1) for _ in range(n + 1)]
    for i in range(n + 1):
        d[i][0] = i
    for j in range(m + 1):
        d[0][j] = j
    for i in range(1, n + 1):
        di, dp, ri = d[i], d[i - 1], ref[i - 1]
        for j in range(1, m + 1):
            di[j] = min(dp[j] + 1, di[j - 1] + 1, dp[j - 1] + (ri != hyp[j - 1]))
    ops, i, j = [], n, m
    while i > 0 or j > 0:
        if i > 0 and j > 0 and d[i][j] == d[i - 1][j - 1] + (ref[i - 1] != hyp[j - 1]):
            ops.append(("M" if ref[i - 1] == hyp[j - 1] else "S", i - 1, j - 1))
            i, j = i - 1, j - 1
        elif i > 0 and d[i][j] == d[i - 1][j] + 1:
            ops.append(("D", i - 1, None))
            i -= 1
        else:
            ops.append(("I", None, j - 1))
            j -= 1
    ops.reverse()
    return ops


def plan_segments(pw, ww, ops, audio_s, a):
    """Cut a take into segments. Returns list of dicts (start, end, p_lo, p_hi, w_lo, w_hi,
    dropped reason or None)."""
    nP, nW = len(pw), len(ww)
    wmatch = [None] * nP  # whisper index when Parakeet word is an exact match
    for op, i, j in ops:
        if op == "M":
            wmatch[j] = i
    valid = []  # valid[c]: cut between Parakeet words c and c+1
    for c in range(nP - 1):
        ok = (pw[c + 1]["start"] - pw[c]["start"] >= a.pause
              and wmatch[c] is not None and wmatch[c + 1] is not None
              and wmatch[c + 1] == wmatch[c] + 1
              and ww[wmatch[c]][1] != ww[wmatch[c + 1]][1])
        valid.append(ok)
    segs, s = [], 0
    while s < nP:
        t0 = 0.0 if s == 0 else pw[s]["start"]
        w_lo = 0 if s == 0 else wmatch[s]
        if audio_s - t0 <= a.max_seg:
            if audio_s - t0 >= a.min_seg or s == 0:
                segs.append(dict(start=t0, end=audio_s, p_lo=s, p_hi=nP - 1, w_lo=w_lo, w_hi=nW, drop=None))
            else:
                segs.append(dict(start=t0, end=audio_s, p_lo=s, p_hi=nP - 1, w_lo=w_lo, w_hi=nW, drop="tail_short"))
            break
        best, first_far = None, None
        for c in range(s, nP - 1):
            if not valid[c]:
                continue
            dur = pw[c + 1]["start"] - t0
            if dur > a.max_seg:
                first_far = c
                break
            if dur >= a.min_seg:
                best = c
        if best is not None:
            segs.append(dict(start=t0, end=pw[best + 1]["start"], p_lo=s, p_hi=best, w_lo=w_lo,
                             w_hi=wmatch[best] + 1, drop=None))
            s = best + 1
        elif first_far is not None:
            segs.append(dict(start=t0, end=pw[first_far + 1]["start"], p_lo=s, p_hi=first_far, w_lo=w_lo,
                             w_hi=wmatch[first_far] + 1, drop="no_cut"))
            s = first_far + 1
        else:
            segs.append(dict(start=t0, end=audio_s, p_lo=s, p_hi=nP - 1, w_lo=w_lo, w_hi=nW, drop="no_cut"))
            break
    return segs


def score_segment(sg, pw, ww, ops, a):
    err = n_dis = conf = 0
    for op, i, j in ops:
        if op == "M":
            continue
        inside = (j is not None and sg["p_lo"] <= j <= sg["p_hi"]) or (j is None and sg["w_lo"] <= i < sg["w_hi"])
        if not inside:
            continue
        err += 1
        n_dis += 1
        if j is not None and pw[j]["prob"] >= a.low_prob:
            conf += 1
    nref = max(1, sg["w_hi"] - sg["w_lo"])
    sg["seg_wer"] = err / nref
    sg["n_disagree"] = n_dis
    sg["disagree_lowprob"] = n_dis - conf
    sg["n_confident"] = conf
    ps = [w["prob"] for w in pw[sg["p_lo"]:sg["p_hi"] + 1]]
    sg["seg_minp"] = min(ps) if ps else 0.0


def read_pcm(path):
    """-> (rate, channels, bits, data bytes) from a RIFF file."""
    with open(path, "rb") as f:
        if f.read(12)[:4] != b"RIFF":
            return None
        fmt = None
        while True:
            ch = f.read(8)
            if len(ch) < 8:
                return None
            cid, size = ch[:4], struct.unpack("<I", ch[4:])[0]
            if cid == b"fmt ":
                d = f.read(size)
                fmt = struct.unpack("<HHIIHH", d[:16])
            elif cid == b"data":
                if size == 0xFFFFFFFF or size == 0:
                    data = f.read()
                else:
                    data = f.read(size)
                if fmt is None:
                    return None
                return fmt[2], fmt[1], fmt[5], data
            else:
                f.seek(size + (size & 1), 1)


def write_slice(pcm, t0, t1, out_path, margin=0.15):
    rate, ch, bits, data = pcm
    frame = ch * bits // 8
    total = len(data) // frame
    i0 = max(0, int(round((t0 - margin) * rate)))
    i1 = min(total, int(round((t1 + margin) * rate)))
    os.makedirs(os.path.dirname(out_path), exist_ok=True)
    with wave.open(out_path, "wb") as w:
        w.setnchannels(ch)
        w.setsampwidth(bits // 8)
        w.setframerate(rate)
        w.writeframes(data[i0 * frame:i1 * frame])
    return (i1 - i0) / rate


def bin_of(g):
    if g == 0:
        return "0"
    for hi, n in ((0.05, "(0,0.05]"), (0.10, "(0.05,0.10]"), (0.25, "(0.10,0.25]"), (0.5, "(0.25,0.5]")):
        if g <= hi:
            return n
    return ">0.5"


def main(argv=None):
    ap = argparse.ArgumentParser(description=__doc__.split("\n")[0])
    ap.add_argument("--corpus-root", default=os.path.join(TELE, "corpus"))
    ap.add_argument("--audio-root", default=os.path.join(TELE, "audio"))
    ap.add_argument("--out", default=OUT)
    ap.add_argument("--dry-run", action="store_true", help="compute and print, write nothing")
    ap.add_argument("--max-rewrite-gap", type=float, default=0.25)
    ap.add_argument("--min-rate", type=float, default=1.0)
    ap.add_argument("--max-rate", type=float, default=4.5)
    ap.add_argument("--max-dur-ratio", type=float, default=1.2)
    ap.add_argument("--max-seconds", type=float, default=30.0)
    ap.add_argument("--min-seg", type=float, default=4.0)
    ap.add_argument("--max-seg", type=float, default=20.0)
    ap.add_argument("--pause", type=float, default=0.6)
    ap.add_argument("--low-prob", type=float, default=0.6)
    ap.add_argument("--max-seg-wer", type=float, default=0.3)
    ap.add_argument("--max-confident-disagree", type=int, default=0)
    ap.add_argument("--allow-unchecked", action="store_true",
                    help="also train on whole takes <= max-seg with no model-pass line")
    ap.add_argument("--allow-self-labels", action="store_true",
                    help="keep takes whose stored text was written by Parakeet itself")
    a = ap.parse_args(argv)
    out = a.out

    raws = []
    for p in glob.glob(os.path.join(a.corpus_root, "raw", "*", "corpus.jsonl")):
        raws.extend(read_jsonl(p))
    rewrites = defaultdict(dict)
    for p in glob.glob(os.path.join(a.corpus_root, "rewrite-*", "corpus.jsonl")):
        for r in read_jsonl(p):
            pl = r.get("payload", {})
            rewrites[pl.get("transcription_id")][pl.get("rewrite_profile_name", "?")] = norm(pl.get("text"))

    mp = {}
    mpp = os.path.join(out, "model-pass.jsonl")
    if os.path.exists(mpp):
        for r in read_jsonl(mpp):
            mp[r["transcription_id"]] = r
        print("model pass:", len(mp), "records")
    else:
        print("model pass: absent")

    cands = []
    for rec in raws:
        pl = rec.get("payload", {})
        af = pl.get("audio_file")
        if not af:
            continue
        wav = os.path.join(a.audio_root, af)
        if not os.path.isfile(wav):
            continue
        dur = wav_duration(wav)
        if not dur:
            continue
        text = pl.get("text") or ""
        words = norm(text)
        tid = pl.get("transcription_id")
        pd = pl.get("duration_seconds")
        s = {
            "model": pl.get("model"), "backend": pl.get("backend"),
            "content": pl.get("audio_content") or "absent",
            "dur_ratio": (pd / dur) if pd else None,
            "rate": len(words) / dur,
            "too_short": dur < 1.0 or len(words) < 2,
            "too_long": dur > 30.0,
            "loop": has_loop(words),
        }
        s["rate_out"] = s["rate"] < a.min_rate or s["rate"] > a.max_rate
        s["dur_mismatch"] = s["dur_ratio"] is not None and s["dur_ratio"] > a.max_dur_ratio
        gaps = {n: wer(words, w) for n, w in rewrites.get(tid, {}).items()}
        if gaps:
            s["rewrite_gaps"] = gaps
            s["rewrite_gap"] = min(gaps.values())
        cands.append({"transcription_id": tid, "wav": wav, "duration": dur,
                      "timestamp": rec.get("timestamp"), "session": rec.get("session"),
                      "model": pl.get("model"), "signals": s, "text": text})

    for c in cands:
        c["drop_reasons"] = decide(c, a)
        c["keep"] = not c["drop_reasons"]

    held = set()
    hp = os.path.join(out, "heldout-ids.txt")
    if os.path.exists(hp):
        with open(hp, encoding="utf-8") as f:
            held = {l.strip() for l in f if l.strip()}

    H = lambda xs: sum(c["duration"] for c in xs) / 3600
    print("total raw records:", len(raws))
    print("candidates: %d, %.2f h" % (len(cands), H(cands)))
    for title, key in (("model", lambda c: "%s/%s" % (c["signals"]["backend"], c["signals"]["model"])),
                       ("audio_content", lambda c: c["signals"]["content"]),
                       ("month", lambda c: (c["timestamp"] or "?")[:7])):
        g = defaultdict(list)
        for c in cands:
            g[key(c)].append(c)
        print("by %s:" % title)
        for k in sorted(g):
            print("  %s: %d, %.2f h" % (k, len(g[k]), H(g[k])))
    rw = [c for c in cands if "rewrite_gap" in c["signals"]]
    print("with rewrite: %d, %.2f h" % (len(rw), H(rw)))
    dist = defaultdict(Counter)
    for c in rw:
        for n, g in c["signals"]["rewrite_gaps"].items():
            dist[n][bin_of(g)] += 1
    print("rewrite_gap distribution per profile:")
    for n in sorted(dist):
        print("  %s: %s" % (n, {b: dist[n].get(b, 0) for b in ("0", "(0,0.05]", "(0.05,0.10]", "(0.10,0.25]", "(0.25,0.5]", ">0.5")}))
    print("flags (count, hours):")
    for fl in ("dur_mismatch", "rate_out", "too_short", "too_long", "loop"):
        x = [c for c in cands if c["signals"][fl]]
        print("  %s: %d, %.2f h" % (fl, len(x), H(x)))
    kept = [c for c in cands if c["keep"]]
    print("kept (take level): %d, %.2f h; <=%gs: %.2f h; >%gs: %.2f h" % (
        len(kept), H(kept), a.max_seconds, H([c for c in kept if c["duration"] <= a.max_seconds]),
        a.max_seconds, H([c for c in kept if c["duration"] > a.max_seconds])))
    dropped = [c for c in cands if not c["keep"]]
    print("dropped (take level): %d, %.2f h" % (len(dropped), H(dropped)))
    cnt = Counter(r for c in dropped for r in c["drop_reasons"])
    for r in sorted(cnt):
        x = [c for c in dropped if r in c["drop_reasons"]]
        only = [c for c in x if len(c["drop_reasons"]) == 1]
        print("  %s: %d, %.2f h; only this reason: %d, %.2f h" % (r, len(x), H(x), len(only), H(only)))
    print("held-out ids excluded from train manifest:", len(held))

    print("sweep (kept hours, take level):")
    def kept_h(**kw):
        b = argparse.Namespace(**{**vars(a), **kw})
        return H([c for c in cands if not decide(c, b)])
    for v in (0.05, 0.10, 0.25, 0.50, None):
        print("  max-rewrite-gap %s: %.2f h" % ("none" if v is None else v, kept_h(max_rewrite_gap=v)))
    for v in (4.0, 4.5, 5.0):
        print("  max-rate %s: %.2f h" % (v, kept_h(max_rate=v)))

    # ------------------------------------------------------------ segment level
    train, seginfo = [], []
    if mp:
        stats = []  # (tag_or_reason, hours, seg_wer)
        no_pass = held_skip = 0
        for c in kept:
            if c["transcription_id"] in held:
                held_skip += 1
                continue
            m = mp.get(c["transcription_id"])
            if not m:
                no_pass += 1
                continue
            audio_s = c["duration"]
            pw = parakeet_words(m.get("tokens") or [], audio_s)
            groups, ww = whisper_words(c["text"])
            if not pw or not ww:
                stats.append(("no_words", c["duration"] / 3600, None))
                continue
            ops = align([w for w, _ in ww], [w["norm"] for w in pw])
            segs = plan_segments(pw, ww, ops, audio_s, a)
            pcm = None
            for k, sg in enumerate(segs):
                hrs = (sg["end"] - sg["start"]) / 3600
                if sg["drop"]:
                    stats.append((sg["drop"], hrs, None))
                    continue
                score_segment(sg, pw, ww, ops, a)
                reasons = []
                if sg["seg_wer"] > a.max_seg_wer:
                    reasons.append("seg_wer")
                if sg["n_confident"] > a.max_confident_disagree:
                    reasons.append("confident_disagree")
                sg["tag"] = "teaches" if sg["n_disagree"] else "confirms"
                sg["reasons"] = reasons
                if reasons:
                    stats.append((reasons[0] if len(reasons) == 1 else "+".join(reasons), hrs, sg["seg_wer"]))
                    continue
                stats.append((sg["tag"], hrs, sg["seg_wer"]))
                gi = sorted({ww[i][1] for i in range(sg["w_lo"], sg["w_hi"])})
                label = " ".join(groups[g] for g in gi)
                if not a.dry_run:
                    if pcm is None:
                        pcm = read_pcm(c["wav"])
                    path = os.path.join(out, "segments", "%s_%d.wav" % (c["transcription_id"], k))
                    d = write_slice(pcm, sg["start"], sg["end"], path)
                    train.append({"audio_filepath": path, "duration": d, "text": label})
                seginfo.append({"transcription_id": c["transcription_id"], "k": k, "tag": sg["tag"],
                                "start": sg["start"], "end": sg["end"], "seg_wer": sg["seg_wer"],
                                "n_disagree": sg["n_disagree"], "seg_minp": sg["seg_minp"]})
        tot = sum(h for _, h, _ in stats)
        print("segment level: takes without model-pass line: %d; held-out skipped: %d" % (no_pass, held_skip))
        print("segments total: %d, %.2f h" % (len(stats), tot))
        by = defaultdict(list)
        for r, h, w in stats:
            by[r].append(h)
        print("segments by outcome (count, hours):")
        for r in sorted(by):
            print("  %s: %d, %.2f h" % (r, len(by[r]), sum(by[r])))
        kt = [h for r, h, _ in stats if r in ("teaches", "confirms")]
        print("kept segments: %d, %.2f h" % (len(kt), sum(kt)))
        bins = Counter(bin_of(w) for _, _, w in stats if w is not None)
        print("seg_wer distribution (scored segments):",
              {b: bins.get(b, 0) for b in ("0", "(0,0.05]", "(0.05,0.10]", "(0.10,0.25]", "(0.25,0.5]", ">0.5")})
    else:
        print("segment level: skipped (no model pass)")
    if a.allow_unchecked:
        un = [c for c in kept if c["transcription_id"] not in held and c["transcription_id"] not in mp
              and c["duration"] <= a.max_seg]
        print("unchecked whole takes added: %d, %.2f h" % (len(un), H(un)))
        for c in un:
            train.append({"audio_filepath": c["wav"], "duration": c["duration"], "text": c["text"]})
    elif not mp:
        un = [c for c in kept if c["transcription_id"] not in held and c["duration"] <= a.max_seg]
        print("whole takes <= %gs that would need a model pass (not in manifest): %d, %.2f h" % (a.max_seg, len(un), H(un)))

    if a.dry_run:
        print("dry run: nothing written")
        return 0
    os.makedirs(out, exist_ok=True)
    with open(os.path.join(out, "candidates.jsonl"), "w", encoding="utf-8") as f:
        for c in cands:
            f.write(json.dumps(c, ensure_ascii=False) + "\n")
    with open(os.path.join(out, "manifest-train.jsonl"), "w", encoding="utf-8") as f:
        for t in train:
            f.write(json.dumps(t, ensure_ascii=False) + "\n")
    with open(os.path.join(out, "segments.jsonl"), "w", encoding="utf-8") as f:
        for t in seginfo:
            f.write(json.dumps(t) + "\n")
    print("manifest-train entries:", len(train))
    return 0


if __name__ == "__main__":
    sys.exit(main())
