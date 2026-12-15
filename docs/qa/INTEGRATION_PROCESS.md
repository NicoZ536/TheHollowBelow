# Integrationsprozess – THE HOLLOW BELOW

Owner: Session 6 (QA & Integration). Ergänzt `AGENT_PROTOCOL.md` (Session 1), sobald dieses vorliegt; bei Widerspruch gilt `AGENT_PROTOCOL.md`.

## 1. Ablauf je Integrationszyklus

1. `Tools/qa/integration_cycle.sh` baut einen Wegwerf-Kandidaten: `agent/qa-integration` + alle `agent/*`-Branches. Kein Branch einer anderen Session wird verändert, nichts wird gemergt oder gepusht.
2. Pro Branch: Review (Checkliste unten), Integrations-Check, alle .NET-Tests, QA-Akzeptanztests.
3. Befunde → `QA_REPORT.md` (Abschnitt „Integrationsprobleme“, mit ID `INT-<Zyklus>-<Nr>`), Eintrag in `INTEGRATION_LOG.md` (sobald von Session 1 angelegt).
4. **Benachrichtigung** der verantwortlichen Session mit: Commit, Befund, erwartete Korrektur, Blocker ja/nein.
5. **Erneuter Test** nach Korrektur-Push; Befund erst dann schließen, wenn der neue Commit geprüft ist.
6. Merge nach `main` nur über Pull Request, nur wenn: keine Blocker offen, `qa-static` grün, Unity-CI grün **oder** ausdrücklich als „nicht ausgeführt – Lizenz fehlt“ ausgewiesen und vom Projektinhaber akzeptiert. QA führt keine unkontrollierten Merges durch.

## 2. Review-Checkliste je Pull Request / Branch

- [ ] Liegt alles unter der vereinbarten Struktur (`Assets/_Project/<Bereich>/…`)? Keine zweite Wurzel.
- [ ] Jede Datei und jeder Ordner unter `Assets/` hat eine committete `.meta` (`gen_missing_meta.py`, wenn ohne Editor gearbeitet wird). Keine doppelten GUIDs.
- [ ] Jede `.cs` liegt in einer `.asmdef`; Referenzen folgen den Schichten (Core ← Contracts ← Features; keine Feature→Feature-Querverweise ohne Contract; keine Runtime→Editor/Tests/QA-Referenz). Keine Zyklen.
- [ ] Keine Parallel-Implementierung eines Core-Dienstes (EventBus, Save, Settings, ServiceRegistry, GameStateMachine, TickScheduler).
- [ ] Schnittstellen entsprechen den Contracts; Contract-Änderungen sind mit Session 1 abgestimmt und in `DECISIONS.md` vermerkt.
- [ ] Binärdateien über Git LFS; keine Build-Artefakte (`bin/`, `obj/`, `Library/`) im Commit.
- [ ] Szenen/Prefabs: keine fehlenden Skripte, keine unaufgelösten GUIDs, neue Szenen in den Build Settings, falls sie im Spiel geladen werden.
- [ ] Projekt-Einstellungen (`ProjectSettings/`, `Packages/manifest.json`) nur durch Session 1 oder mit deren Freigabe geändert.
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

QA führt im `QA_REPORT.md` für jedes System genau einen dieser Zustände: **fehlt** · **implementiert, ungeprüft in Unity** · **getestet (Harness)** · **getestet (Unity)** · **abgenommen (Gerät)**.

## 4. Befund-Schweregrade

| Grad | Bedeutung | Folge |
|---|---|---|
| Blocker | verhindert Merge/Start/Build oder bricht ein anderes System | Merge gesperrt bis Korrektur |
| Hoch | Anforderung verletzt, Workaround möglich | Korrektur vor Feature-Abnahme |
| Mittel | Qualitäts-/Wartbarkeitsproblem | Korrektur im nächsten Zyklus |
| Niedrig | Kosmetik | gesammelt |
