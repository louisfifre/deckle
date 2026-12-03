import contextlib
import io
import json
import os
import re
import tempfile
import unittest
import wave

import select_pairs as sp

T1 = "Le renard brun traverse la rivière gelée. Ensuite il mange une pomme rouge."
P1 = ["le", "renard", "brun", "traverse", "la", "rivière", "gelée", "ensuite", "il", "mange", "une", "pomme", "rouge"]
# word start times; pause of 1.0 s between "gelée" and "ensuite"
STARTS = [0.0, 0.4, 0.8, 1.2, 1.6, 2.0, 2.4, 3.4, 3.8, 4.2, 4.6, 5.0, 5.4]


def tokens(words, probs=None):
    out = []
    for i, w in enumerate(words):
        p = (probs or {}).get(i, 0.99)
        out.append({"piece": "\u2581" + w[:2], "start_s": STARTS[i], "prob": p})
        if w[2:]:
            out.append({"piece": w[2:], "start_s": STARTS[i] + 0.1, "prob": 0.99})
    return out


def write_wav(path, seconds):
    with wave.open(path, "wb") as w:
        w.setnchannels(1)
        w.setsampwidth(2)
        w.setframerate(16000)
        w.writeframes(b"\x00\x00" * int(16000 * seconds))


class Rules(unittest.TestCase):
    def test_loop(self):
        a, b, c = "x", "y", "z"
        self.assertTrue(sp.has_loop([a, b, c] * 4))
        self.assertFalse(sp.has_loop([a, b, c] * 3))
        self.assertTrue(sp.has_loop(["w"] * 5))
        self.assertFalse(sp.has_loop(["w"] * 4))
        self.assertFalse(sp.has_loop(["w", "v"] * 10))

    def test_dur_ratio(self):
        import argparse
        a = argparse.Namespace(min_rate=1, max_rate=9, max_dur_ratio=1.2, max_rewrite_gap=None)
        mk = lambda r: {"signals": {"too_short": False, "rate": 2, "loop": False, "dur_ratio": r}}
        self.assertEqual(sp.decide(mk(1.2), a), [])
        self.assertEqual(sp.decide(mk(1.21), a), ["dur_mismatch"])
        self.assertEqual(sp.decide(mk(0.3), a), [])

    def test_alignment(self):
        ops = sp.align(["a", "b", "c", "d"], ["a", "x", "c", "e", "d"])
        self.assertEqual([o[0] for o in ops], ["M", "S", "M", "I", "M"])
        ops = sp.align(["a", "b", "c"], ["a", "c"])
        self.assertEqual([o[0] for o in ops], ["M", "D", "M"])

    def test_words(self):
        pw = sp.parakeet_words([{"piece": "\u2581le", "start_s": 0, "prob": .9},
                                {"piece": "s", "start_s": .1, "prob": .5},
                                {"piece": "\u2581ch", "start_s": .5, "prob": .9},
                                {"piece": "at", "start_s": .6, "prob": .9},
                                {"piece": "\u2581.", "start_s": .8, "prob": .9}], 2.0)
        self.assertEqual([w["norm"] for w in pw], ["les", "chat"])
        self.assertEqual(pw[0]["prob"], .5)
        self.assertEqual(pw[1]["end"], 2.0)
        groups, ww = sp.whisper_words("Un chat , noir.")
        self.assertEqual(groups, ["Un", "chat ,", "noir."])


