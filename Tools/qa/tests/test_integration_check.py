"""Unit tests for Tools/qa/qa_integration_check.py using throw-away fake Unity projects."""
import json
import subprocess
import sys
import tempfile
import unittest
import uuid
from pathlib import Path

QA_DIR = Path(__file__).resolve().parents[1]
sys.path.insert(0, str(QA_DIR))

import qa_integration_check as qic  # noqa: E402


def guid():
    return uuid.uuid4().hex


class FakeProject:
    def __init__(self, root: Path):
        self.root = root
        (root / "ProjectSettings").mkdir(parents=True)
        (root / "ProjectSettings" / "ProjectVersion.txt").write_text("m_EditorVersion: 6000.3.0f1\n")
        (root / "Assets").mkdir()
        subprocess.run(["git", "init", "-q", str(root)], check=True)

    def folder(self, rel: str, meta=True) -> Path:
        p = self.root / rel
        p.mkdir(parents=True, exist_ok=True)
        # create metas for every folder level under Assets
        cur = self.root / "Assets"
        for part in Path(rel).relative_to("Assets").parts:
            cur = cur / part
            m = cur.with_name(cur.name + ".meta")
            if meta and not m.exists():
                m.write_text(f"fileFormatVersion: 2\nguid: {guid()}\nfolderAsset: yes\n")
        return p

    def file(self, rel: str, content: str = "", meta=True, g=None) -> str:
        p = self.root / rel
        self.folder(str(Path(rel).parent))
        p.write_text(content)
        g = g or guid()
        if meta:
            p.with_name(p.name + ".meta").write_text(f"fileFormatVersion: 2\nguid: {g}\n")
        return g

    def asmdef(self, rel: str, name: str, refs=()):
        return self.file(rel, json.dumps({"name": name, "references": list(refs)}))

    def codes(self, rules=None):
        if rules:
            (self.root / "Tools" / "qa").mkdir(parents=True, exist_ok=True)
            (self.root / "Tools" / "qa" / "qa_rules.json").write_text(json.dumps(rules))
        return [f.code for f in qic.run(self.root).findings]


