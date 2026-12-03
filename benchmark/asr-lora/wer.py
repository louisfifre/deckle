"""Word error rate of one or more systems against a reference, with a paired bootstrap.

Usage: python wer.py --ref heldout-ref.jsonl --hyp base=hyp-base.jsonl tuned=hyp-tuned.jsonl

The reference lines are {transcription_id, ref, status "ok"|"unusable"}; "unusable" takes are
left out. The hyp lines are {transcription_id, hyp} (a line with "error" counts as missing).
Only takes present in the reference (status ok) AND in every hyp file are scored, so all systems
see the same takes. Normalisation is select_pairs.norm. The first --hyp label is the baseline;
every other label is compared with it: relative WER change and a paired bootstrap 95 % interval
of the WER difference (tuned minus base, in points) over takes.

PRIVACY: prints counts and figures only, never text or ids. Standard library only.
"""
import argparse
import json
import os
import random
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from select_pairs import norm  # noqa: E402  (the same normalisation as the pair selection)


def align_counts(ref, hyp):
    """Minimum edit alignment of two word lists -> (substitutions, deletions, insertions)."""
    n, m = len(ref), len(hyp)
    d = [[0] * (m + 1) for _ in range(n + 1)]
    for i in range(1, n + 1):
        d[i][0] = i
    for j in range(1, m + 1):
        d[0][j] = j
    for i in range(1, n + 1):
        ri = ref[i - 1]
        for j in range(1, m + 1):
            d[i][j] = min(d[i - 1][j - 1] + (ri != hyp[j - 1]), d[i - 1][j] + 1, d[i][j - 1] + 1)
    s = dl = ins = 0
    i, j = n, m
    while i > 0 or j > 0:
        if i > 0 and j > 0 and d[i][j] == d[i - 1][j - 1] + (ref[i - 1] != hyp[j - 1]):
            s += ref[i - 1] != hyp[j - 1]
            i, j = i - 1, j - 1
        elif i > 0 and d[i][j] == d[i - 1][j] + 1:
            dl += 1
            i -= 1
        else:
            ins += 1
            j -= 1
    return s, dl, ins


def read_jsonl(path):
    with open(path, encoding="utf-8") as f:
        for line in f:
            line = line.strip()
            if line:
                yield json.loads(line)


def load_ref(path):
    refs, unusable = {}, 0
    for r in read_jsonl(path):
        if r.get("status", "ok") != "ok":
            unusable += 1
            continue
        refs[r["transcription_id"]] = norm(r.get("ref"))
    return refs, unusable


def load_hyp(path):
    hyps, errors = {}, 0
    for r in read_jsonl(path):
        if "error" in r or "hyp" not in r:
            errors += 1
            continue
        hyps[r["transcription_id"]] = norm(r["hyp"])
    return hyps, errors


def score(refs, hyps, ids):
    """Per-take (substitutions, deletions, insertions, reference words)."""
    return {t: align_counts(refs[t], hyps[t]) + (len(refs[t]),) for t in ids}


def wer_of(per_take, ids):
    err = sum(per_take[t][0] + per_take[t][1] + per_take[t][2] for t in ids)
    words = sum(per_take[t][3] for t in ids)
    return 100.0 * err / words if words else float("nan")


def bootstrap_diff(base, other, ids, resamples=1000, seed=1234):
    """Paired bootstrap over takes of WER(other) - WER(base), in points. -> (low, high)."""
    ids = list(ids)
    rng = random.Random(seed)
    eb = [base[t][0] + base[t][1] + base[t][2] for t in ids]
    eo = [other[t][0] + other[t][1] + other[t][2] for t in ids]
    w = [base[t][3] for t in ids]
    n = len(ids)
    diffs = []
    for _ in range(resamples):
        idx = [rng.randrange(n) for _ in range(n)]
        words = sum(w[i] for i in idx)
        if not words:
            continue
        diffs.append(100.0 * (sum(eo[i] for i in idx) - sum(eb[i] for i in idx)) / words)
    diffs.sort()
    if not diffs:
        return float("nan"), float("nan")
    lo = diffs[int(0.025 * (len(diffs) - 1))]
    hi = diffs[int(round(0.975 * (len(diffs) - 1)))]
    return lo, hi


def main(argv=None):
    ap = argparse.ArgumentParser(description=__doc__.split("\n")[0])
    ap.add_argument("--ref", required=True)
    ap.add_argument("--hyp", nargs="+", required=True, metavar="LABEL=PATH")
    ap.add_argument("--resamples", type=int, default=1000)
    ap.add_argument("--seed", type=int, default=1234)
    a = ap.parse_args(argv)

    systems = []
    for item in a.hyp:
        label, sep, path = item.partition("=")
        if not sep or not label or not path:
            ap.error("--hyp expects LABEL=PATH, got a malformed item")
        systems.append((label, path))

    refs, unusable = load_ref(a.ref)
    loaded = []
    for label, path in systems:
        h, errors = load_hyp(path)
        loaded.append((label, h, errors))
    ids = [t for t in refs if all(t in h for _, h, _ in loaded)]
    print("reference takes ok: %d, unusable (left out): %d" % (len(refs), unusable))
    for label, h, errors in loaded:
        print("%s: hyp lines %d, error lines %d" % (label, len(h), errors))
    print("scored takes (in the reference and in every system): %d" % len(ids))
    if not ids:
        print("nothing to score")
        return 1

    scored = {label: score(refs, h, ids) for label, h, _ in loaded}
    print("%-10s %6s %8s %6s %6s %6s %8s" % ("system", "takes", "ref_w", "sub", "del", "ins", "WER %"))
    for label, _, _ in loaded:
        pt = scored[label]
        print("%-10s %6d %8d %6d %6d %6d %8.2f" % (
            label, len(ids), sum(v[3] for v in pt.values()), sum(v[0] for v in pt.values()),
            sum(v[1] for v in pt.values()), sum(v[2] for v in pt.values()), wer_of(pt, ids)))
    for label, _, _ in loaded:
        print("wer_percent %s %.2f" % (label, wer_of(scored[label], ids)))

    base_label = loaded[0][0]
    wb = wer_of(scored[base_label], ids)
    for label, _, _ in loaded[1:]:
        wo = wer_of(scored[label], ids)
        rel = "%+.1f %%" % (100.0 * (wo - wb) / wb) if wb else "n/a (base WER is 0)"
        lo, hi = bootstrap_diff(scored[base_label], scored[label], ids, a.resamples, a.seed)
        print("%s against %s: WER %+.2f points, relative change %s; paired bootstrap 95%% interval "
              "of the difference [%+.2f, %+.2f] points (%d resamples over takes, seed %d)"
              % (label, base_label, wo - wb, rel, lo, hi, a.resamples, a.seed))
    return 0


if __name__ == "__main__":
    sys.exit(main())
