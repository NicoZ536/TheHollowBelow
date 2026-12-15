# Systemdokumentation

Jede Owner-Session dokumentiert ihre Systeme hier in einer eigenen Datei (nur der Owner schreibt sie):

| Datei | Owner |
|-------|-------|
| `rendering.md`, `performance.md`, `ui.md` | rendering-performance |
| `gameplay.md`, `ai.md` | gameplay-ai |
| `world.md` | world-environment |
| `story.md`, `audio.md` | story-audio |
| `qa.md` | qa-integration |

Pflichtabschnitte: Zweck · Architektur (Klassen, Datenfluss) · implementierte/genutzte Contracts · ScriptableObject-Daten ·
**Öffentliche Assets** (Prefabs/Komponenten, die andere Sessions platzieren dürfen, mit Feldern und ID-Regeln) ·
Performance-Budget und Messungen · Tests · Bekannte Einschränkungen.
