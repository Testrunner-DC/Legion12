import json
import unittest
from copy import deepcopy
from datetime import timedelta

from l12_season_review import instant, review, strict_object

DUE = "2026-10-01T09:00:00+08:00"
DONE = "2026-10-01T01:01:00Z"
NOW = instant(DONE)
PLAN = dict(status="completed", generation=2, scheduledAt=DUE, completedAt=DONE, attemptCount=2)
SAMPLE = {
    "observedAt": DONE,
    "catalog": {
        "current": dict(seasonId="new", previousSeasonId="old", lifecycleStatus="active",
                        activatedAt=DONE, activationPlan=PLAN),
        "archives": [dict(seasonId="old", nextSeasonId="new", archivedAt=DONE)],
    },
}


def check(sample, now=NOW):
    return review(sample, "old", "new", DUE, 2, now, 60)


class SeasonReviewTests(unittest.TestCase):
    def test_only_fresh_matching_outcome_passes(self):
        self.assertTrue(check(SAMPLE)["passed"])
        for delta in [-1, 61]:
            self.assertFalse(check(SAMPLE, NOW + timedelta(seconds=delta))["passed"])
        for invalid in [None, {}, {"status": "ok"}, dict(SAMPLE, observedAt="2026-10-01")]:
            self.assertFalse(check(invalid)["passed"])
        with self.assertRaises(ValueError):
            json.loads('{"catalog":1,"catalog":2}', object_pairs_hook=strict_object)

    def test_archive_and_plan_must_agree(self):
        for mutation in [dict(generation=True), dict(generation=1), dict(status="armed"),
                         dict(scheduledAt=DONE), dict(completedAt=DUE), dict(leaseExpiresAt=DONE)]:
            s = deepcopy(SAMPLE)
            s["catalog"]["current"]["activationPlan"].update(mutation)
            self.assertFalse(check(s)["passed"])
        for archives in [[], SAMPLE["catalog"]["archives"] * 2,
                         [dict(seasonId="old", nextSeasonId="other", archivedAt=DONE)]]:
            s = deepcopy(SAMPLE)
            s["catalog"]["archives"] = archives
            self.assertFalse(check(s)["passed"])

    def test_started_is_not_completed(self):
        s = deepcopy(SAMPLE)
        data = s["catalog"]
        data["next"] = data["current"]
        data["current"] = dict(seasonId="old", lifecycleStatus="active")
        plan = data["next"]["activationPlan"]
        plan.update(status="executing", leaseExpiresAt=DUE)
        self.assertEqual("expired-claim", check(s)["reason"])
        plan.update(status="waiting", lastErrorCode="synthetic")
        self.assertEqual("attempt-error", check(s)["reason"])
        plan.update(lastErrorCode=None)
        self.assertEqual("previous-not-finalized", check(s)["reason"])
        data["current"].update(finalizationStatus="finalized", finalizedAt=DUE)
        self.assertEqual("activation-incomplete", check(s)["reason"])
        plan.update(attemptCount=0)
        self.assertEqual("not-claimed", check(s)["reason"])


if __name__ == "__main__":
    unittest.main()
