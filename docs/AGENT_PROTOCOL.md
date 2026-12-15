# Agent-Protokoll – Zusammenarbeit der Sessions

> Owner: `lead-architecture`. Verbindlich für jede Session vor jeder Arbeit. Version 1.1 (2026-12-15, Koordinationszyklus 2).

## 1. Sessions und Rollen

| Session | Branch | Rolle (Kurz) | Briefing |
|---------|--------|--------------|----------|
| `lead-architecture` | `agent/lead-architecture` | Architektur, Core, Contracts, CI, Doku, Koordination, Integration, Session-Flow | `docs/sessions/lead-architecture.md` |
| `rendering-performance` | `agent/rendering-performance` | URP, Licht-Technik, Post-Processing, Quality-Tiers, Auto-Quality, Performance-Monitor, UI-Shell/Menüs | `docs/sessions/rendering-performance.md` |
| `gameplay-ai` | `agent/gameplay-ai` | Input, Spieler, Kamera, Interaktion, Inventar, Items, Vitals, Gegner-KI, Wahrnehmung, HUD | `docs/sessions/gameplay-ai.md` |
| `world-environment` | `agent/world-environment` | Zonen/Szenen, Streaming, Spawnpunkte, Stromnetz, Trigger, Umgebungs-Assets, Licht-Platzierung, NavMesh | `docs/sessions/world-environment.md` |
| `story-audio` | `agent/story-audio` | Story-State/Events, Narrative-Inhalte, Dokumente, Untertitel, Lokalisierung, Audio-System, Sounds | `docs/sessions/story-audio.md` |
| `qa-integration` | `agent/qa-integration` | Testinfrastruktur, Integrationstests, Benchmark, Build-Pipeline, Unity-CI, Audits | `docs/sessions/qa-integration.md` |
| `human` | – | Unity-Editor-Schritte, MacBook-Neo-Tests, Lizenz-Assets, Secrets, Freigaben | Issues mit Label `human-required` |

> Hinweis: Falls die Cloud-Umgebung einer Session einen anderen Branch (z. B. `claude/…`) vorgibt, gilt für dieses
> Projekt der oben genannte `agent/<rolle>`-Branch, sofern der Nutzer im Session-Prompt nichts anderes festlegt.

## 2. Pflichtablauf jeder Session

**Beim Start (jedes Mal):**
1. `git fetch origin && git checkout agent/<rolle> && git merge origin/main` (Branch existiert bereits; sonst von `main` erstellen).
2. Lesen: `CLAUDE.md`, `docs/PROJECT_BIBLE.md`, `docs/ARCHITECTURE.md`, dieses Dokument, das eigene Briefing
   `docs/sessions/<rolle>.md`, `docs/DECISIONS.md` (neue ADRs), `docs/INTEGRATION_LOG.md` (letzte Einträge).
3. Offene Issues der eigenen Session prüfen: `gh api "repos/NicoZ536/TheHollowBelow/issues?labels=agent:<rolle>&state=open"`.
4. Eigene Statusdatei `docs/status/<rolle>.md` aktualisieren (Abschnitt „Aktuell“).

**Während der Arbeit:**
5. Nur Dateien im eigenen Besitz ändern (§4). Für alles andere: Issue an den Owner (§5).
6. Kleine, thematisch geschlossene Commits (§7). Mindestens bei jedem abgeschlossenen Teilschritt committen und pushen.
7. Vor jedem Push lokal prüfen (§8).

**Zum Abschluss eines Arbeitspakets:**
8. Pull Request `agent/<rolle>` → `main` mit ausgefüllter Vorlage. Issues mit `Closes #n` verknüpfen.
9. Statusdatei aktualisieren (erledigt, offen, Blocker, benötigte Mensch-Schritte).
10. Nach dem Merge durch den Lead: `git merge origin/main` in den eigenen Branch.

## 3. Kommunikationskanäle