class EndToEnd(unittest.TestCase):
    def setUp(self):
        self.tmp = tempfile.TemporaryDirectory()
        r = self.tmp.name
        self.corpus = os.path.join(r, "corpus")
        self.audio = os.path.join(r, "audio")
        self.out = os.path.join(r, "out")
        os.makedirs(os.path.join(self.corpus, "raw", "short"))
        os.makedirs(self.audio)
        os.makedirs(self.out)
        raws, mp = [], []
        loop_text = "tigre zèbre koala " * 4 + "puis lynx"
        for tid, text, dur_payload in (("t1", T1, 6.0), ("t2", T1, 6.0), ("tloop", loop_text, 6.0), ("tdur", T1, 9.0)):
            write_wav(os.path.join(self.audio, tid + ".wav"), 6.0)
            raws.append({"timestamp": "2026-10-01", "kind": "raw", "session": "s", "payload": {
                "transcription_id": tid, "audio_file": tid + ".wav", "text": text,
                "duration_seconds": dur_payload, "backend": "b", "model": "m"}})
        with open(os.path.join(self.corpus, "raw", "short", "corpus.jsonl"), "w", encoding="utf-8") as f:
            for x in raws:
                f.write(json.dumps(x, ensure_ascii=False) + "\n")
        w2 = list(P1)
        w2[9] = "mangé"   # t1: low-prob disagreement -> teaches
        mp.append({"transcription_id": "t1", "hyp": "", "avg_prob": .9, "min_prob": .3, "audio_s": 6.0,
                   "tokens": tokens(w2, {9: 0.3})})
        w3 = list(P1)
        w3[11] = "paume"  # t2: confident disagreement -> dropped
        mp.append({"transcription_id": "t2", "hyp": "", "avg_prob": .9, "min_prob": .9, "audio_s": 6.0,
                   "tokens": tokens(w3, {})})
        for tid in ("tloop", "tdur"):
            mp.append({"transcription_id": tid, "hyp": "", "avg_prob": .9, "min_prob": .9, "audio_s": 6.0,
                       "tokens": tokens(P1)})
        with open(os.path.join(self.out, "model-pass.jsonl"), "w", encoding="utf-8") as f:
            for x in mp:
                f.write(json.dumps(x, ensure_ascii=False) + "\n")

    def tearDown(self):
        self.tmp.cleanup()

    def run_main(self, *extra):
        buf = io.StringIO()
        with contextlib.redirect_stdout(buf):
            sp.main(["--corpus-root", self.corpus, "--audio-root", self.audio, "--out", self.out,
                     "--min-seg", "1", "--max-seg", "5"] + list(extra))
        return buf.getvalue()

    def test_pipeline(self):
        out = self.run_main()
        # take level: loop and dur ratio (9/6 = 1.5 > 1.2) dropped
        self.assertIn("loop: 1,", out)
        self.assertIn("dur_mismatch: 1,", out)
        self.assertIn("kept (take level): 2,", out)
        # segments: t1 -> confirms + teaches, t2 -> confirms + confident_disagree
        self.assertIn("teaches: 1,", out)
        self.assertIn("confirms: 2,", out)
        self.assertIn("confident_disagree: 1,", out)
        with open(os.path.join(self.out, "manifest-train.jsonl"), encoding="utf-8") as f:
            man = [json.loads(l) for l in f]
        self.assertEqual(len(man), 3)
        labels = sorted(m["text"] for m in man)
        self.assertEqual(labels, sorted(["Le renard brun traverse la rivière gelée.",
                                         "Le renard brun traverse la rivière gelée.",
                                         "Ensuite il mange une pomme rouge."]))
        durs = sorted(round(m["duration"], 2) for m in man)
        # cut at the pause between gelée (2.4) and ensuite (3.4): 3.4 + .15 margin and 6 - (3.4 - .15)
        self.assertEqual(durs, [2.75, 3.55, 3.55])
        for m in man:
            with wave.open(m["audio_filepath"]) as w:
                self.assertEqual((w.getframerate(), w.getnchannels(), w.getsampwidth()), (16000, 1, 2))
        # no word of the synthetic texts in the printed output
        vocab = {x for x in re.findall(r"\w+", (T1 + " tigre zèbre koala puis lynx").lower()) if len(x) >= 3}
        printed = set(re.findall(r"\w+", out.lower()))
        self.assertEqual(vocab & printed, set(), vocab & printed)

    def test_dry_run_writes_nothing(self):
        out = self.run_main("--dry-run")
        self.assertIn("dry run", out)
        self.assertFalse(os.path.exists(os.path.join(self.out, "manifest-train.jsonl")))
        self.assertFalse(os.path.exists(os.path.join(self.out, "segments")))


if __name__ == "__main__":
    unittest.main()