class IntegrationCheckTests(unittest.TestCase):
    def setUp(self):
        self._tmp = tempfile.TemporaryDirectory()
        self.p = FakeProject(Path(self._tmp.name))

    def tearDown(self):
        self._tmp.cleanup()

    def test_clean_project_has_no_findings(self):
        self.p.asmdef("Assets/_Project/Core/Runtime/Core.asmdef", "HollowBelow.Core")
        self.p.file("Assets/_Project/Core/Runtime/A.cs", "namespace HollowBelow.Core { public class A {} }")
        self.assertEqual(self.p.codes(), [])

    def test_missing_and_orphan_meta(self):
        self.p.file("Assets/_Project/x.txt", "x", meta=False)
        (self.p.root / "Assets/_Project/gone.png.meta").write_text(f"guid: {guid()}\n")
        codes = self.p.codes()
        self.assertIn("META-MISSING", codes)
        self.assertIn("META-ORPHAN", codes)

    def test_folder_without_meta(self):
        (self.p.root / "Assets" / "NoMeta").mkdir()
        self.assertIn("META-MISSING", self.p.codes())

    def test_duplicate_guid(self):
        g = guid()
        self.p.file("Assets/a.txt", "a", g=g)
        self.p.file("Assets/b.txt", "b", g=g)
        self.assertIn("GUID-DUPLICATE", self.p.codes())

    def test_unresolved_scene_reference_is_warning(self):
        known = self.p.file("Assets/m.mat", "%YAML 1.1\n")
        self.p.file("Assets/s.unity", f"%YAML 1.1\nm: {{fileID: 2, guid: {known}, type: 2}}\n"
                                      f"n: {{fileID: 2, guid: {guid()}, type: 2}}\n"
                                      "b: {fileID: 10303, guid: 0000000000000000f000000000000000, type: 0}\n")
        findings = qic.run(self.p.root).findings
        self.assertEqual([(f.code, f.severity) for f in findings], [("REF-UNRESOLVED", "warning")])

    def test_asmdef_cycle_and_layer_rule(self):
        self.p.asmdef("Assets/_Project/Core/Core.asmdef", "HollowBelow.Core", ["HollowBelow.Gameplay"])
        self.p.asmdef("Assets/_Project/Gameplay/Gameplay.asmdef", "HollowBelow.Gameplay", ["HollowBelow.Core"])
        codes = self.p.codes({"forbidden_references": [
            {"from": "HollowBelow\\.Core.*", "to": "HollowBelow\\.(Gameplay|AI).*", "reason": "core is bottom layer"}]})
        self.assertIn("ASMDEF-CYCLE", codes)
        self.assertIn("ASMDEF-LAYER", codes)

    def test_asmdef_guid_reference_resolves(self):
        g = self.p.asmdef("Assets/_Project/Core/Core.asmdef", "HollowBelow.Core")
        self.p.asmdef("Assets/_Project/AI/AI.asmdef", "HollowBelow.AI", [f"GUID:{g}"])
        self.assertEqual(self.p.codes(), [])

    def test_unknown_asmdef_reference_warns(self):
        self.p.asmdef("Assets/_Project/AI/AI.asmdef", "HollowBelow.AI", ["HollowBelow.Typo"])
        self.assertEqual(self.p.codes(), ["ASMDEF-REF"])

    def test_duplicate_assembly_name(self):
        self.p.asmdef("Assets/_Project/A/A.asmdef", "Same")
        self.p.asmdef("Assets/_Project/B/B.asmdef", "Same")
        self.assertIn("ASMDEF-DUPNAME", self.p.codes())

    def test_cs_outside_asmdef_warns(self):
        self.p.file("Assets/_Project/Loose/Thing.cs", "public class Thing {}")
        self.assertEqual(self.p.codes(), ["CS-NO-ASMDEF"])

    def test_duplicate_type_but_partial_allowed(self):
        self.p.asmdef("Assets/_Project/G/G.asmdef", "G")
        self.p.file("Assets/_Project/G/A.cs", "namespace N { public class Door {} }")
        self.p.file("Assets/_Project/G/B.cs", "namespace N { public class Door {} }")
        self.p.file("Assets/_Project/G/C.cs", "namespace N { public partial class Lamp {} }")
        self.p.file("Assets/_Project/G/D.cs", "namespace N { partial class Lamp {} }")
        self.p.file("Assets/_Project/G/E.cs", "// class Door in comment\nnamespace M { public class Door {} }")
        self.assertEqual(self.p.codes(), ["CS-DUPTYPE"])

    def test_nested_types_with_same_name_are_not_duplicates(self):
        self.p.asmdef("Assets/_Project/G/G.asmdef", "G")
        self.p.file("Assets/_Project/G/A.cs", "namespace N\n{\n    public class Door\n    {\n        public class Config {}\n    }\n}\n")
        self.p.file("Assets/_Project/G/B.cs", "namespace N;\npublic class Lamp\n{\n    public class Config {}\n}\n")
        self.p.file("Assets/_Project/G/C.cs", "namespace N;\npublic record struct Key(int Id);\npublic class Box<T> where T : class {}\n")
        self.assertEqual(self.p.codes(), [])

    def test_parallel_core_service_flagged(self):
        self.p.asmdef("Assets/_Project/Core/Core.asmdef", "Core")
        self.p.asmdef("Assets/_Project/Audio/Audio.asmdef", "Audio")
        self.p.file("Assets/_Project/Core/EventBus.cs", "namespace C { public sealed class EventBus {} }")
        self.p.file("Assets/_Project/Audio/AudioEventBus.cs", "namespace A { public class AudioEventBus {} }")
        codes = self.p.codes({"single_owner_types": {".*EventBus": ["Assets/_Project/Core/"]}})
        self.assertEqual(codes, ["SYSTEM-DUPLICATE"])

    def test_conflict_markers(self):
        self.p.asmdef("Assets/_Project/G/G.asmdef", "G")
        self.p.file("Assets/_Project/G/A.cs", "<<<<<<< HEAD\nclass A {}\n=======\nclass B {}\n>>>>>>> x\n")
        self.assertIn("CONFLICT-MARKER", self.p.codes())

    def test_binary_without_lfs(self):
        self.p.file("Assets/tex.png", "\x89PNG fake")
        subprocess.run(["git", "-C", str(self.p.root), "add", "-A"], check=True)
        self.assertIn("LFS-MISSING", self.p.codes())
        (self.p.root / ".gitattributes").write_text("*.png filter=lfs diff=lfs merge=lfs -text\n")
        self.assertNotIn("LFS-MISSING", self.p.codes())

    def test_missing_build_scene(self):
        (self.p.root / "ProjectSettings" / "EditorBuildSettings.asset").write_text(
            "%YAML 1.1\nEditorBuildSettings:\n  m_Scenes:\n  - enabled: 1\n    path: Assets/Scenes/Missing.unity\n"
            f"    guid: {guid()}\n")
        self.assertIn("SCENE-MISSING", self.p.codes())

    def test_missing_project_version(self):
        (self.p.root / "ProjectSettings" / "ProjectVersion.txt").unlink()
        self.assertIn("PROJECT-VERSION", self.p.codes())

    def test_cli_exit_code(self):
        self.p.file("Assets/x.txt", "x", meta=False)
        r = subprocess.run([sys.executable, str(QA_DIR / "qa_integration_check.py"), "--root", str(self.p.root)],
                           capture_output=True, text=True)
        self.assertEqual(r.returncode, 1, r.stdout + r.stderr)


class CycleTests(unittest.TestCase):
    def test_find_cycles(self):
        self.assertEqual(qic.find_cycles({"a": ["b"], "b": ["c"], "c": []}), [])
        self.assertEqual(qic.find_cycles({"a": ["b"], "b": ["a"]}), [["a", "b"]])
        self.assertEqual(qic.find_cycles({"a": ["a"]}), [["a"]])


if __name__ == "__main__":
    unittest.main()
