"""Offline regression for compare-login-saves.py. Run with python -B."""
import json
import re
import runpy
import unittest
from pathlib import Path


HERE = Path(__file__).resolve().parent
CHECK = runpy.run_path(str(HERE / "compare-login-saves.py"))
compare = CHECK["compare"]


def pair():
    def sample(i):
        bins = [0] * 13
        bins[5], bins[4] = 1, i - 1
        return dict(version="test", active=0, since="2026-01-01T00:00:00Z",
                    at=f"2026-01-01T00:00:0{i}Z", loginRoundTripMs=i * 720,
                    Login=dict(attempts=i, failures=0, bins=bins, peak=dict(totalMs=385.1)))
    return [sample(1), sample(2)]


class TestLoginSaves(unittest.TestCase):
    def test_actual_bounds(self):
        path = HERE.parents[1] / "服务端WebSocket/TwelveLegions/L12ExperienceMetrics.cs"
        source = path.read_text(encoding="utf-8-sig")
        bounds = re.search(r"int\[\] Bounds = (\[[0-9, ]+\])", source)
        self.assertEqual(json.loads(bounds[1]), list(CHECK["BOUNDS"]))

    def test_unchanged_maximum_does_not_identify_next_login(self):
        samples = pair()
        samples[0]["ignored"] = "do not copy"
        first, second = compare(samples)
        self.assertNotIn("ignored", first)
        self.assertEqual(first["saveUpperMs"], 385.1)
        self.assertTrue(first["exact"])
        self.assertEqual(second, dict(login=2, roundTripMs=1440, exact=False,
                                     saveLowerMs=250, saveUpperMs=350, outsideSaveAtLeastMs=1090))

    def test_rising_peak_and_overflow_bucket(self):
        rows = pair()
        rows[1]["Login"].update(bins=[0]*5+[1]+[0]*4+[1, 0, 0], peak=dict(totalMs=6100))
        rows[1]["loginRoundTripMs"] = 6650
        self.assertEqual(compare(rows)[1]["outsideSaveAtLeastMs"], 550)
        self.assertTrue(compare(rows)[1]["exact"])

    def test_split_header_timing_and_equivalent_timezone(self):
        rows = pair()
        rows[1].update(since="2026-01-01T08:00:00+08:00", loginAppMs=410.5, connectMs=60.25)
        first, second = compare(rows)
        self.assertNotIn("appMs", first)
        self.assertEqual(second["outsideAppMs"], 1029.5)
        self.assertEqual(second["appOutsideSaveAtLeastMs"], 60.5)
        self.assertEqual(second["remainingMs"], 969.25)
        self.assertFalse(second["exact"])

    def test_inconsistent_server_timing_or_changed_buckets(self):
        for change in [dict(loginAppMs=1500), dict(loginAppMs=240), dict(connectMs=300),
                       dict(loginAppMs=400, connectMs=1050), dict(upperBoundsMs=[16, 25, 40])]:
            rows = pair()
            rows[1].update(change)
            with self.subTest(change=change), self.assertRaises(ValueError):
                compare(rows)

    def test_reject_noncomparable_windows(self):
        for patch in [dict(since="2026-01-01T00:00:01Z"), dict(at="2026-01-01T00:00:01Z"),
                      dict(version="next"), dict(active=1), dict(loginRoundTripMs=float("nan"))]:
            rows = pair()
            rows[1].update(patch)
            with self.subTest(patch=patch), self.assertRaises(ValueError):
                compare(rows)

    def test_reject_counter_reset_missing_or_extra_events(self):
        for patch in [dict(attempts=3), dict(failures=1), dict(bins=[0]*11),
                      dict(bins=[0]*4+[2]+[0]*8), dict(bins=[0]*4+[1, 1]+[0]*6+[1]),
                      dict(bins=[0]*5+[3]+[0]*7), dict(peak=dict(totalMs=480)),
                      dict(peak=dict(totalMs=380))]:
            rows = pair()
            rows[1]["Login"].update(patch)
            with self.subTest(patch=patch), self.assertRaises(ValueError):
                compare(rows)


if __name__ == "__main__":
    unittest.main()
