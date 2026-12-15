# Build- und Testprozess – THE HOLLOW BELOW

Owner: Session 6 (QA & Integration). Stand: 2026-12-15.

## 1. Überblick

| Stufe | Wo | Braucht Unity-Lizenz | Was sie beweist | Was sie **nicht** beweist |
|---|---|---|---|---|
| `qa-static` (GitHub Actions) | jeder Push/PR | nein | Repo-Integrität (.meta/GUIDs, asmdef-Schichten und Zyklen, doppelte Systeme, Git LFS, Build-Szenen, Merge-Marker), Tests der engine-unabhängigen C#-Logik (.NET-Harness), Tests der QA-Werkzeuge | dass das Unity-Projekt kompiliert oder läuft |
| `unity-ci` → `tests` | Push/PR mit Änderungen unter `Assets/`, `Packages/`, `ProjectSettings/` | **ja** | Kompilierung im Editor, EditMode- und PlayMode-Tests | Performance (CI hat keine GPU) |
| `unity-ci` → `build` | nach grünen Unity-Tests | **ja** | Player-Build macOS (arm64) und Windows x64 entsteht; Architektur des Binaries wird geprüft | Lauffähigkeit auf Zielgerät, Performance |
| Lokaler Integrationszyklus | `Tools/qa/integration_cycle.sh` | nein | alle `agent/*`-Branches lassen sich zusammenführen; statische Checks und .NET-Tests auf dem Kandidaten | wie `qa-static` |
| Gerätetests | MacBook Neo (Referenz), weitere Hardware | Build nötig | Performance, Langzeitstabilität, Thermik | – |

Grundsatz: **Fehlt eine Voraussetzung (Lizenz, Editor, Projekt), wird die Stufe übersprungen und als „NICHT AUSGEFÜHRT“ ausgewiesen – nie als bestanden.** Übersprungene Jobs erscheinen in GitHub grau, nicht grün; die Job-Zusammenfassung nennt den Grund.

## 2. Unity-Lizenz in GitHub Actions einrichten (einmalig, durch den Projektinhaber)

Repository → Settings → Secrets and variables → Actions:

| Secret | Inhalt |
|---|---|
| `UNITY_EMAIL` | E-Mail des Unity-Kontos |
| `UNITY_PASSWORD` | Passwort des Unity-Kontos |
| `UNITY_LICENSE` | Personal: vollständiger Inhalt der `.ulf`-Lizenzdatei |
| `UNITY_SERIAL` | alternativ bei Plus/Pro: Seriennummer |

Anleitung zur Aktivierung: GameCI-Dokumentation „Activation“ (game.ci/docs/github/activation). Ohne diese Secrets laufen keine Unity-Tests und keine Builds in CI.

## 3. Plattformen

| Plattform | CI-Build | Backend | Prüfung | Einschränkung |
|---|---|---|---|---|
| macOS Apple Silicon | `StandaloneOSX` auf Ubuntu (GameCI-Container) | Mono | `CiBuild` setzt Architektur `ARM64` (per Reflection auf `UnityEditor.OSXStandalone.UserBuildSettings.architecture`), Workflow prüft `file …/Contents/MacOS/*` auf `arm64` | IL2CPP-Release für macOS erfordert einen macOS-Host mit Xcode; nicht signiert/notarisiert (dafür Apple-Developer-Zertifikat nötig) |
| Windows x64 | `StandaloneWindows64` auf Ubuntu | Mono | Workflow prüft PE-Binary auf `x86-64` | IL2CPP-Release für Windows erfordert einen Windows-Host |

QA-Builds (`-thbQaBuild`, Standard bei Push) sind Development-Builds mit dem Define `THB_QA`; nur sie enthalten den Perf-Recorder und den Soak-Runner. Release-Builds (`workflow_dispatch` mit `qa_build = false`) enthalten keinen QA-Code (asmdef-Define-Constraint `UNITY_EDITOR || DEVELOPMENT_BUILD || THB_QA`).

Lokaler Build (Unity installiert):

```bash
/Applications/Unity/Hub/Editor/<version>/Unity.app/Contents/MacOS/Unity -batchmode -quit \
  -projectPath . -buildTarget StandaloneOSX \
  -executeMethod HollowBelow.QA.Editor.CiBuild.Build \
  -customBuildTarget StandaloneOSX -customBuildPath Builds/macOS/TheHollowBelow.app -thbQaBuild \
  -logFile -
```

