# Integrationsprozess – THE HOLLOW BELOW

Owner: Session 6 (QA & Integration). Verbindlich ist `docs/AGENT_PROTOCOL.md` (Lead); dieses Dokument beschreibt nur den QA-Anteil.

## 1. Ablauf je Integrationszyklus

1. `Tools/qa/integration_cycle.sh` baut einen Wegwerf-Kandidaten: `origin/agent/qa-integration` (enthält `main`) + alle `origin/agent/*`-Branches. Kein Branch einer anderen Session wird verändert, nichts wird gemergt oder gepusht.
2. Pro Branch: Review (Checkliste unten), gemeinsame Prüfungen (`Tools/meta/unity_meta.py check`, `Tools/ci/check_repo.py asmdefs`, `check_repo.py ownership <branch> origin/main`), `Tools/qa/qa_integration_check.py`, alle .NET-Harnesses, QA-Akzeptanztests.
3. Befunde → **GitHub-Issue an den Owner** (Label `bug` + Session-Label, z. B. `agent:rendering`; Blocker zusätzlich `blocked`), mit Commit, Reproduktion, erwarteter Korrektur. Zusammenfassung in `docs/qa/QA_REPORT.md` (IDs `INT-<Zyklus>-<Nr>` mit Issue-Nummer). `docs/INTEGRATION_LOG.md` pflegt der Lead.
4. **Erneuter Test** nach dem Korrektur-Push; das Issue wird erst geschlossen, wenn der neue Commit geprüft ist.
5. **Merges nach `main` macht ausschließlich der Lead** (AGENT_PROTOCOL §7). QA liefert dafür den Kandidaten-Bericht und markiert im PR-Review, was geprüft und was ungeprüft ist. QA führt keine Merges durch.

## 2. Review-Checkliste je Pull Request / Branch

- [ ] Liegt alles unter der vereinbarten Struktur (`Assets/_Project/<Bereich>/…`)? Keine zweite Wurzel.
- [ ] Jede Datei und jeder Ordner unter `Assets/` hat eine committete `.meta` (`python3 Tools/meta/unity_meta.py generate`, wenn ohne Editor gearbeitet wird). Keine doppelten GUIDs.
- [ ] Jede `.cs` liegt in einer `.asmdef`; Referenzen folgen den Schichten (Core ← Contracts ← Features; keine Feature→Feature-Querverweise ohne Contract; keine Runtime→Editor/Tests/QA-Referenz). Keine Zyklen.
- [ ] Keine Parallel-Implementierung eines Core-Dienstes (EventBus, Save, Settings, ServiceRegistry, GameStateMachine, TickScheduler).
- [ ] Schnittstellen entsprechen den Contracts; Contract-Änderungen nur per Issue `interface-change` (AGENT_PROTOCOL §5) und in `docs/DECISIONS.md` vermerkt.
- [ ] Keine Binärdateien aus Cloud-Sessions (LFS-Host dort nicht erreichbar); sonst nur über Git LFS. Keine Build-Artefakte (`bin/`, `obj/`, `Library/`).
- [ ] Szenen/Prefabs: keine fehlenden Skripte, keine unaufgelösten GUIDs, neue Szenen in den Build Settings, falls sie im Spiel geladen werden.
- [ ] Nur eigene Dateien geändert (`Tools/ci/ownership.json`); `ProjectSettings/`, `Packages/manifest.json` nur durch den Owner laut ownership.json.
- [ ] Tests vorhanden, inklusive Fehlerfällen; laufen lokal grün. Logik engine-unabhängig testbar, MonoBehaviours dünn.
- [ ] Keine Allokationen pro Frame in Hot Paths, keine `Find*`/`GetComponent` pro Frame, keine synchronen Ladevorgänge im Gameplay.
- [ ] Dokumentation der Session aktualisiert; Status im `TASK_BOARD.md` ehrlich (siehe 3.).

## 3. Definition of Done (gegen „unfertig, aber als fertig markiert“)

Ein Feature gilt erst als **fertig**, wenn:
1. es auf dem Integrationskandidaten ohne Konflikt und ohne Blocker-Befund liegt,
2. Unit- und QA-Akzeptanztests einschließlich Fehlerfällen grün sind,
3. es in Unity kompiliert und die EditMode-/PlayMode-Tests grün sind (**ohne Unity-Lauf höchstens „implementiert, ungeprüft in Unity“**),
4. es in einer spielbaren Szene erreichbar ist,
5. für performance-relevante Features eine Messung auf dem MacBook Neo vorliegt.

QA führt im `docs/qa/QA_REPORT.md` für jedes System genau einen dieser Zustände: **fehlt** · **implementiert, ungeprüft in Unity** · **getestet (Harness)** · **getestet (Unity)** · **abgenommen (Gerät)**.

## 4. Befund-Schweregrade

| Grad | Bedeutung | Folge |
|---|---|---|
| Blocker | verhindert Merge/Start/Build oder bricht ein anderes System | Merge gesperrt bis Korrektur |
| Hoch | Anforderung verletzt, Workaround möglich | Korrektur vor Feature-Abnahme |
| Mittel | Qualitäts-/Wartbarkeitsproblem | Korrektur im nächsten Zyklus |
| Niedrig | Kosmetik | gesammelt |
