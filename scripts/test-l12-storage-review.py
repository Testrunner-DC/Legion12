import json
import unittest
import hashlib
import tempfile
import subprocess
import sys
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
    def test_independent_local_and_remote_slots_and_copy_before_release(self):
        rows = [copy(0, "opt"), copy(1, "www"), copy(2, "opt"), copy(1, "opt"),
                copy(0, "test"), copy(2, "test")]
        rows += [copy(i, registered=True) for i in range(3, 18)]
        result = review(rows, NOW)["rotation"]
        self.assertEqual(set(result["keep"]["production"]), {rows[0]["digest"], rows[1]["digest"]})
        self.assertTrue(all(copy(i)["digest"] in result["keep"]["nas"] for i in range(3, 10)))
        self.assertEqual(2, len(result["keep"]["test"]))
        self.assertFalse(result["remove"])
        self.assertIn("copy-and-verify-first", {a["target"] for a in result["actions"]})
        rows += [copy(2, registered=True)]
        self.assertIn("review-local-locks", {a["target"] for a in review(rows, NOW)["rotation"]["actions"]})
        self.assertNotIn("review-local-locks",
                         {a["target"] for a in review(rows, NOW, unknown=1)["rotation"]["actions"]})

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

    def test_cold_proof_digest_binds_original_bytes_even_with_equivalent_json(self):
        with tempfile.TemporaryDirectory() as tmp:
            root = Path(tmp).resolve()
            folder = root/"pinned-test"
            folder.mkdir()
            row = copy(0)
            path = folder/row["name"]
            path.write_bytes(b"one")
            digest = hashlib.sha256(path.read_bytes()).hexdigest()
            (folder/(path.name+".sha256")).write_bytes((digest+"  "+path.name+"\n").encode())
            proof = dict(schema=1, verified=True, backupSha256=digest, sqliteQuickCheck="ok",
                         latestDatabaseAndWalEqualBackup=True, schemaAnchorsVerified=True)
            for suffix in (b"", b"\r\n"):
                raw = json.dumps(proof).encode() + suffix
                (folder/(path.name+".proof.json")).write_bytes(raw)
                rows, unknown = cold_inventory(root)
                self.assertEqual(0, unknown)
                self.assertTrue(rows[0]["verified"] and rows[0]["pinned"])
                self.assertEqual(hashlib.sha256(raw).hexdigest(), rows[0]["proofDigest"])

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

    def test_release_roots_are_bounded_and_duplicate_paths_count_once(self):
        with tempfile.TemporaryDirectory() as tmp:
            root = Path(tmp).resolve()
            temp, direct, batches = root/"test-temp", root/"evidence", root/"batches"
            cache = root/"release"
            direct.mkdir()
            first = cache/"run-a"/"verification-evidence"
            second = batches/"run-b"/"release"/"verification-evidence"
            skipped = batches/"run-b"/"unknown"/"verification-evidence"
            for index, location in enumerate((first, second, skipped)):
                run = "test-"+str(index)*32
                (temp/run).mkdir(parents=True)
                proof = location/("a"*40)/"day"/"test-storage"/run
                proof.mkdir(parents=True)
                record = dict(schema=1, runId=run, temporaryPath=str(temp/run),
                              status="retained", exitCode=1)
                (proof/"receipt.json").write_text(json.dumps(record))
            for options in [dict(releases=[first, second, first]),
                            dict(batches=[cache, batches]),
                            dict(releases=first, batches=[cache, batches])]:
                result = inventory(temp, direct, **options)
                self.assertEqual({"retained": 2, "missing": 1}, result["counts"])
                self.assertEqual(["release", "release"],
                                 [r["source"] for r in result["rows"][:2]])
                self.assertTrue(all(r["protected"] for r in result["rows"]))
                self.assertFalse(result["removalAuthorized"])
            cli = subprocess.run(
                [sys.executable, "-B", Path(__file__).with_name("l12_test_residue.py"),
                 temp, direct, "--releases", first, "--releases", second],
                capture_output=True, check=True)
            self.assertEqual({"retained": 2, "missing": 1}, json.loads(cli.stdout)["counts"])
            duplicate = second/("b"*40)/"another"/"test-storage"/("test-"+"0"*32)
            duplicate.mkdir(parents=True)
            combined = inventory(temp, direct, releases=[first, second])
            self.assertEqual("ambiguous", combined["rows"][0]["state"])
            self.assertEqual("trace-owner", combined["rows"][0]["followup"])

    def test_zero_exit_with_incomplete_counters_is_protected(self):
        with tempfile.TemporaryDirectory() as tmp:
            root = Path(tmp).resolve()
            run = "test-"+"a"*32
            entry = root/"test-temp"/run
            proof = root/"evidence"/run
            entry.mkdir(parents=True)
            proof.mkdir(parents=True)
            counters = dict(total=3255, executed=3252, passed=3252, skipped=0, failed=0)
            record = dict(schema=1, runId=run, temporaryPath=str(entry),
                          status="retained", exitCode=0, counters=counters)
            def observe():
                (proof/"receipt.json").write_text(json.dumps(record))
                result = inventory(entry.parent, proof.parent)
                self.assertFalse(result["removalAuthorized"])
                self.assertTrue(result["rows"][0]["protected"])
                return result["rows"][0]
            self.assertEqual("incomplete-counters", observe()["stage"])
            record["status"] = "success"
            self.assertEqual("unsafe", observe()["state"])
            counters.update(passed=3255, executed=3255)
            self.assertEqual("investigate-reuse", observe()["followup"])
            counters.update(failed=False)
            self.assertEqual("unsafe", observe()["state"])


