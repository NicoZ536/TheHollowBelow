# Status: `lead-architecture`

> Nur diese Session schreibt in diese Datei. Lead liest sie bei jedem Integrationszyklus.

## Aktuell
- Koordinationszyklus 5 abgeschlossen (2026-12-15). Alle Aufgaben, die ohne Unity-Editor und ohne Hardware machbar sind, sind
  auf `main`: Contracts 0.7.0, 8/8 .NET-Harnesses mit **794 Tests** grün, 47 Assemblies, Meta, Layout und Ownership fehlerfrei.
- Nächste Lead-Aufgabe: **L-03** (#3) – Editor-Verifikation des Bootstraps, sobald H-01 erledigt ist (Compile-Fehler sammeln und je
  Owner als Issue verteilen). Danach M1-Planung (Vertical Slice CH00–CH02).

## Erledigt
- Fundament: Projektstruktur, Core (EventBus, ServiceRegistry, Save, Settings, GameState, Tick, Log, MiniJson, StableIds,
  FrameTimeStatistics, TimeScalePolicy), Composition Root `GameBootstrap`, ProjectSettingsGuard, CI-Werkzeuge und
  Ownership-Prüfung, alle 9 Pflichtdokumente, Session-Briefings.
- Contracts 0.1.0 → 0.7.0 (additiv), CanonIds, GameLayers, SettingKeys, ContractFakes.
- Session-Flow (Flow/Domain + Runtime, 17 Tests), ADR-001 … ADR-032.
- Integration: Lead-PRs #49 … #137. Session-PRs #77, #90, #91, #93, #103, #105, #106, #107, #112, #113, #115, #120, #122, #128,
  #132, #133, #136, #138 und #139 wurden vor dem Merge simuliert gemergt und vollständig getestet.

## Blocker / benötigt von anderen
- Keine Session-Blocker. Alles Weitere setzt einen Unity-Editor oder das MacBook Neo voraus.

## Benötigte Mensch-Schritte
- H-01 (#8) Unity 6000.3.30f1 installieren, Projekt öffnen → danach L-03, #75, #89, #127.
- H-02 (#9) Git LFS, H-03 (#10) CI-Lizenz-Secrets (→ Q-02 #44), H-04 (#11) OPEN-01 … OPEN-07, H-05 (#12) Neo-Baseline, #129 R-02-Messung.

## Übergabe-Notizen
- Merge-Regel: Nur der simulierte Head-Commit wird gemergt (`sha`-Bedingung), erst nach grüner CI.
- Setting-Keys und Text-Keys teilen keine Präfixe (`ui.*` = nur Lokalisierung; Settings: `gfx.`, `audio.`, `a11y.`, `input.`, `app.`).
- `Time.timeScale` schreibt ausschließlich der Core (TimeScalePolicy über GameBootstrap).