| Kanal | Zweck | Wer schreibt |
|-------|-------|--------------|
| **GitHub Issues** | Aufgaben, Bugs, Schnittstellenwünsche, Fragen an andere Sessions, Mensch-Aufgaben | alle |
| **Pull Requests** | Lieferung, Review, Integrationsdiskussion | Owner; Review/Merge: Lead |
| `docs/status/<rolle>.md` | Aktueller Stand, Blocker, Übergaben, „was ich von wem brauche“ | nur die jeweilige Session |
| `docs/systems/<system>.md` | Systemdesign, öffentliche Assets, Kalibrierungen | Owner |
| `docs/DECISIONS.md` | Architekturentscheidungen (ADR) | Lead (Vorschläge per Issue) |
| `docs/INTEGRATION_LOG.md` | Merges, Integrationsprobleme, Lösungen | Lead |
| `docs/TASK_BOARD.md` | Übersicht über Meilensteine und Issues | Lead |

Gemeinsam beschriebene Dateien gibt es bewusst **nicht** – so entstehen keine Merge-Konflikte in der Dokumentation.

### 3.1 Labels
- Session: `agent:lead`, `agent:rendering`, `agent:gameplay-ai`, `agent:world`, `agent:story-audio`, `agent:qa`, `human-required`
- Typ: `task`, `bug`, `interface-change`, `question`, `blocked`, `architecture`
- Priorität: `prio:P0` (blockiert andere), `prio:P1` (Meilenstein-relevant), `prio:P2`
- Meilenstein: GitHub-Milestones `M0 Foundation` … `M4 Release Candidate`

### 3.2 Fragen an andere Sessions
Issue mit Label `question` + Session-Label des Empfängers, Titel `[Frage an <rolle>] …`. Der Empfänger antwortet im
Issue. Wenn die Antwort eine Schnittstelle betrifft, eröffnet der Lead daraus ein `interface-change`-Issue.

## 4. Dateibesitz (CI-geprüft: `Tools/ci/ownership.json`)

| Pfad | Owner |
|------|-------|
| `CLAUDE.md`, `README.md`, `docs/*.md` (Root), `docs/sessions/**`, `.github/**` (außer `unity-ci.yml`), `Tools/**`, `.gitignore`, `.gitattributes`, `.editorconfig` | lead-architecture |
| `Packages/**`, `ProjectSettings/**` (außer unten) | lead-architecture |
| `Assets/_Project/Core/**`, `Assets/_Project/Contracts/**`, `Assets/_Project/Flow/**`, `Assets/ThirdParty/**` | lead-architecture |
| `Assets/_Project/Rendering/**`, `Performance/**`, `UI/**`; `Tools/RenderingCoreTests/**` (Übergang bis zur Harness-Integration); `ProjectSettings/QualitySettings.asset`, `GraphicsSettings.asset`, `URPProjectSettings.asset`, `ShaderGraphSettings.asset` | rendering-performance |
| `Assets/_Project/Gameplay/**`, `AI/**` | gameplay-ai |
| `Assets/_Project/World/**`, `Levels/**`, `Environment/**`; `ProjectSettings/NavMeshAreas.asset`, `EditorBuildSettings.asset` | world-environment |
| `Assets/_Project/Story/**`, `Audio/**`; `ProjectSettings/AudioManager.asset`; `docs/narrative/**` | story-audio |
| `Assets/_Project/QA/**`; `.github/workflows/unity-ci.yml`, `.github/workflows/qa-*.yml`; `Tools/qa/**`, `Tools/DotNetHarness/QA.Tests/**`; `docs/qa/**`, `docs/perf-reports/**`; `QA_REPORT.md` (Übergang, Ziel: `docs/qa/`) | qa-integration |
| `docs/systems/<eigenes System>.md`, `docs/status/<rolle>.md` | jeweilige Session |