class LegacyScopeTests(unittest.TestCase):
    def test_duplicate_paths_do_not_buy_capacity_or_prove_recovery(self):
        from l12_legacy_inventory import survey
        with tempfile.TemporaryDirectory() as tmp:
            base = Path(tmp)
            r = copy(1)
            for directory in ("formal-server-backups/current", "server-backups/older/group", "ignored"):
                f = base/directory/r["name"]
                f.parent.mkdir(parents=True)
                f.write_bytes(b"fake")
                Path(str(f)+".sha256").write_bytes((r["digest"]+"  "+r["name"]+"\n").encode())
            proof = Path(str(base/"server-backups/older/group"/r["name"])+".proof.json")
            proof.write_text(json.dumps(dict(verified=False, failedStage="sqlite_matches",
                                             reasonCode="TIME_BUDGET_EXCEEDED")))
            s = survey(base)
            self.assertEqual(8, s["logicalBytes"])
            self.assertEqual(4, s["outsideCurrentBytes"])
            self.assertEqual(1, s["repeatedSidecarGroups"])
            self.assertEqual({"missing": 1, "matches-check-timeout": 1}, s["proofCounts"])
            self.assertFalse(s["removalAuthorized"])
            self.assertTrue(all(row["protected"] for row in s["copies"]))
            proof.write_text(json.dumps(dict(schema=True, verified=True, backupSha256=r["digest"],
                                             sqliteQuickCheck="ok", latestDatabaseAndWalEqualBackup=True,
                                             schemaAnchorsVerified=True)))
            self.assertEqual(1, survey(base)["proofCounts"]["incomplete"])

    def test_unbound_legacy_copy_counted_but_never_authorized(self):
        from l12_legacy_inventory import survey
        with tempfile.TemporaryDirectory() as tmp:
            root = Path(tmp)
            with self.assertRaises(ValueError):
                survey(root)
            f = root/"formal-server-backups"/"current"/copy(3)["name"]
            f.parent.mkdir(parents=True)
            f.write_bytes(b"fake")
            Path(str(f)+".sha256").write_text("0"*64+"  other.tar.gz\n")
            r = survey(root)
            self.assertEqual(1, r["unbound"])
            self.assertNotIn("digest", r["copies"][0])
            self.assertFalse(r["removalAuthorized"])
            f.write_bytes(b"")
            with self.assertRaises(ValueError):
                survey(root)

if __name__ == "__main__":
    unittest.main()
