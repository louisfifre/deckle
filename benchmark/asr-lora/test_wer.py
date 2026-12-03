"""Unit tests of wer.py on synthetic texts (stdlib only): python -m unittest test_wer"""
import io
import json
import os
import sys
import tempfile
import unittest
from contextlib import redirect_stdout

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import wer  # noqa: E402


class AlignCounts(unittest.TestCase):
    def test_substitution(self):
        self.assertEqual(wer.align_counts(["a", "b", "c"], ["a", "x", "c"]), (1, 0, 0))

    def test_deletion(self):
        self.assertEqual(wer.align_counts(["a", "b", "c"], ["a", "c"]), (0, 1, 0))

    def test_insertion(self):
        self.assertEqual(wer.align_counts(["a", "c"], ["a", "b", "c"]), (0, 0, 1))

    def test_mixed(self):
        s, d, i = wer.align_counts("le chat dort sur le lit".split(), "le chien dort le lit ici".split())
        self.assertEqual((s, d, i), (1, 1, 1))

    def test_empty(self):
        self.assertEqual(wer.align_counts([], ["a", "b"]), (0, 0, 2))
        self.assertEqual(wer.align_counts(["a", "b"], []), (0, 2, 0))


def write(path, rows):
    with open(path, "w", encoding="utf-8") as f:
        for r in rows:
            f.write(json.dumps(r) + "\n")


class EndToEnd(unittest.TestCase):
    def setUp(self):
        self.tmp = tempfile.TemporaryDirectory()
        d = self.tmp.name
        self.ref = os.path.join(d, "ref.jsonl")
        self.base = os.path.join(d, "base.jsonl")
        self.tuned = os.path.join(d, "tuned.jsonl")
        write(self.ref, [
            {"transcription_id": "t1", "ref": "Le chat dort, sur le lit.", "status": "ok"},
            {"transcription_id": "t2", "ref": "Il fait beau aujourd'hui", "status": "ok"},
            {"transcription_id": "t3", "ref": "inaudible", "status": "unusable"},
            {"transcription_id": "t4", "ref": "un deux trois quatre", "status": "ok"},
        ])
        write(self.base, [
            {"transcription_id": "t1", "hyp": "le chien dort sur le lit"},   # 1 substitution
            {"transcription_id": "t2", "hyp": "il fait beau"},               # 1 deletion (aujourd'hui is one word)
            {"transcription_id": "t3", "hyp": "x"},
            {"transcription_id": "t4", "hyp": "un deux trois quatre cinq"},  # 1 insertion
        ])
        write(self.tuned, [
            {"transcription_id": "t1", "hyp": "Le chat dort sur le lit."},
            {"transcription_id": "t2", "hyp": "il fait beau aujourd'hui"},
            {"transcription_id": "t4", "hyp": "un deux trois quatre"},
        ])

    def tearDown(self):
        self.tmp.cleanup()

    def run_main(self, *extra):
        out = io.StringIO()
        with redirect_stdout(out):
            code = wer.main(["--ref", self.ref, "--hyp", "base=" + self.base, "tuned=" + self.tuned, *extra])
        return code, out.getvalue()

    def test_counts_and_normalisation(self):
        code, text = self.run_main()
        self.assertEqual(code, 0)
        self.assertIn("scored takes (in the reference and in every system): 3", text)
        # 6 + 4 + 4 = 14 reference words; base makes 3 errors, tuned none (case and punctuation are normalised away)
        self.assertIn("wer_percent base %.2f" % (100 * 3 / 14), text)
        self.assertIn("wer_percent tuned 0.00", text)
        self.assertIn("relative change -100.0 %", text)
        self.assertIn("unusable (left out): 1", text)

    def test_bootstrap_deterministic(self):
        refs, _ = wer.load_ref(self.ref)
        ids = ["t1", "t2", "t4"]
        b = wer.score(refs, wer.load_hyp(self.base)[0], ids)
        t = wer.score(refs, wer.load_hyp(self.tuned)[0], ids)
        first = wer.bootstrap_diff(b, t, ids, 200, 7)
        self.assertEqual(first, wer.bootstrap_diff(b, t, ids, 200, 7))
        self.assertLessEqual(first[0], first[1])
        self.assertLessEqual(first[1], 0.0)  # tuned never worse than base on any take

    def test_output_has_no_text(self):
        _, text = self.run_main()
        for word in ("chat", "chien", "beau", "trois"):
            self.assertNotIn(word, text)


if __name__ == "__main__":
    unittest.main()