Zusätzliche Regeln:
- **Eine Projektwurzel (ADR-026, CI `check_repo.py layout`):** Code und Assets nur unter `Assets/_Project/<Bereich>/`; keine
  Ordner wie `Assets/HollowBelow/`, `Docs/`, `Content/`. Erzählinhalte (Dialogskripte, Dokumente) gehören nach
  `Assets/_Project/Story/Content/`, Doku nach `docs/`. Groß-/Kleinschreibungs-Varianten bestehender Pfade sind verboten.
- **Szenen, Prefabs, zentrale Konfigurationsdateien** haben immer genau einen Owner. Nur der Owner öffnet/speichert sie.
  Andere Sessions liefern Prefabs/Komponenten, die der Owner einbaut (Issue mit genauer Anleitung).
- Testszenen einer Session liegen in deren Bereich (`<Area>/Tests/Scenes/` bzw. `QA/TestScenes/`).
- Der Lead ändert fremde Dateien nur zur Konfliktlösung bei der Integration und dokumentiert das im INTEGRATION_LOG.
- Die CI lehnt PRs von `agent/*`-Branches ab, die fremde Pfade ändern.

## 5. Schnittstellenänderungen (Contracts, Core, SettingKeys, Layer, Pakete, ProjectSettings)

1. Anfragende Session eröffnet Issue mit Vorlage „Schnittstellenänderung“ (Label `interface-change` + eigenes Session-Label),
   inkl. konkreter Signatur, Begründung, betroffener Sessions, breaking ja/nein.
2. Lead entscheidet (in der Regel innerhalb des nächsten Arbeitszyklus), setzt die Änderung auf
   `agent/lead-architecture` um, erhöht `ContractsInfo.Version`, ergänzt den Contract-Changelog (ARCHITECTURE §9)
   und merged nach `main`.
3. Betroffene Sessions werden im Issue erwähnt (`agent:`-Labels) und mergen `main`.
4. **Bis zur Umsetzung** arbeitet die anfragende Session mit einem lokalen Adapter in ihrem eigenen Bereich weiter und
   markiert ihn mit `// TODO(interface-change #<n>)` – nicht als „fertig“ deklarieren.
5. Breaking Changes nur mit Übergangsphase (alte Signatur `[Obsolete]` für einen Meilenstein).
6. **Interface-Gate (ADR-027):** Hängt eine Aufgabe von einer Schnittstelle ab, die noch nicht in `Contracts` steht, wird sie
   **nicht begonnen** – auch nicht mit einem eigenen Ersatz-Interface. Stattdessen: Issue `interface-change`, Aufgabe auf
   `blocked` setzen, an einer anderen Aufgabe weiterarbeiten. Der Lead liefert den Vertrag, danach geht es los.
7. **Keine Doppel-Implementierungen:** Vor dem Bau eines Systems ARCHITECTURE §5.6 (Querschnitts-Zuständigkeiten) prüfen.
   Gibt es einen Owner, wird dessen Contract genutzt.

## 6. Konflikte

- **Nie** fremde Änderungen überschreiben, zurücksetzen oder per Force-Push entfernen.
- Merge-Konflikt beim `git merge origin/main` in eigenen Dateien: selbst lösen. In fremden Dateien: nicht lösen –
  Merge abbrechen (`git merge --abort`), Issue `[Konflikt] …` mit Label `blocked` + `agent:lead` erstellen.
- Fachliche Konflikte (zwei Sessions brauchen unvereinbare Dinge): Issue an Lead, Lead entscheidet per ADR.
- Unklare Zuständigkeit: Lead fragen, nicht raten.

## 7. Commits und Pull Requests

- Commit-Format: `<bereich>: <Imperativ, was> ` + Leerzeile + Begründung/Details.
  Beispiele: `gameplay: add stamina model with sprint lockout`, `docs(status): update gameplay-ai blockers`.
