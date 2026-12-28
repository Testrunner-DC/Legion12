"""Run on Linux to exercise descriptor-relative filesystem checks."""
import importlib.util
import os
import json
import unittest
from pathlib import Path
from tempfile import TemporaryDirectory
from unittest.mock import patch

source = Path(__file__).resolve().parents[1] / "ops/server/l12_storage_counters.py"
spec = importlib.util.spec_from_file_location("counters", source)
mod = importlib.util.module_from_spec(spec)
spec.loader.exec_module(mod)


class Counters(unittest.TestCase):
    def test_fixed_scope_and_failure(self):
        with patch.object(mod, "measure", side_effect=[9, PermissionError(), 0, TimeoutError()]):
            view = mod.snapshot()
        self.assertEqual(set(view), {"Observed", "Schema", "OptReleases", "OptBackups", "WwwReleases", "WwwBackups"})
        self.assertEqual(view["OptReleases"], 9)
        self.assertEqual(view["OptBackups"], 0)
        self.assertIsNone(view["WwwReleases"])
        self.assertIsNone(view["WwwBackups"])
        self.assertLess(len(json.dumps(view)), 1024)

    @unittest.skipUnless(os.name == "posix", "requires Linux directory descriptors")
    def test_walk_and_limits(self):
        with TemporaryDirectory() as d:
            folder = Path(d).resolve()
            (folder / "sub").mkdir()
            (folder / "sub/file").write_bytes(b"test")
            (folder / "link").symlink_to(folder / "sub", target_is_directory=True)
            self.assertEqual(mod.measure(folder), 4)
            with self.assertRaises(OSError):
                mod.measure(folder / "link")
            with self.assertRaises(TimeoutError):
                mod.measure(folder, budget=1)
            os.mkfifo(folder / "unknown")
            with self.assertRaises(ValueError):
                mod.measure(folder)


if __name__ == "__main__":
    unittest.main()
