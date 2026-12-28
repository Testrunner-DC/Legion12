import json
import unittest
import hashlib
import tempfile
from datetime import datetime, timedelta, timezone
from pathlib import Path

from l12_recovery_inventory import cold_inventory, server_inventory, review, GIB
from l12_test_residue import inventory

NOW = datetime(2026, 12, 28, 4, tzinfo=timezone.utc)


def copy(day, where="nas", **kw):
    date = (NOW - timedelta(days=day)).strftime("%Y%m%dT%H%M%SZ")
    row = dict(volume=where, name=f"runtime-before-bbbbaaaacccc-{date}.tar.gz", verified=True,
               digest=hashlib.sha256(date.encode()).hexdigest(), bytes=5*GIB,
               pinned=False, checksumBound=True, registered=False)
    return {**row, **kw}


class ReviewTests(unittest.TestCase):
    def test_retention_is_a_union_and_never_a_deletion_permit(self):
        rows = [copy(i) for i in range(100)]
        result = review(rows + [copy(0, "opt"), copy(1, "www"), copy(2, "test")], NOW)
        self.assertEqual(101, len(result["points"]))
        self.assertEqual([7, 4, 3], [result["slotCounts"][k] for k in ("day", "week", "month")])
        self.assertEqual("review", result["capacity"])
        self.assertFalse(result["removalAuthorized"])
        self.assertTrue(all(row["protected"] for row in result["points"]))
        self.assertIn("observe-only", result["points"][0]["reasons"])

    def test_retransmission_and_unverified_do_not_hide_old_age(self):
        prior = copy(5, "www")
        rows = [copy(0, verified=False), prior, copy(1, digest=prior["digest"], pinned=True)]
        result = review(rows, NOW)
        self.assertEqual(120, result["nasAgeHours"])
        self.assertEqual("overdue", result["freshness"])
        self.assertIn("pin-or-unknown", result["points"][1]["reasons"])
        self.assertEqual(1, result["slotCounts"]["production-latest"])
        self.assertEqual("unknown", review([copy(0, verified=False)], NOW)["freshness"])

    def test_missing_requires_same_environment_name_and_digest(self):
        gap = dict(name=copy(0)["name"], expected=copy(0)["digest"])
        self.assertEqual([gap], review([copy(0), copy(1, "test")], NOW, [gap])["missingTestArchives"])
        self.assertEqual([], review([copy(0, "test")], NOW, [gap])["missingTestArchives"])

    def test_invalid_inputs_block(self):
        for bad in (copy(-1), copy(0, digest="0"*64), copy(1, digest=copy(0)["digest"], bytes=2),
                    copy(1, volume="other"), copy(2, bytes=True)):
            with self.assertRaises(ValueError):
                review([copy(0), bad], NOW)

    def test_server_index_only_binds_checksum_to_same_name_and_proof(self):
        with tempfile.TemporaryDirectory() as tmp:
            root = Path(tmp).resolve()
            path = root/copy(0)["name"]
            path.write_bytes(b"demo")
            digest = hashlib.sha256(b"demo").hexdigest()
            checksum = root/(path.name+".sha256")
            checksum.write_bytes((digest+"  "+path.name+"\n").encode())
            def observed(): return server_inventory({"opt": root})["rows"][0]
            self.assertTrue(observed()["checksumBound"])
            self.assertFalse(observed()["verified"])
            proof = dict(schema=1, verified=True, backupSha256=digest, sqliteQuickCheck="ok",
                         latestDatabaseAndWalEqualBackup=True, schemaAnchorsVerified=True)
            (root/(path.name+".proof.json")).write_text(json.dumps(proof))
            self.assertTrue(observed()["verified"])
            self.assertIn("proofDigest", observed())
            checksum.write_bytes((digest+"  different\n").encode())
            self.assertFalse(observed()["checksumBound"])

    def test_legacy_group_and_bad_checksum(self):
        with tempfile.TemporaryDirectory() as tmp:
            root = Path(tmp).resolve()
            folder = root/"old"/"nested"
            folder.mkdir(parents=True)
            (folder.parent/"nas-group.json").write_text('{"pinned":true}')
            path = folder/copy(0)["name"]
            path.write_bytes(b"one")
            (folder/(path.name+".sha256")).write_bytes(b"0"*64+b"  other\n")
            (folder/(path.name+".proof.json")).write_text("{}")
            rows, unknown = cold_inventory(root)
            self.assertEqual(0, unknown)
            self.assertTrue(rows[0]["pinned"])
            self.assertFalse(rows[0]["checksumBound"])
            self.assertEqual("unknown", review(rows, NOW)["freshness"])

    def test_residue_owners_and_proof_conflicts(self):
        with tempfile.TemporaryDirectory() as tmp:
            root = Path(tmp).resolve()
            temp, evidence = root/"test-temp", root/"evidence"
            release = root/"deploy"
            run = "test-"+"a"*32
            entry = temp/run
            direct = evidence/run
            past = release/("1"*40)/"day"/"test-storage"/run
            for p in (entry, direct, past):
                p.mkdir(parents=True)
            (entry/"example.db-wal").write_bytes(b"test")
            def row(hours=0):
                return inventory(temp, evidence, release,
                                 datetime.now(timezone.utc).timestamp()+hours*3600)["rows"][0]
            info = dict(schema=1, runId=run, temporaryPath=str(entry), status="retained", exitCode=1)
            self.assertEqual("ambiguous", row()["state"])
            direct.rmdir()
            self.assertEqual("unsafe", row()["state"])
            (past/"receipt.json").write_text(json.dumps(info))
            self.assertEqual("protect", row()["followup"])
            self.assertEqual("notify-owner", row(25)["followup"])
            self.assertEqual("manual-review", row(169)["followup"])
            self.assertEqual("nonzero-exit", row()["stage"])
            self.assertEqual(4, row()["databaseBytes"])
            observed = inventory(temp, evidence, batches=[past.parents[2]])
            self.assertEqual("batch", observed["rows"][0]["source"])
            self.assertTrue(row(169)["protected"])
            (past/"receipt.json").write_text(json.dumps({**info,"temporaryPath":str(root)}))
            self.assertEqual("unsafe", row()["state"])


if __name__ == "__main__":
    unittest.main()