- Keine generierten Dateien (`Library/`, `Temp/`, `obj/`, Builds) committen. Binärdateien nur über Git LFS (ASSET_PIPELINE §8).
- PR-Titel: `[<rolle>] <Ergebnis>`; Beschreibung nach Vorlage; jede ungeprüfte Annahme nennen.
- PRs klein halten (Richtwert < 1500 geänderte Zeilen ohne Daten/Generiertes).
- Merge nach `main` ausschließlich durch den Lead (Merge-Commit, kein Squash – Historie der Sessions bleibt erhalten).

## 8. Prüfungen vor jedem Push

```bash
python3 Tools/meta/unity_meta.py generate        # .meta für neue Dateien/Ordner unter Assets/ erzeugen
python3 Tools/meta/unity_meta.py check           # keine fehlenden/verwaisten Metas, eindeutige GUIDs
python3 Tools/ci/check_repo.py asmdefs           # Assembly-Abhängigkeitsregeln
python3 Tools/ci/check_repo.py ownership agent/<rolle> origin/main
python3 Tools/ci/run_harnesses.py                # alle .NET-Harness-Projekte (wie CI)
```
.NET SDK installieren (falls nötig): `apt-get install -y dotnet-sdk-8.0`.

**Harness je Session:** Der Lead-Harness (`Tools/DotNetHarness`) baut `Core`, `Contracts` und alle `<Area>/Domain`-Assemblies
und testet Core/Contracts. Jede Session betreibt für ihre engine-freien Tests ein eigenes Testprojekt
(`*Tests.csproj`) entweder in `Assets/_Project/<Area>/DotNetHarness~/` (Unity ignoriert `~`-Ordner) oder in
`Tools/<Name>Tests/`. `Tools/ci/run_harnesses.py` findet und startet alle; die CI ist nur grün, wenn alle grün sind.
Testcode unter `Assets/` braucht zusätzlich eine Test-asmdef (sonst landet er in Assembly-CSharp ohne NUnit).

Unity-abhängiger Code wird durch `unity-ci.yml` geprüft, sobald die Secrets `UNITY_LICENSE`, `UNITY_EMAIL`,
`UNITY_PASSWORD` gesetzt sind (Human-Task H-03). Bis dahin: im PR als „nicht im Editor kompiliert“ kennzeichnen und
besonders sorgfältig gegen die Unity-6-API schreiben.

**.meta-Dateien:** Jede neue Datei und jeder neue Ordner unter `Assets/` braucht im selben Commit eine `.meta` mit
eindeutiger GUID. Niemals vorhandene `.meta`-Dateien neu erzeugen oder GUIDs ändern (bricht Referenzen).

## 9. Definition of Done

Ein Arbeitspaket ist fertig, wenn:
1. alle Abnahmekriterien des Issues erfüllt sind,
2. Code kompiliert (Harness; Unity-CI falls verfügbar) und Tests für neue Logik existieren und grün sind,
3. keine Platzhalter/Fake-Implementierungen als fertig deklariert sind,
4. Performance-Budget eingehalten bzw. Auswirkung bewertet ist,
5. Systemdoku `docs/systems/<system>.md` und Statusdatei aktualisiert sind,
6. der PR offen gelegt hat, was nicht verifiziert werden konnte und welche Mensch-Schritte nötig sind.

## 10. Mensch-Aufgaben (`human-required`)

Sessions formulieren Editor-/Geräte-Schritte als Issue mit Label `human-required`: Ziel, genaue Klickfolge oder
Menübefehl (bevorzugt eigene Editor-Menüpunkte unter `Hollow Below/…`, die die Session vorher implementiert hat),
erwartetes Ergebnis, was zu committen ist. Der Mensch committet Ergebnisse auf den Branch der anfordernden Session
oder auf `main` nach Absprache mit dem Lead.

## 11. Eskalation

Blockiert länger als einen Arbeitszyklus → Issue mit `blocked` + `prio:P0` + `agent:lead`. Der Lead priorisiert neu,
liefert einen Workaround oder ändert die Aufgabenverteilung (dokumentiert in TASK_BOARD und INTEGRATION_LOG).
