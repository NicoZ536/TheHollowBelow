# Task Board

> Owner: `lead-architecture`. Primäre Aufgabenverwaltung sind die **GitHub Issues**; dieses Board ist die vom Lead
> gepflegte Übersicht (Stand: 2026-12-15). Sessions ändern diese Datei nicht – Status gehört ins Issue und in
> `docs/status/<rolle>.md`.

## Meilensteine

| Meilenstein | Ziel | Status |
|-------------|------|--------|
| **M0 Foundation** | Gerüst, Core, Contracts, CI, Grundsysteme mit Tests, Editor-Verifikation | **aktiv** |
| M1 Vertical Slice | Prolog + Zone 1–2 in Zielqualität, ≥ 30 FPS auf MacBook Neo | geplant |
| M2 Content Alpha | Alle Zonen, komplette Story, alle Gegner | geplant |
| M3 Beta | Feinschliff, Lokalisierung, Accessibility, Performance-Pass | geplant |
| M4 Release Candidate | Signierter, notarisierter Build | geplant |

## Kritischer Pfad M0

```
H-01 Editor-Erststart ──► L-03 Compile-Fixes ──► L-05 Layer/Physik ──► Q-04 Build-Pipeline
        │                         └──────────► R-01 URP-Tiers ──► R-02 Pfad/Upscaler ──► H-05 Neo-Baseline
        └──► W-03 Level-Builder ──► W-04 Greybox Z1/Z2                         ▲
R-04 Perf-Monitor ──► Q-03 Benchmark ─────────────────────────────────────────┘
G-01 Input ──► G-02 Player ──► G-03 Interaktion ──► Q-05 Integrationstests ◄── S-02 Story, W-02 Welt-Services
H-03 CI-Secrets ──► Q-02 Unity-CI (automatische Unity-Verifikation aller PRs)
```

## Sofort startbar (keine offenen Abhängigkeiten)

