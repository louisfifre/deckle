import contextlib
import io
import json
import os
import re
import shutil
import tempfile
import unittest
import wave

import review_page as rp

SENT = "zorblax ploutine vandrelle quintope marbouline"  # invented words
WORDS = SENT.split()


def toks(words, probs, starts):
    out = []
    for w, p, s in zip(words, probs, starts):
        out.append({"piece": "\u2581" + w[:3], "start_s": s, "prob": 0.99})
        out.append({"piece": w[3:], "start_s": s + 0.1, "prob": p})
    return out


def rec(words, probs, starts, audio_s):
    return {"transcription_id": "t1", "hyp": " ".join(words), "tokens": toks(words, probs, starts),
            "audio_s": audio_s, "avg_prob": 0.9, "min_prob": min(probs)}


def make_wav(path, secs):
    with wave.open(path, "wb") as w:
        w.setnchannels(1)
        w.setsampwidth(2)
        w.setframerate(16000)
        w.writeframes(b"\0\0" * int(16000 * secs))


class T(unittest.TestCase):
    starts = [0.0, 1.0, 2.0, 5.0, 8.0]

    def test_low_prob_word(self):
        r = rec(WORDS, [0.99, 0.3, 0.99, 0.99, 0.99], self.starts, 9.0)
        res = rp.analyze(SENT, r)
        self.assertEqual(len(res["places"]), 1)
        p = res["places"][0]
        self.assertEqual((p["lo"], p["hi"]), (1, 1))
        self.assertIsNone(p["other"])
        self.assertFalse(p["differs"])
        self.assertAlmostEqual(p["minp"], 0.3)

    def test_substitution_and_other(self):
        r = rec(WORDS, [0.99] * 5, self.starts, 9.0)
        res = rp.analyze("zorblax ploutine vandrelle quintoppe marbouline", r)
        self.assertEqual(len(res["places"]), 1)
        p = res["places"][0]
        self.assertEqual((p["lo"], p["hi"]), (3, 3))
        self.assertEqual(p["other"], "quintoppe")
        self.assertTrue(p["differs"])

    def test_no_other_when_same_after_norm(self):
        r = rec(WORDS, [0.99, 0.2, 0.99, 0.99, 0.99], self.starts, 9.0)
        res = rp.analyze("Zorblax, Ploutine vandrelle quintope marbouline.", r)
        self.assertEqual(len(res["places"]), 1)
        self.assertIsNone(res["places"][0]["other"])

    def test_insertion_and_missing(self):
        r = rec(WORDS, [0.99] * 5, self.starts, 9.0)
        res = rp.analyze("zorblax ploutine vandrelle quintope grimpo marbouline", r)
        self.assertEqual(len(res["places"]), 1)
        self.assertIsNotNone(res["places"][0]["other"])
        res = rp.analyze("zorblax ploutine quintope marbouline", r)
        self.assertEqual(len(res["places"]), 1)
        self.assertTrue(res["places"][0]["differs"])

    def test_merge_by_gap(self):
        r = rec(WORDS, [0.3, 0.99, 0.3, 0.99, 0.99], [0.0, 0.4, 0.8, 5.0, 8.0], 9.0)
        res = rp.analyze(SENT, r, merge_gap=1.0)
        self.assertEqual(len(res["places"]), 1)
        self.assertEqual((res["places"][0]["lo"], res["places"][0]["hi"]), (0, 2))
        r = rec(WORDS, [0.3, 0.99, 0.99, 0.3, 0.99], self.starts, 9.0)
        self.assertEqual(len(rp.analyze(SENT, r, merge_gap=1.0)["places"]), 2)
        self.assertEqual(len(rp.analyze(SENT, r, merge_gap=5.0)["places"]), 1)

    def test_window_clamp(self):
        r = rec(WORDS, [0.3, 0.99, 0.99, 0.99, 0.3], self.starts, 8.5)
        ps = rp.analyze(SENT, r, margin=0.4)["places"]
        self.assertEqual(ps[0]["ws"], 0.0)
        self.assertEqual(ps[1]["we"], 8.5)
        self.assertAlmostEqual(ps[1]["ws"], 7.6)

    def test_take_without_place_has_count_zero(self):
        r = rec(WORDS, [0.99] * 5, self.starts, 9.0)
        res = rp.analyze(SENT, r)
        self.assertEqual(res["places"], [])
        res.update({"id": "t9", "audio": "", "audio_s": 9.0})
        html = rp.page_html([res])
        m = re.search(r'<script type="application/json" id="data">(.*?)</script>', html, re.S)
        data = json.loads(m.group(1))
        self.assertEqual(data["takes"][0]["n"], 0)
        self.assertEqual(len(data["takes"][0]["words"]), 5)

    def test_pipeline_page_and_privacy(self):
        d = tempfile.mkdtemp()
        try:
            os.makedirs(os.path.join(d, "pass"))
            wav = os.path.join(d, "a b.wav")
            make_wav(wav, 9.0)
            r = rec(WORDS, [0.99, 0.3, 0.99, 0.99, 0.99], self.starts, 9.0)
            with open(os.path.join(d, "heldout.jsonl"), "w", encoding="utf-8") as f:
                f.write(json.dumps({"transcription_id": "t1", "audio_filepath": wav, "duration": 9.0,
                                    "text": "zorblax ploutine vandrelle quintoppe< marbouline"}) + "\n")
                f.write(json.dumps({"transcription_id": "t2", "audio_filepath": wav, "duration": 9.0, "text": "x"}) + "\n")
            with open(os.path.join(d, "pass", "heldout-pass.jsonl"), "w", encoding="utf-8") as f:
                f.write(json.dumps(r) + "\n")
                f.write(json.dumps({"transcription_id": "t2", "error": "boom"}) + "\n")
            out = os.path.join(d, "page.html")
            buf = io.StringIO()
            with contextlib.redirect_stdout(buf):
                rp.main(["--data", d, "--out", out])
            printed = buf.getvalue()
            for w in WORDS + ["quintoppe"]:
                self.assertNotIn(w, printed)
            self.assertIn("takes: 1", printed)
            with open(out, encoding="utf-8") as fh:
                html = fh.read()
            m = re.search(r'<script type="application/json" id="data">(.*?)</script>', html, re.S)
            self.assertNotIn("<", m.group(1))
            data = json.loads(m.group(1))
            self.assertEqual(len(data["takes"]), 1)
            self.assertTrue(data["takes"][0]["audio"].startswith("file:///"))
            self.assertIn("%20", data["takes"][0]["audio"])
            self.assertEqual(len(data["takes"][0]["places"]), 2)
            self.assertEqual(data["takes"][0]["n"], 2)
        finally:
            shutil.rmtree(d, ignore_errors=True)


if __name__ == "__main__":
    unittest.main()
