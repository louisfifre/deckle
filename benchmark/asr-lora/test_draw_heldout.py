import io
import contextlib
import json
import os
import re
import shutil
import struct
import tempfile
import unittest
from collections import defaultdict

import draw_heldout as dh

WORDS = "le chat rouge mange une pomme verte près du vieux pont ancien".split()


def write_wav(path, seconds):
    n = int(16000 * seconds)
    data = b"\x00\x00" * n
    hdr = b"RIFF" + struct.pack("<I", 36 + len(data)) + b"WAVEfmt " + struct.pack("<IHHIIHH", 16, 1, 1, 16000, 32000, 2, 16) + b"data" + struct.pack("<I", len(data))
    with open(path, "wb") as f:
        f.write(hdr + data)


class T(unittest.TestCase):
    def setUp(self):
        self.tmp = tempfile.mkdtemp()
        self.corpus = os.path.join(self.tmp, "corpus")
        self.audio = os.path.join(self.tmp, "audio")
        self.out = os.path.join(self.tmp, "out")
        os.makedirs(self.audio)
        os.makedirs(os.path.join(self.corpus, "raw", "medium"))
        recs, n = [], 0
        for day in range(1, 9):
            for k in range(8):
                n += 1
                tid = "t%03d" % n
                dur = 20 + k
                content = "processed" if k == 7 else ("raw" if k % 2 else None)
                write_wav(os.path.join(self.audio, tid + ".wav"), dur)
                pl = {"transcription_id": tid, "audio_file": tid + ".wav", "duration_seconds": dur,
                      "text": " ".join(WORDS[(i + n) % len(WORDS)] for i in range(30))}
                if content:
                    pl["audio_content"] = content
                recs.append({"timestamp": "2026-09-%02dT10:%02d:00Z" % (day, k), "kind": "raw", "session": "s", "payload": pl})
        self.processed = {r["payload"]["transcription_id"] for r in recs if r["payload"].get("audio_content") == "processed"}
        with open(os.path.join(self.corpus, "raw", "medium", "corpus.jsonl"), "w", encoding="utf-8") as f:
            for r in recs:
                f.write(json.dumps(r) + "\n")

    def tearDown(self):
        shutil.rmtree(self.tmp, ignore_errors=True)

    def run_main(self, *extra, out=None):
        args = ["--corpus", self.corpus, "--audio", self.audio, "--out", out or self.out] + list(extra)
        buf = io.StringIO()
        with contextlib.redirect_stdout(buf):
            dh.main(args)
        return buf.getvalue()

    def ids(self, out=None):
        return dh.read_ids(os.path.join(out or self.out, "heldout-ids.txt"))

    def test_deterministic(self):
        self.run_main("--minutes", "6")
        other = os.path.join(self.tmp, "out2")
        self.run_main("--minutes", "6", out=other)
        self.assertEqual(self.ids(), self.ids(other))
        third = os.path.join(self.tmp, "out3")
        self.run_main("--minutes", "6", "--seed", "1", out=third)
        self.assertNotEqual(self.ids(), self.ids(third))

    def test_cap_target_processed(self):
        self.run_main("--minutes", "6", "--max-per-day", "1.5")
        ids = self.ids()
        takes = dh.eligible_takes(self.corpus, self.audio, 5, 90, None, True, set())
        per = defaultdict(float)
        total = 0
        for t in ids:
            per[takes[t]["day"]] += takes[t]["duration"]
            total += takes[t]["duration"]
        self.assertTrue(all(v <= 90 for v in per.values()))
        self.assertGreaterEqual(total, 360)
        self.assertLess(total, 360 + 30)
        self.assertFalse(set(ids) & self.processed)
        self.assertEqual(len(set(ids)), len(ids))

    def test_no_redraw(self):
        self.run_main("--minutes", "4")
        before = self.ids()
        msg = self.run_main("--minutes", "8", "--seed", "5")
        self.assertEqual(before, self.ids())
        self.assertIn("unchanged", msg)
        self.run_main("--minutes", "8", "--seed", "5", "--redraw")
        self.assertNotEqual(before, self.ids())

    def test_html(self):
        self.run_main("--minutes", "4")
        with open(os.path.join(self.out, "heldout-correct.html"), encoding="utf-8") as f:
            html = f.read()
        m = re.search(r'<script type="application/json" id="heldout-data">(.*?)</script>', html, re.S)
        items = json.loads(m.group(1))
        self.assertEqual([i["id"] for i in items], self.ids())
        self.assertTrue(all(i["audio"].startswith("file:///") and i["text"] for i in items))
        self.assertNotIn("http://", html.replace("http://www.w3.org", ""))
        self.assertEqual(html.count("<script"), 2)


if __name__ == "__main__":
    unittest.main()