- **lead-architecture:** L-04 [#4](https://github.com/NicoZ536/TheHollowBelow/issues/4) (P1), L-06 [#6](https://github.com/NicoZ536/TheHollowBelow/issues/6) (P1)
- **rendering-performance:** R-01 [#13](https://github.com/NicoZ536/TheHollowBelow/issues/13) (P0), R-04 [#16](https://github.com/NicoZ536/TheHollowBelow/issues/16) (P0)
- **gameplay-ai:** G-01 [#20](https://github.com/NicoZ536/TheHollowBelow/issues/20) (P0), G-04 [#23](https://github.com/NicoZ536/TheHollowBelow/issues/23) (P0)
- **world-environment:** W-01 [#28](https://github.com/NicoZ536/TheHollowBelow/issues/28) (P0), W-02 [#29](https://github.com/NicoZ536/TheHollowBelow/issues/29) (P0), W-03 [#30](https://github.com/NicoZ536/TheHollowBelow/issues/30) (P1), W-07 [#34](https://github.com/NicoZ536/TheHollowBelow/issues/34) (P2)
- **story-audio:** S-01 [#35](https://github.com/NicoZ536/TheHollowBelow/issues/35) (P0), S-02 [#36](https://github.com/NicoZ536/TheHollowBelow/issues/36) (P0), S-03 [#37](https://github.com/NicoZ536/TheHollowBelow/issues/37) (P0), S-04 [#38](https://github.com/NicoZ536/TheHollowBelow/issues/38) (P0), S-08 [#42](https://github.com/NicoZ536/TheHollowBelow/issues/42) (P2)
- **qa-integration:** Q-01 [#43](https://github.com/NicoZ536/TheHollowBelow/issues/43) (P0), Q-06 [#48](https://github.com/NicoZ536/TheHollowBelow/issues/48) (P2)
- **human:** H-01 [#8](https://github.com/NicoZ536/TheHollowBelow/issues/8) (P0), H-02 [#9](https://github.com/NicoZ536/TheHollowBelow/issues/9) (P1), H-03 [#10](https://github.com/NicoZ536/TheHollowBelow/issues/10) (P0), H-04 [#11](https://github.com/NicoZ536/TheHollowBelow/issues/11) (P1)

## Integration laufender Arbeit (P0)

Fünf Sessions haben vor bzw. parallel zur Foundation begonnen. Angleichung je Session:

| Session | Issue | Stand beim Lead-Review |
|---------|-------|------------------------|
| rendering-performance | [#51](https://github.com/NicoZ536/TheHollowBelow/issues/51) | 1 Commit; zweite Wurzel `Assets/HollowBelow/`, keine .meta; eigener Harness grün (56 Tests) |
| qa-integration | [#52](https://github.com/NicoZ536/TheHollowBelow/issues/52) | 2 Commits; QA-Tooling, unity-ci/qa-static; Harness grün (40 Tests) |
| gameplay-ai | [#53](https://github.com/NicoZ536/TheHollowBelow/issues/53) | 3 Commits; Spieler, Interaktion, Inventar, Rätsel; keine .meta/Test-asmdef; eigener Harness grün |
| world-environment | [#54](https://github.com/NicoZ536/TheHollowBelow/issues/54) | noch nicht gepusht |
| story-audio | [#55](https://github.com/NicoZ536/TheHollowBelow/issues/55) | noch nicht gepusht |

## Aufgaben je Session (M0)

### Lead Architecture (`lead-architecture`, Label `agent:lead`)

| ID | Issue | Prio | Aufgabe | Abhängig von | Status |
|----|-------|------|---------|--------------|--------|
| L-01 | [#1](https://github.com/NicoZ536/TheHollowBelow/issues/1) | P0 | Projektgrundlage: Core, Contracts, CI, Dokumentation | – | ✅ erledigt |
| L-02 | [#2](https://github.com/NicoZ536/TheHollowBelow/issues/2) | P0 | GitHub-Koordination: Labels, Milestones, Issues, Agent-Branches | L-01 [#1](https://github.com/NicoZ536/TheHollowBelow/issues/1) | ✅ erledigt |
| L-03 | [#3](https://github.com/NicoZ536/TheHollowBelow/issues/3) | P0 | Editor-Verifikation des Bootstraps auswerten und Compile-Fehler beheben | H-01 [#8](https://github.com/NicoZ536/TheHollowBelow/issues/8) | ⏳ wartet |
| L-04 | [#4](https://github.com/NicoZ536/TheHollowBelow/issues/4) | P1 | Session-Flow (HollowBelow.Flow): Neues Spiel, Laden, Tod, Autosave | L-07 [#7](https://github.com/NicoZ536/TheHollowBelow/issues/7) | 🟢 startbar |
| L-05 | [#5](https://github.com/NicoZ536/TheHollowBelow/issues/5) | P1 | Layer, Physik-Matrix und Zeit-Einstellungen per Editor-Tool | L-03 [#3](https://github.com/NicoZ536/TheHollowBelow/issues/3) | ⏳ wartet |
| L-06 | [#6](https://github.com/NicoZ536/TheHollowBelow/issues/6) | P1 | M0-Integrationszyklus: PR-Reviews, Merges, Konfliktlösung | L-02 [#2](https://github.com/NicoZ536/TheHollowBelow/issues/2) | 🟢 startbar |
| L-07 | [#7](https://github.com/NicoZ536/TheHollowBelow/issues/7) | P0 | Contracts.Testing: Fakes für alle Contract-Interfaces | L-01 [#1](https://github.com/NicoZ536/TheHollowBelow/issues/1) | ✅ erledigt |

### Rendering & Performance (`rendering-performance`, Label `agent:rendering`)

| ID | Issue | Prio | Aufgabe | Abhängig von | Status |
|----|-------|------|---------|--------------|--------|
| R-01 | [#13](https://github.com/NicoZ536/TheHollowBelow/issues/13) | P0 | URP-Assets und Quality-Tiers per Editor-Generator | – | 🟢 startbar |
| R-02 | [#14](https://github.com/NicoZ536/TheHollowBelow/issues/14) | P1 | Rendering-Path- und Upscaler-Evaluation (ADR-003) | R-01 [#13](https://github.com/NicoZ536/TheHollowBelow/issues/13), Q-03 [#45](https://github.com/NicoZ536/TheHollowBelow/issues/45) | ⏳ wartet |
| R-03 | [#15](https://github.com/NicoZ536/TheHollowBelow/issues/15) | P1 | IQualityService und automatische Grafikoptimierung | R-01 [#13](https://github.com/NicoZ536/TheHollowBelow/issues/13) | ⏳ wartet |
| R-04 | [#16](https://github.com/NicoZ536/TheHollowBelow/issues/16) | P0 | IPerformanceMonitor und Debug-Overlay | – | 🟢 startbar |
| R-05 | [#17](https://github.com/NicoZ536/TheHollowBelow/issues/17) | P1 | Wahrnehmungseffekte (PerceptionDistortionRequested) | R-01 [#13](https://github.com/NicoZ536/TheHollowBelow/issues/13) | ⏳ wartet |
| R-06 | [#18](https://github.com/NicoZ536/TheHollowBelow/issues/18) | P1 | UI-Shell: Hauptmenü, Pause, Optionen, Laden/Speichern | G-01 [#20](https://github.com/NicoZ536/TheHollowBelow/issues/20) | ⏳ wartet |
| R-07 | [#19](https://github.com/NicoZ536/TheHollowBelow/issues/19) | P2 | Licht-Richtlinien und LightProfile-Prefabs | R-01 [#13](https://github.com/NicoZ536/TheHollowBelow/issues/13) | ⏳ wartet |

### Gameplay & AI (`gameplay-ai`, Label `agent:gameplay-ai`)

| ID | Issue | Prio | Aufgabe | Abhängig von | Status |
|----|-------|------|---------|--------------|--------|
| G-01 | [#20](https://github.com/NicoZ536/TheHollowBelow/issues/20) | P0 | Input-System: Actions-Asset, Input-Reader, Input-Lock, Rebinding | – | 🟢 startbar |
| G-02 | [#21](https://github.com/NicoZ536/TheHollowBelow/issues/21) | P0 | Player Controller und First-Person-Kamera | G-01 [#20](https://github.com/NicoZ536/TheHollowBelow/issues/20) | ⏳ wartet |
| G-03 | [#22](https://github.com/NicoZ536/TheHollowBelow/issues/22) | P0 | Interaktionssystem, Türen und Pickups | G-02 [#21](https://github.com/NicoZ536/TheHollowBelow/issues/21), L-07 [#7](https://github.com/NicoZ536/TheHollowBelow/issues/7) | ⏳ wartet |
| G-04 | [#23](https://github.com/NicoZ536/TheHollowBelow/issues/23) | P0 | Item-System und Inventar | – | 🟢 startbar |
| G-05 | [#24](https://github.com/NicoZ536/TheHollowBelow/issues/24) | P1 | Gesundheit, Verletzungen, Stress | G-02 [#21](https://github.com/NicoZ536/TheHollowBelow/issues/21) | ⏳ wartet |
| G-06 | [#25](https://github.com/NicoZ536/TheHollowBelow/issues/25) | P1 | Wahrnehmung und Geräuschmodell | G-02 [#21](https://github.com/NicoZ536/TheHollowBelow/issues/21) | ⏳ wartet |
| G-07 | [#26](https://github.com/NicoZ536/TheHollowBelow/issues/26) | P1 | KI-Framework, AI-Director und Hollowed v1 | G-06 [#25](https://github.com/NicoZ536/TheHollowBelow/issues/25) | ⏳ wartet |
| G-08 | [#27](https://github.com/NicoZ536/TheHollowBelow/issues/27) | P2 | HUD: Interaktionsprompt, Item-Feedback, Rettungsuhr | G-03 [#22](https://github.com/NicoZ536/TheHollowBelow/issues/22), G-05 [#24](https://github.com/NicoZ536/TheHollowBelow/issues/24) | ⏳ wartet |

### World & Environment (`world-environment`, Label `agent:world`)

| ID | Issue | Prio | Aufgabe | Abhängig von | Status |
|----|-------|------|---------|--------------|--------|
| W-01 | [#28](https://github.com/NicoZ536/TheHollowBelow/issues/28) | P0 | Zonen-Framework und Level-Streaming | – | 🟢 startbar |
| W-02 | [#29](https://github.com/NicoZ536/TheHollowBelow/issues/29) | P0 | Spawnpunkte, Stromnetz, Story-Trigger | – | 🟢 startbar |
| W-03 | [#30](https://github.com/NicoZ536/TheHollowBelow/issues/30) | P1 | Modular-Kit-Spezifikation und datengetriebener Level-Builder | – | 🟢 startbar |
| W-04 | [#31](https://github.com/NicoZ536/TheHollowBelow/issues/31) | P1 | Greybox Zone 1 und Zone 2 | W-01 [#28](https://github.com/NicoZ536/TheHollowBelow/issues/28), W-03 [#30](https://github.com/NicoZ536/TheHollowBelow/issues/30) | ⏳ wartet |
| W-05 | [#32](https://github.com/NicoZ536/TheHollowBelow/issues/32) | P2 | Prolog Zone 0: Konzept und Greybox | W-03 [#30](https://github.com/NicoZ536/TheHollowBelow/issues/30) | ⏳ wartet |
| W-06 | [#33](https://github.com/NicoZ536/TheHollowBelow/issues/33) | P1 | Welt-Licht-Controller (Strom, Flackern, Photosensitivität) | W-02 [#29](https://github.com/NicoZ536/TheHollowBelow/issues/29), R-07 [#19](https://github.com/NicoZ536/TheHollowBelow/issues/19) | ⏳ wartet |
| W-07 | [#34](https://github.com/NicoZ536/TheHollowBelow/issues/34) | P2 | Environment-Art-Plan je Zone | – | 🟢 startbar |

### Story & Audio (`story-audio`, Label `agent:story-audio`)

| ID | Issue | Prio | Aufgabe | Abhängig von | Status |
|----|-------|------|---------|--------------|--------|
| S-01 | [#35](https://github.com/NicoZ536/TheHollowBelow/issues/35) | P0 | Narrative Bibel und Skript Prolog + Akt 1 | – | 🟢 startbar |
| S-02 | [#36](https://github.com/NicoZ536/TheHollowBelow/issues/36) | P0 | Story-State und Story-Event-System | L-07 [#7](https://github.com/NicoZ536/TheHollowBelow/issues/7) | 🟢 startbar |
| S-03 | [#37](https://github.com/NicoZ536/TheHollowBelow/issues/37) | P0 | Lokalisierung (de/en) | – | 🟢 startbar |
| S-04 | [#38](https://github.com/NicoZ536/TheHollowBelow/issues/38) | P0 | Audio-Framework: IAudioCueService, Mixer, Snapshots | – | 🟢 startbar |
| S-05 | [#39](https://github.com/NicoZ536/TheHollowBelow/issues/39) | P1 | Musik- und Ambience-System | S-04 [#38](https://github.com/NicoZ536/TheHollowBelow/issues/38) | ⏳ wartet |
| S-06 | [#40](https://github.com/NicoZ536/TheHollowBelow/issues/40) | P1 | Untertitel und Geräusch-Untertitel | S-03 [#37](https://github.com/NicoZ536/TheHollowBelow/issues/37) | ⏳ wartet |
| S-07 | [#41](https://github.com/NicoZ536/TheHollowBelow/issues/41) | P1 | Dokumente und Audio-Logs | S-02 [#36](https://github.com/NicoZ536/TheHollowBelow/issues/36), S-03 [#37](https://github.com/NicoZ536/TheHollowBelow/issues/37) | ⏳ wartet |
| S-08 | [#42](https://github.com/NicoZ536/TheHollowBelow/issues/42) | P2 | Audio-Asset-Liste und Beschaffungsplan | – | 🟢 startbar |

### QA & Integration (`qa-integration`, Label `agent:qa`)

| ID | Issue | Prio | Aufgabe | Abhängig von | Status |
|----|-------|------|---------|--------------|--------|
| Q-01 | [#43](https://github.com/NicoZ536/TheHollowBelow/issues/43) | P0 | Testinfrastruktur und Teststandards | L-07 [#7](https://github.com/NicoZ536/TheHollowBelow/issues/7) | 🟢 startbar |
| Q-02 | [#44](https://github.com/NicoZ536/TheHollowBelow/issues/44) | P1 | Unity-CI aktivieren und pflegen | H-03 [#10](https://github.com/NicoZ536/TheHollowBelow/issues/10) | ⏳ wartet |
| Q-03 | [#45](https://github.com/NicoZ536/TheHollowBelow/issues/45) | P0 | Benchmark-System | R-04 [#16](https://github.com/NicoZ536/TheHollowBelow/issues/16) | ⏳ wartet |
| Q-04 | [#46](https://github.com/NicoZ536/TheHollowBelow/issues/46) | P1 | Build-Pipeline macOS | L-03 [#3](https://github.com/NicoZ536/TheHollowBelow/issues/3) | ⏳ wartet |
| Q-05 | [#47](https://github.com/NicoZ536/TheHollowBelow/issues/47) | P1 | Integrationstests M0 | Q-01 [#43](https://github.com/NicoZ536/TheHollowBelow/issues/43), G-03 [#22](https://github.com/NicoZ536/TheHollowBelow/issues/22), S-02 [#36](https://github.com/NicoZ536/TheHollowBelow/issues/36), W-02 [#29](https://github.com/NicoZ536/TheHollowBelow/issues/29) | ⏳ wartet |
| Q-06 | [#48](https://github.com/NicoZ536/TheHollowBelow/issues/48) | P2 | Abnahme-Checklisten: M0, Accessibility, Performance | – | 🟢 startbar |

### Mensch (Editor/Gerät) (`human`, Label `human-required`)

| ID | Issue | Prio | Aufgabe | Abhängig von | Status |
|----|-------|------|---------|--------------|--------|
| H-01 | [#8](https://github.com/NicoZ536/TheHollowBelow/issues/8) | P0 | Unity 6.3 LTS installieren und Projekt zum ersten Mal öffnen | L-01 [#1](https://github.com/NicoZ536/TheHollowBelow/issues/1) | 🟢 startbar |
| H-02 | [#9](https://github.com/NicoZ536/TheHollowBelow/issues/9) | P1 | Git LFS einrichten und Kontingent prüfen | – | 🟢 startbar |
| H-03 | [#10](https://github.com/NicoZ536/TheHollowBelow/issues/10) | P0 | Unity-Lizenz-Secrets für CI hinterlegen | – | 🟢 startbar |
| H-04 | [#11](https://github.com/NicoZ536/TheHollowBelow/issues/11) | P1 | Offene Entscheidungen OPEN-01 … OPEN-05 treffen | – | 🟢 startbar |
| H-05 | [#12](https://github.com/NicoZ536/TheHollowBelow/issues/12) | P1 | Baseline-Messung auf dem MacBook Neo | R-02 [#14](https://github.com/NicoZ536/TheHollowBelow/issues/14), Q-03 [#45](https://github.com/NicoZ536/TheHollowBelow/issues/45) | ⏳ wartet |

## Pflege

- Lead aktualisiert dieses Board bei jedem Integrationszyklus (L-06) anhand der Issues, PRs und Statusdateien.
- Neue Aufgaben entstehen als Issue (Vorlage „Aufgabe“) mit Session-Label, Priorität und Meilenstein; der Lead übernimmt sie hier.
- M1-Aufgaben werden gegen Ende von M0 aus GDD §5 (Zonen 0–2) und den M0-Ergebnissen abgeleitet.