`CiBuild` bricht mit Exit-Code 1 ab, wenn keine Szene in den Build Settings aktiviert ist, der macOS-Build-Support fehlt oder der Build Fehler meldet.

Build-Pipeline (Q-04, `HollowBelow.QA.Editor.CiBuild`, **nicht im Editor ausgeführt**):

| Option | Werte | Standard |
|---|---|---|
| `-thbProfile` | `development` (Development-Build + `THB_QA`) / `release` | `development` mit `-thbQaBuild`, sonst `release` |
| `-thbBackend` | `mono` / `il2cpp` (IL2CPP nur auf nativem Host: macOS-Player auf macOS mit Xcode, Windows-Player auf Windows) | `mono` |
| `-thbMacArch` | `ARM64` (Apple Silicon) / `x64ARM64` (Universal) | `ARM64` |
| `-buildVersion` | Versionsstempel → `PlayerSettings.bundleVersion` (GameCI übergibt ihn); Build-Nummer aus `GITHUB_RUN_NUMBER` | Projektversion |

Menü: *Tools › Hollow Below › QA › Build …* (macOS Apple Silicon und Windows x64, jeweils Development/Release; Release nutzt IL2CPP, wenn der Host es kann). Neben dem Player entsteht `build_report.json` (THB-BUILD v1: Ziel, Profil, Backend, Architektur, Version, Commit, Ergebnis, Größe, Dauer, Fehler, Warnungen, Szenen). Geänderte Player-Settings (Defines, Backend, Version, Architektur) werden nach dem Build zurückgesetzt, damit lokal keine veränderten ProjectSettings zurückbleiben. Signieren und Notarisieren (M4) sind nicht Teil der Pipeline.

## 4. Caching

| Cache | Schlüssel | Zweck |
|---|---|---|
| `Library/` | Plattform + Hash über `Assets/**`, `Packages/**`, `ProjectSettings/**`, Fallback auf letzten Stand derselben Plattform | spart Asset-Import (größter Zeitanteil) |
| `.git/lfs` | Hash der LFS-Objektliste (`git lfs ls-files -l`) | spart LFS-Bandbreite/Kontingent |
| NuGet | Hash der `*.csproj` im Harness | schnelle .NET-Tests |

## 5. Große Binärdateien / Git LFS

- `.gitattributes` (Owner Session 1) leitet Modelle, Texturen, Audio, Video, Fonts, DLLs und gebackene Lichtdaten über LFS.
- `qa_integration_check.py` (Regel `LFS-MISSING`) schlägt fehl, wenn eine Binärdatei oder eine Datei > 5 MB nicht über LFS läuft. Das gilt für jede Session und jeden PR.
- Rohdaten aus Messläufen (CSV) gehören nicht ins Repo; nur die ausgewerteten Berichte unter `docs/perf-reports/`.
- GitHub-LFS-Kontingent beachten: CI checkt LFS nur in den Unity-Jobs aus und nutzt den Cache; `qa-static` arbeitet mit Pointern.

## 6. Lokale Befehle

```bash
python3 -m unittest discover -s Tools/qa/tests              # QA-Werkzeuge
python3 Tools/qa/qa_integration_check.py --root .            # Repo-Integrität
dotnet test Tools/DotNetHarness/QA.Tests                     # QA-C#-Kern + Akzeptanztests
Tools/qa/integration_cycle.sh --report docs/qa/cycles/<utc>.md  # CI-Prüfungen je Branch + Kandidat aller agent/*-Branches
Tools/qa/unity_compile_check/run.sh                          # Unity-seitiger QA-Code gegen UnityEngine-2021.3-Referenzen
python3 Tools/meta/unity_meta.py generate                  # fehlende .meta erzeugen (gemeinsames Werkzeug, Owner Lead)
python3 Tools/qa/perf_analyze.py run.csv --tier 30 --thermal thermal.csv
```

## 7. Aktueller Status

Siehe `docs/qa/QA_REPORT.md` → Abschnitt „Build-Status“ und „Plattformstatus“.
