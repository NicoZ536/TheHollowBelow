# Gegner-KI, Wahrnehmung, Spannung (`gameplay-ai`)

> Owner: `gameplay-ai` · Code: `Assets/_Project/AI/` · Kanon: STORY_BIBLE §5, ADR-020/025/029 · Tests: `AI/Tests/Domain`

## 1. Zweck
Glaubwürdige, unberechenbare Gegner ohne Teleport und ohne „Hellsehen": Wahrnehmung über Gehör, Sicht, Licht, Türen und
Spuren; neun nachvollziehbare Zustände; drei Kreaturen mit eigener Logik; ein AI-Director für Time-Slicing und Druck;
das Spannungsmodell (einziger Taktgeber, ADR-029) und visuelle Welt-Horrorereignisse.

## 2. Architektur
| Assembly | Inhalt |
|---|---|
| `HollowBelow.AI.Domain` (engine-frei) | Sinne, Aufmerksamkeit, Brain + Zustände, Suchplaner, Kreaturen, Director, Story-Reaktionen, Pacing, Horror-Event-Director |
| `HollowBelow.AI` (Runtime) | `AIInstaller`/`AISystem` (ein Tickable), `UnityPerceptionWorld`, `NavMeshNavigationAgent`, `EnemyController`, Assets, Horror-Executors |

Datenfluss pro Frame: `AISystem.Tick` → Spieler-Signatur + Spur → `AIDirector.Tick` (Uhr, ≤ 2 Wahrnehmungen/Frame,
alle Brains, Threat) → Pacing + Horror-Events → `NearestEnemyChanged` (4 Hz). Contract-Eingänge: `NoiseEvent` (an alle
Gegner), `StoryTriggerActivated`/`StoryBeatReached`/`StoryFlagChanged(true)` (Story-Reaktionen, gescriptete Events).

### 2.1 Wahrnehmung
- **Hören** (`HearingSense`): effektiver Radius = Geräuschradius × Kreatur-Empfindlichkeit × Kategorie-Faktor × Schwierigkeit;
  Okklusion (Raycasts gegen WorldStatic/Dynamic, 0,4 je Hindernis) verlängert die Distanz (×(1+2,5·Okklusion)). Schwache
  Geräusche werden ungenau verortet (bis 4 m) – Gegner suchen die Gegend, nicht den Punkt.
- **Sehen** (`SightSense`): Kegel (Kreatur-FOV) + Peripherie (×0,35), Reichweite zwischen Dunkelsicht und voller Sicht je nach
  Beleuchtung am Spieler (Lichtproben + `AILightSource`; eigene Taschenlampe = beleuchtet), Haltung (hocken ×0,65),
  Bewegung (still ×0,7, Sprint ×1,3), Linecast. Nahbereich = sofort erkannt.
- **Licht** (`LightSense`): Taschenlampenkegel auf die Kreatur verrät die Position des Spielers grob.
- **Türen** (`DoorMemory`): Eine gesehene Tür, die sich ohne Gegnerzutun verändert hat, ist ein Hinweis → Untersuchen.
- **Spuren** (`PlayerTrail`): 1 Punkt/m; Hunter folgt frischen Spuren (40 s, bei Blutung doppelt so lange).
- **Berührung**: Kontakt verrät den Spieler.
- **Aufmerksamkeit** (`AwarenessModel`): Verdacht 0..1, Schwellen 0,2 (Untersuchen) / 0,55 (Suchen) / 1 (Jagd); Sicht
  akkumuliert, Geräusche sind Impulse (gedeckelt bei 0,85, außer Listener), Abbau nach 3–8 s ohne Reize.

