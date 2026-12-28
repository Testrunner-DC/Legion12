import unittest
from copy import deepcopy

from l12_experience_interval import BOUNDS, summarize


class IntervalTests(unittest.TestCase):
    def setUp(self):
        self.a = dict(commit="a" * 40, since="2026-12-27T00:00:00Z",
                      at="2026-12-27T01:00:00Z", bounds=BOUNDS,
                      timings={"save.Login": [10] + [0] * 12},
                      saves={"Login": dict(attempts=10, allocatedBytes=123, missingAllocation=0,
                                           suffixCommits=10, historyCorrectionCommits=0,
                                           equalLengthHistoryCommits=0, suffixBytesWritten=10)})
        self.b = deepcopy(self.a)
        self.b["at"] = "2026-12-27T02:00:00Z"
        self.b["timings"]["save.Login"] = [10, 18] + [0] * 7 + [1, 1, 2, 1]
        self.b["saves"]["Login"].update(attempts=30, allocatedBytes=123 + 20 * 2**20)

    def test_open_tail_failures_and_timeouts_are_not_extra_samples(self):
        row = summarize(self.b, self.a)["rows"]["save.Login"]
        self.assertEqual((20, 2, 1, 2, 1), tuple(row[k] for k in
                         ("samples", "over3000", "over5000", "failures", "timeouts")))
        self.assertEqual([3000, 5000], row["p95Ms"])
        self.assertEqual([5000, None], row["p99Ms"])
        self.assertEqual(1, row["meanAllocatedMiB"])

    def test_new_metrics_and_inflight_save(self):
        self.b["timings"]["client.inputToFree"] = [1] + [0] * 12
        self.b["saves"]["Login"]["attempts"] += 1
        rows = summarize(self.b, self.a)["rows"]
        self.assertEqual(1, rows["client.inputToFree"]["samples"])
        self.assertNotIn("meanAllocatedMiB", rows["save.Login"])

    def test_breakdown_keeps_independent_sample_counts_and_missing_steps(self):
        self.b["timings"]["client.inputToFeedbackFrame"] = [2, 3, 4] + [0] * 10
        self.b["timings"]["client.sendToAck"] = [0] * 9 + [3, 2, 2, 1]
        self.assertNotIn("breakdown", summarize(self.b))
        steps = summarize(self.b, self.a, include_breakdown=True)["breakdown"]["client"]
        self.assertEqual(5, steps["inputToFeedbackFrame"]["atMost50"])
        self.assertEqual(9, steps["inputToFeedbackFrame"]["samples"])
        self.assertEqual(5, steps["sendToAck"]["over3000"])
        self.assertEqual(2, steps["sendToAck"]["over5000"])
        self.assertIsNone(steps["frameToFree"])

    def test_slow_path_intersections_are_bounds_not_attribution(self):
        self.b["timings"]["save.Login"] = [10, 2] + [0] * 8 + [24, 0, 0]
        self.b["saves"]["Login"].update(attempts=36, historyCorrectionCommits=22,
                                          equalLengthHistoryCommits=3, suffixCommits=14)
        paths = summarize(self.b, self.a, include_breakdown=True)["breakdown"]["slowSaveBounds"]["save.Login"]
        self.assertEqual([20, 22], paths["historyCorrectionCommits"]["over5000Range"])
        self.assertEqual([1, 3], paths["equalLengthHistoryCommits"]["over5000Range"])
        self.assertEqual([2, 4], paths["suffixCommits"]["over5000Range"])

    def test_no_bounds_for_inconsistent_or_missing_save_counters(self):
        for edits in [dict(attempts=32), dict(equalLengthHistoryCommits=1), dict(suffixCommits=31)]:
            with self.subTest(edits=edits):
                b = deepcopy(self.b)
                b["saves"]["Login"].update(edits)
                b["timings"]["save.Other"] = [1] + [0] * 12
                paths = summarize(b, self.a, include_breakdown=True)["breakdown"]["slowSaveBounds"]
                self.assertEqual("incomplete", paths["save.Login"])
                self.assertEqual("unavailable", paths["save.Other"])

    def test_reset_restart_reversed_windows_and_bad_counts_stop_analysis(self):
        for change in [dict(commit="b"*40), dict(since="2026-12-27T00:01:00Z"),
                       dict(at=self.a["at"]), dict(bounds=[5]), dict(timings={}),
                       dict(timings={"save.Login": [9] + [0]*12}),
                       dict(timings={"save.Login": [True] + [0]*12}),
                       dict(timings={"save.Login": [10] + [0]*11 + [1]})]:
            with self.subTest(change=change), self.assertRaises(ValueError):
                summarize({**self.b, **change}, self.a)


if __name__ == "__main__":
    unittest.main()
