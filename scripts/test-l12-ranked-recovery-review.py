import hashlib
import json
import sqlite3
import tempfile
import unittest
from contextlib import closing
from pathlib import Path
from unittest.mock import patch

import l12_ranked_recovery_review as tool


def sha(raw):
    return hashlib.sha256(raw).hexdigest()


class OfflinePairs(unittest.TestCase):
    def setUp(self):
        self.event = dict(Version=2, MatchId="match", SeasonId="s1", FirstAccountId="a",
                          SecondAccountId="b", Winner=0, ConclusionKind="win")
        self.rows = [dict(MatchId="match", SeasonId="s1", AccountId=seat, Won=i == 0,
                          Outcome="loss" if i else "win", Delta=0, Before=1, After=1)
                     for i, seat in enumerate(("a", "b"))]
        self.state = dict(Version=12, BusinessVersion=8, RankedSettlements=self.rows,
                          RankedIntegrityAudits=[self.event])

    def entry(self, status="applied"):
        raw = json.dumps(self.event)
        return ["match", raw, sha(raw.encode()), status, "match", "s1", "a", "b", self.event["Winner"]]

    def check(self, category, row=None):
        r = tool.reconcile(self.state, [row or self.entry()])
        self.assertEqual(r["categories"].get(category), 1)
        self.assertEqual(r["status"], "compared" if category in ("matchedPairs", "invalidAudited") else "review")
        self.assertNotIn("FirstAccountId", json.dumps(r))

    def test_pairs_and_seat_mismatch(self):
        self.check("matchedPairs")
        row = self.entry()
        row[6] = "b"
        self.check("seatMismatch", row)
        self.rows[0]["Won"] = False
        self.check("resultMismatch")

    def test_draw_does_not_allow_points_or_invalid_without_audit(self):
        self.event.update(Winner=None, ConclusionKind="rule-draw")
        for row in self.rows:
            row.update(Won=False, Outcome="draw")
        self.check("matchedPairs")
        self.rows[0]["After"] += 1
        self.check("resultMismatch")
        self.event["ConclusionKind"] = "invalid"
        self.check("invalidWithRewards")
        self.rows.clear()
        self.check("invalidAudited")
        self.state["RankedIntegrityAudits"] = []
        self.check("auditMismatch")

    def test_legacy_is_not_bound_to_today(self):
        self.event["Version"] = 1
        self.state["RankedIntegrityAudits"] = [self.event.copy()]
        del self.event["SeasonId"]
        self.rows[0]["SeasonId"] = ""
        self.check("seasonMismatch")
        self.rows[1]["SeasonId"] = ""
        self.check("unboundSeasonPairs")

    def test_held_missing_and_pending_do_not_pass(self):
        self.state["RankedHeldRewards"] = [self.event]
        self.check("pairAndHold")
        self.rows.clear()
        self.check("heldOnly")
        del self.state["RankedHeldRewards"]
        self.check("appliedWithoutPair")
        for status in ("pending", "quarantined", "waived"):
            self.check(status, self.entry(status))
        self.check("otherStatus", self.entry("unknown"))

    def test_false_is_not_seat_zero(self):
        self.state["RankedIntegrityAudits"] = [dict(self.event, Winner=False)]
        self.check("auditMismatch")
        row = self.entry()
        row[-1] = 0.0
        self.check("invalidMatch", row)

    def test_corrupt_duplicate_and_unpaired(self):
        row = self.entry()
        row[2] = "a" * 64
        self.check("invalidDigest", row)
        with self.assertRaises(tool.CheckFailed):
            tool.reconcile(self.state, [row, row])
        self.assertEqual(tool.reconcile(self.state, [])["platformOnly"], 1)

    def test_pair_bound_to_manifest_no_wal_and_no_live_paths(self):
        with tempfile.TemporaryDirectory() as tmp:
            base = Path(tmp).resolve()
            root, ev = base/"db", base/"proof"
            root.mkdir()
            ev.mkdir()
            receipt = ev/"receipt.json"
            with closing(sqlite3.connect(root/"platform.db")) as p:
                body = json.dumps(self.state).encode()
                p.execute("create table storage_meta(key text primary key,value text)")
                p.execute("insert into storage_meta values('schema_version','15')")
                p.execute("create table platform_state(singleton_id integer primary key, schema_version, "
                          "storage_revision, business_version, snapshot_sha256, snapshot_json)")
                p.execute("insert into platform_state values(1,15,12,8,?,?)", (sha(body), body))
                p.commit()
            with closing(sqlite3.connect(root/"matches.db")) as m:
                m.execute("create table ranked_settlement_outbox(match_id,payload_json,payload_hash,status)")
                m.execute("create table matches(match_id,season_id,account_0,account_1,winner)")
                m.execute("insert into ranked_settlement_outbox values(?,?,?,?)", self.entry()[:4])
                m.execute("insert into matches values(?,?,?,?,?)", self.entry()[4:])
                m.commit()
            dbs = {p.name: [p.stat().st_size, sha(p.read_bytes())] for p in root.iterdir()}
            receipt.write_text(json.dumps(dict(source="f"*64, databases=dbs)), encoding="utf8")
            with patch.object(tool, "CACHE", root), patch.object(tool, "EVIDENCE", ev):
                self.assertEqual(tool.review(root, receipt)["status"], "compared")
                with self.assertRaises(tool.CheckFailed):
                    tool.review(base, receipt)
                broken = ev/"broken.json"
                dbs["matches.db"][1] = "0"*64
                broken.write_text(json.dumps(dict(source="f"*64, databases=dbs)), encoding="utf8")
                with self.assertRaises(tool.CheckFailed):
                    tool.review(root, broken)
                with self.assertRaises(tool.CheckFailed):
                    tool.review(root, receipt, platform_schema=16)
                with closing(sqlite3.connect(root/"platform.db")) as p:
                    p.execute("create table platform_body(singleton_id integer primary key,snapshot_json text)")
                    p.execute("insert into platform_body values(1,?)", (body.decode(),))
                    p.execute("alter table platform_state drop column snapshot_json")
                    p.execute("update platform_state set schema_version=16")
                    p.execute("update storage_meta set value='16'")
                    p.commit()
                dbs = {p.name: [p.stat().st_size, sha(p.read_bytes())] for p in root.iterdir()}
                receipt.write_text(json.dumps(dict(source="f"*64, databases=dbs)), encoding="utf8")
                with self.assertRaises(tool.CheckFailed):
                    tool.review(root, receipt)
                self.assertEqual(tool.review(root, receipt, platform_schema=16)["status"], "compared")
                (root/"platform.db-wal").touch()
                with self.assertRaises(tool.CheckFailed):
                    tool.review(root, receipt, platform_schema=16)
                with self.assertRaises(tool.CheckFailed):
                    tool.review(root, receipt)


if __name__ == "__main__":
    unittest.main()
