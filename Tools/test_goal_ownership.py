"""Protect the reviewed feature tracker from stale per-build projections."""
import contextlib
import io
import re
from pathlib import Path
import sys
import tempfile
import unittest
from unittest.mock import patch

import project_ui_readiness as readiness


class GoalOwnershipTests(unittest.TestCase):
    def test_task_owners_and_sequential_checklist(self):
        root = readiness.TRACKER.parent
        tasks = (root / "TASKS.md").read_text(encoding="utf-8")
        checklist = (root / "Docs/Goals/Checklist.md").read_text(encoding="utf-8")
        goals = [f"G{i:02d}" for i in range(1, 16)]
        self.assertEqual(re.findall(r"^- \[[ xX]\] (G\d\d) - ", checklist, re.M), goals)
        records = re.findall(r"^\| ([IVX]+\.\d+[a-z]?|A\d+(?:\.\d+)?) \| (.*)$", tasks, re.M)
        self.assertGreaterEqual(len(records), 126)
        self.assertEqual(len(records), len({key for key, _ in records}))
        for key, row in records:
            self.assertIn(row.split("|")[-2].strip(), goals, key)
        self.assertRegex(tasks, r"XV .*G14")
        self.assertLessEqual(len(re.findall(r"^\| Trạng thái \| `IN_PROGRESS`", checklist, re.M)), 1)

    def test_every_feature_has_an_existing_goal_and_branch_parent(self):
        fields, rows = readiness.read_csv(readiness.TRACKER)
        self.assertEqual(fields, list(readiness.PUBLIC_FIELDS))
        goals = {p.name[:3] for p in (readiness.TRACKER.parent / "Docs/Goals").glob("G[0-9][0-9]_*.md")}
        self.assertEqual(goals, {f"G{i:02d}" for i in range(1, 16)})
        ids = {r["id"] for r in rows}
        self.assertEqual(len(rows), len(ids))
        self.assertIn("panel:bagSoulPanel/fragments/empty/chapter", ids)
        for row in rows:
            self.assertIn(row["goal_id"], goals, row["id"])
            if row["record_type"] == "ui_branch":
                self.assertIn(row["scope"], ids)
                self.assertTrue(row["id"].startswith(row["scope"] + "/"))
        delta = readiness.bind_goal_owners(rows, readiness.TRACKER)
        self.assertEqual(delta, {"missing_from_report": [], "new_in_report": []})

    def test_stale_reports_cannot_assign_owners_or_copy_native_evidence(self):
        with tempfile.TemporaryDirectory() as directory:
            tracker = Path(directory) / "features.csv"
            original = b"id,goal_id,goal_basis,UI_READY\na,G02,MODULE,NATIVE_PARTIAL\nb,G06,BRANCH,NATIVE_PARTIAL\n"
            tracker.write_bytes(original)
            rows = [{"id": "a", "goal_id": "G14", "UI_READY": "NOT_VERIFIED"}, {"id": "new"}]
            delta = readiness.bind_goal_owners(rows, tracker)
            self.assertEqual(delta, {"missing_from_report": ["b"], "new_in_report": ["new"]})
            self.assertEqual(rows[0], dict(id="a", goal_id="G02", goal_basis="MODULE", UI_READY="NOT_VERIFIED"))
            self.assertEqual(rows[1], dict(id="new", goal_id="G02", goal_basis="BACKLOG_NEW"))
            self.assertEqual(tracker.read_bytes(), original)

    def test_invalid_and_duplicate_assignments_fail(self):
        with tempfile.TemporaryDirectory() as directory:
            tracker = Path(directory) / "features.csv"
            for line in ("a,G16,MODULE", "a,,MODULE", "a,G02,", "a,G02,MODULE\na,G03,MODULE"):
                tracker.write_text("id,goal_id,goal_basis\n" + line, encoding="utf-8")
                with self.subTest(line=line), self.assertRaises(ValueError):
                    readiness.bind_goal_owners([], tracker)

    def test_root_matrix_is_never_a_projection_target(self):
        root = str(readiness.TRACKER)
        for target in ([root], ["output", "--summary", root]):
            with patch.object(sys, "argv", ["project_ui_readiness", "source", "layout", *target]), \
                    contextlib.redirect_stderr(io.StringIO()) as err, self.assertRaises(SystemExit):
                readiness.main()
            self.assertIn("historical evidence", err.getvalue())


if __name__ == "__main__":
    unittest.main()