### 2.2 Zustände (`EnemyStateId` = `Contracts.Perception.EnemyBehaviourState` 0–8, + `Listen` = 9)
| Zustand | Verhalten |
|---|---|
| Idle | steht, Gesten, geht in Patrouille über |
| Patrol | Route mit zufälliger Reihenfolge, Verweilen + Umschauen, kleine Positionsvariation, gelegentliche Umwege |
| Investigate | geht zur (ungenauen) Reizquelle, schaut sich um, neue stärkere Reize lenken um |
| Search | Suchplan: bezeugtes Versteck → letzte Position → frische Spur → Verstecke (Schwierigkeits-Chance) → offene Türen → zufällige erreichbare Punkte in Bewegungsrichtung; gibt nach Suchdauer auf |
| Stalk | folgt außerhalb des Blickfelds in einem Abstandsband |
| Chase | kurze Vorhersage der Spielerposition, danach letzte bekannte Position + Bewegungsrichtung; Story-Verfolgung mit Rubber-Band (fern ×1,25, nah ×0,88) |
| Attack | Ausholen → Trefferprüfung (Reichweite, Sicht, nicht versteckt außer „herausziehen") → Erholung; Ausweichen möglich |
| Retreat | zieht sich zum Lager/fernsten Routenpunkt zurück, ruht |
| Disabled | Story/Umgebung (Betäubung) |

Organisch: langsame Tempovariation (Perlin), Umschauen beim Verweilen, Suchpunkte statt exakter Ziele, Türen öffnen/brechen
mit Zeitaufwand. **Kein Teleport:** `INavigationAgent` hat keine Warp-Funktion; Tests prüfen, dass kein Schritt die
Geschwindigkeit überschreitet.

### 2.3 Kreaturen (eigene Behaviour-Klassen, nicht nur Werte)
| | THE LISTENER (`enemy.listener`) | THE WATCHER (`enemy.watcher`) | THE HUNTER (`enemy.hunter`) |
|---|---|---|---|
| Sinne | blind, Gehör ×1,8 (Atmen ×2,5) | Sicht 26 m, Dunkelsicht 14 m, Gehör ×0,6 | Sicht 22 m, Gehör ×1,2 |
| Besonderheit | hält beim Lauschen den Atem an (verstummt, `Listen`), schleicht zur Quelle, stürzt sich auf laute nahe Geräusche; greift nur, was es hört/berührt; Jagd endet, wenn es nichts mehr hört | bewegt sich nur unbeobachtet (Statue unter Blick), kennt die Spielerposition, sobald sie angesehen wird oder Kopplung ≥ 0,75; beobachtet aus der Dunkelheit, nähert sich von hinten, greift nur von hinten an, zieht sich nach Angriff oder 5 s Taschenlampe zurück; Blick verursacht Stress | laut (Schlüssel, Schlagstock, Funk Kanal 2), prüft Türen auf Runden, bricht Barrikaden, folgt Spuren, prüft Verstecke, pirscht manchmal vor der Jagd, zieht sich nach erfolgloser Suche evtl. zurück |
| Tempo | Patrouille 0,8, Jagd 4,6 m/s | Pirschen 5 m/s (nur ungesehen) | Patrouille 1,5, Jagd 4,4 m/s (+12 % Schübe) |
| Angriff | Greifen 45 (Biss) | Umklammern 55 (stumpf, Gehirnerschütterung) | 2 Schläge à 22 (Schnitt, Blutung), zieht aus Verstecken |

Archetypen: `EnemyArchetypeAsset` (`Hollow Below/AI/Enemy Archetype`) mit `CreatureProfile` (Kontextmenü „Reset to defaults").

### 2.4 AI-Director (ADR-025)
Max. 4 aktive Gegner, ≤ 2 Wahrnehmungs-Updates/Frame (älteste zuerst), `ThreatLevelChanged` (Anstieg sofort, Abfall nach
2,5 s), `NearestEnemyChanged` (≤ 4 Hz, 1-m-Buckets, Sichtlinie). Druck: In BuildUp schickt er untätige, ferne Kreaturen
(> 28 m, 50 s) zu einem vagen Punkt 8–18 m um den Spieler (nie exakt, nie Teleport); in Relief zieht er nahe Kreaturen ab.

### 2.5 Gegner-Spawns aus Welt-Markern (G-12)
`EnemySpawnService` (Runtime) reagiert auf `ZoneStateChanged`: bei `Active` liest er die Marker der Zone über
`Contracts.World.IEnemySpawnMarkers` (Patrouillenrouten ebenso), der Domain-`EnemySpawnPlanner` wählt aus – höchstens 4 aktive
Gegner inklusive direkt platzierter, jeder Marker einmal pro geladener Zone, nicht näher als 12 m am Spieler und nicht in
seinem Blickfeld (kein Auftauchen vor den Augen), erst je eine Art, dann nach Nähe – und die Instanzen entstehen aus
`EnemyPrefabCatalogAsset` (Archetyp → Prefab, am `AIContentLoader`). Konfiguration (ID, Route) vor `Awake` über einen
inaktiven Staging-Parent. Bei `Unloading`/`Unloaded` werden die Gegner der Zone entfernt. Gegnerpositionen werden nicht
gespeichert; nach dem Laden entstehen sie neu an ihren Markern.

### 2.6 Story-Reaktionen
`EnemyStoryReactionsAsset`: Story-ID (Trigger/Beat/Flag) → Gegner (oder alle) → Enable/Disable/Retreat/StartChase/
EndChase/Investigate(Position).

### 2.7 Spannungsmodell (ADR-029, einziger Taktgeber)
`PacingModel`: Calm (60–150 s) → BuildUp (45–120 s) → Peak (≥ 8 s, endet 6 s nach Bedrohungsende, max. 45 s) → Relief
(40–90 s, geschützt) → Calm. Echte Jagd erzwingt Peak. Publiziert `TensionPhaseChanged` (Intensität Calm 0,1 / BuildUp 0,35 /
Peak 1 / Relief 0,5). story-audio plant Phantom-/Mehrdeutigkeits-Audio innerhalb dieses Budgets.

### 2.8 Welt-Horrorereignisse (visuell; Audio-Phantome gehören story-audio)
`HorrorEventDirector` mit `HorrorEventCatalogAsset`: keine zufälligen Ereignisse in Calm/Relief, in Sicherheitsräumen
(`SafeRoomVolume`), während Suche/Jagd oder Cutscenes; in BuildUp kleine Ereignisse im Abstand 30–60 s (wahrscheinlicher je
weiter der Aufbau), ein großes Ereignis liefert den Peak, höchstens ein großes pro 10 min (GDD §2.3), Abwechslung über
Malus für kürzlich genutzte Arten, Einmal-Ereignisse gespeichert. Gescriptete Ereignisse feuern exakt auf Story-IDs
(Warteschlange bis zu 30 s, bis inszenierbar).

| Art | Executor | Regel |
|---|---|---|
| CorridorFigure, ShadowBehindGlass, CreatureGlimpse | `ApparitionExecutor` + `HorrorAnchor` | Darsteller erscheint nur außer Sicht, an einem Ort, auf den der Spieler gleich blickt; verschwindet erst, wenn niemand hinsieht |
| DoorChange | `DoorChangeExecutor` | eine vom Spieler geöffnete Tür 6–25 m entfernt, außer Sicht, wird geschlossen/geöffnet |
| EnvironmentChange | `EnvironmentVariant` | Variante A→B nur unbeobachtet |
| LightFlicker, PowerOutage | `PowerEventExecutor` | Netz (`PowerGridId`) kurz/für Dauer aus über `IPowerGridService` |
| ChaseSequence | `ChaseExecutor` | startet Story-Verfolgung des Gegners `EnemyId` |

## 3. Geräusch-Kalibrierung (Radius in m auf Beton, vor Kreatur-Faktoren)
| Quelle | Radius |
|---|---|
| Hocken+Schleichen / Hocken / Schleichen | 0,6 / 1,2 / 1,5 |
| Gehen / Sprinten | 7 / 16 |
| Sprung (Absprung) / Landung | 3 / 2,4 × Aufprallgeschwindigkeit (3–20) |
| Atmen erschöpft / im Versteck bei Stress / Keuchen nach Luftanhalten | 4 / bis 2,5 / 6 |
| Tür leise / normal / Rütteln / Aufbrechen | 1,5 / 5 / 4 / 11 |
| Versteck betreten leise / normal | 1,2 / 3 |
| Keypad-Taste / Fehlercode / Alarm | 3 / 6 / 12 |
| Sicherungskasten Funken / Generator-Überlast | 10 / 18 |
| Kurzschließen Kartenleser | 7 |
| Untergrund-Faktoren | Teppich 0,55, Schnee 0,6, Erde 0,7, Beton 1, Fliesen/Holz 1,1, Salz 1,2, Metall 1,3, Kies 1,35, Wasser 1,4, Gitter 1,5, Glasscherben 1,8 |

## 4. Öffentliche Assets
| Komponente | Felder | Hinweise |
|---|---|---|
| `EnemyController` (+ `NavMeshAgent`, Collider Layer Enemy) | `_enemyId` (`EnemyIds`), `_archetype`, `_route`, `_home`, `_animator`, `_cuePrefix` | Animator-Parameter (optional): `Speed`, `State`, `Agitation`, `AttackPhase`, Trigger `Attack`, `Gesture_<id>` (listen, freeze, unfreeze, look_around, check_hiding, drag_out, bash, open_door, check_door, detect, rest, disabled, recover) |
| `PatrolRouteComponent` | Kinder = Wegpunkte, `_randomOrder` | für direkt platzierte Gegner; Marker-Spawns nutzen Routen aus `IEnemySpawnMarkers` |
| `EnemyPrefabCatalogAsset` | Einträge Archetyp-ID → Prefab mit `EnemyController` | am `AIContentLoader` zuweisen |
| `AILightSource` (auf Light) | `_lightLevel` | für Lampen, deren Zustand sich ändert |
| `HorrorAnchor` | `_kind`, `_tag`, `_actor` (deaktiviertes Kind mit Animator-Trigger `Play`), `_revealPoint`, Distanzen | |
| `EnvironmentVariant` | `_variantA`, `_variantB`, `_tag` | |
| `SafeRoomVolume` (Trigger) | – | Quiet Rooms |

Kreatur-Cues: `<_cuePrefix>_<vocal>` – Listener: `click`, `breath_hold`, `shriek`, `grab`; Watcher: `creak`, `whisper`,
`embrace`; Hunter: `keys`, `radio_ch2`, `alert`, `snarl`, `strike_combo`; alle: `curious`, `search`, `give_up`, `retreat`.
Atem/Stimme nach Zustand treibt story-audio über `EnemyStateChanged` (ADR-029).

## 5. Performance
≤ 2 Wahrnehmungen/Frame (je ≤ 1 Sicht-Linecast + Türsicht-Linecasts + Geräusch-Okklusion pro gehörtem Ereignis),
NavMesh-Repath nur bei Zieländerung > 0,2 m, Suchplanung nur bei Zustandseintritt. Budget ≤ 2,0 ms für 4 Gegner –
**Messung auf dem MacBook Neo steht aus** (Messplan: QA-Benchmark mit 4 Gegnern im Zustand Search/Chase, Profiler-Marker
`AISystem.Tick`).

## 6. Tests
Domain-Szenarien auf kinematischer Simulation (`AISimulation.cs`): Patrouille ohne Teleport, Sichtung/Jagd/Angriff,
Dunkelheit/Hocken, Sichtkegel, Geräusch-Untersuchung, Wand-Dämpfung, Sicht verlieren → Suche → Aufgabe, Spurverfolgung,
bezeugtes Versteck → Herausziehen, ungesehenes Versteck sicher, Tür-Gedächtnis, Barrikade brechen, Story-Verfolgung,
Disabled, eigene Geräusche ignorieren; Listener (blind, Lauschen, kein Angriff auf Stille, Jagd endet), Watcher (Statue,
Annäherung, Angriff von hinten, Licht-Rückzug, Kopplung), Hunter (Pirschen variiert); Spawn-Planer (Budget, Zone,
Abstand/Sicht, Vielfalt, Entladen) und Marker-Umwandlung mit `FakeEnemySpawnMarkers` (Contract-Harness); Director (Time-Slicing, Limit,
Threat-Verzögerung, vager Hinweis, Rückzug in Relief), Story-Reaktionen, Pacing-Zyklus, Horror-Abstände/Phasen/Flags/Zonen/
Einmal-Ereignisse.

## 7. Bekannte Einschränkungen
- Keine Kreatur-Modelle/Animationen (Art-Pipeline); Presentation setzt nur Animator-Parameter, die existieren.
- `UnityPerceptionWorld.GetAmbientLight` nutzt Lichtproben (müssen gebacken sein) + `AILightSource`; ohne beides gilt die
  Szene als dunkel.
- Watcher-Kopplungsblicke „Gekoppelter" (STORY_BIBLE) sind über `ReportExternalAttention` vorbereitet, aber noch ohne Quelle.
- Unity-Laufzeitverhalten (NavMesh, Animator, Raycasts) ist nicht in Unity verifiziert; Logik ist in .NET getestet.
