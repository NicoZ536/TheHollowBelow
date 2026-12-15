# Automatisierter Testplan – THE HOLLOW BELOW

Owner: Session 6 (QA & Integration). Stand: 2026-12-15, Integrationszyklus 1.

Ebenen: **H** = .NET-Harness (engine-unabhängiges C#, läuft ohne Unity in CI), **E** = Unity EditMode, **P** = Unity PlayMode, **G** = Gerätetest (manuell/halbautomatisch auf echter Hardware).
Status: ✅ implementiert und grün · 🟡 implementiert, nicht ausführbar (Unity fehlt) · ⛔ blockiert (System noch nicht geliefert) · ❌ rot.

QA schreibt die Akzeptanz- und Fehlerfalltests unabhängig von den Feature-Sessions (Black-Box gegen die Contracts). Die Feature-Sessions liefern zusätzlich eigene Unit-Tests.

## 1. Player Controller (Owner: Gameplay)
| # | Fall | Ebene | Status |
|---|---|---|---|
| PC-1 | Bewegung respektiert Geh-/Schleich-/Sprintgeschwindigkeit, framerate-unabhängig (30 vs. 60 FPS gleiche Strecke) | H/P | ⛔ |
| PC-2 | Kein Durchdringen von Wänden bei 30 FPS und Frame-Spitze 100 ms | P | ⛔ |
| PC-3 | Eingaben während Pause/Cutscene/Ladephase werden ignoriert | H | ⛔ |
| PC-4 | Ausdauer: leer → kein Sprint, Regeneration nach Verzögerung | H | ⛔ |
| PC-5 | Tod/Respawn setzt Zustand konsistent zurück | H/P | ⛔ |

## 2. Interaktionssystem (Owner: Gameplay)
| # | Fall | Ebene | Status |
|---|---|---|---|
| IN-1 | Interaktion nur in Reichweite und Blickrichtung | H | ⛔ |
| IN-2 | **Tür ohne gültigen Schlüssel**: bleibt zu, Feedback-Event, kein Item-Verbrauch, kein Fehler im Log | H | ⛔ |
| IN-3 | Tür mit falschem Schlüssel-ID / Schlüssel aus anderem Level | H | ⛔ |
| IN-4 | Doppelte Interaktion im selben Frame löst nur einmal aus | H | ⛔ |
| IN-5 | Interaktionsziel wird während der Interaktion zerstört/entladen | P | ⛔ |

## 3. Inventar (Owner: Gameplay)
| # | Fall | Ebene | Status |
|---|---|---|---|
| INV-1 | Hinzufügen/Entfernen/Stapeln, Kapazitätsgrenze | H | ⛔ |
| INV-2 | Unbekannte Item-ID wird abgelehnt (kein Absturz) | H | ⛔ |
| INV-3 | Entfernen von nicht vorhandenem Item | H | ⛔ |
| INV-4 | Round-Trip über Speicherstand verlustfrei | H | ⛔ |

## 4. Speicherstände (Owner: Lead Architecture / Core)
| # | Fall | Ebene | Status |
|---|---|---|---|
| SV-1 | Speichern → Laden ergibt identischen Zustand (alle Systeme) | H | ⛔ (Core nicht gepusht) |
| SV-2 | **Beschädigter Speicherstand** (abgeschnitten, ungültiges JSON, falsche Prüfsumme): Laden schlägt kontrolliert fehl, Backup wird genutzt, kein Absturz, Spieler erhält Meldung | H | ⛔ |
| SV-3 | Speicherstand einer älteren Version → Migration oder klare Ablehnung | H | ⛔ |
| SV-4 | Abbruch während des Schreibens (atomares Schreiben: alter Stand bleibt gültig) | H | ⛔ |
| SV-5 | Speicherplatz voll / Schreibrechte fehlen | H | ⛔ |
| SV-6 | Speichern während Levelwechsel oder laufendem Event wird verhindert oder korrekt behandelt | H/P | ⛔ |

## 5. Gegner-KI (Owner: Gameplay & Enemy AI)
| # | Fall | Ebene | Status |
|---|---|---|---|
| AI-1 | Zustandswechsel Patrouille → Verdacht → Jagd → Suche → Patrouille | H | ⛔ |
| AI-2 | **Gegner verliert sein Ziel** (Sichtlinie weg, Spieler versteckt): wechselt nach Timeout in Suche zur letzten bekannten Position, dann zurück zur Patrouille; kein Festhängen | H | ⛔ |
| AI-3 | Ziel wird zerstört/entladen (Levelwechsel) → keine NullReference, KI geht in Idle | H/P | ⛔ |
| AI-4 | Unerreichbares Ziel (kein NavMesh-Pfad) → Ausweichverhalten, kein Dauer-Neuberechnen pro Frame | P | ⛔ |
| AI-5 | Wahrnehmung: Geräuschpegel und Licht (Taschenlampe) beeinflussen Entdeckung deterministisch | H | ⛔ |
| AI-6 | KI-Kosten: N Gegner aktiv → CPU-Zeit unter Budget (Szene C) | G | ⛔ |

## 6. Eventsystem (Owner: Core / Story)
| # | Fall | Ebene | Status |
|---|---|---|---|
| EV-1 | Abonnieren/Abmelden, Reihenfolge, keine Allokation pro Publish | H | ⛔ |
| EV-2 | Handler wirft Exception → andere Handler laufen weiter, Fehler wird geloggt | H | ⛔ |
| EV-3 | Abmelden während Publish | H | ⛔ |
| EV-4 | Story-Event wird nur einmal ausgelöst (Persistenz über Speichern/Laden) | H | ⛔ |
| EV-5 | **Levelwechsel während eines laufenden Events**: Event wird sauber abgebrochen oder fortgesetzt, keine verwaisten Handler, keine Doppel-Auslösung nach Rückkehr | H/P | ⛔ |

## 7. Audio-Trigger (Owner: Story & Audio)
| # | Fall | Ebene | Status |
|---|---|---|---|
| AU-1 | Trigger löst genau einmal bzw. gemäß Wiederholregel aus | H | ⛔ |
| AU-2 | Fehlender Audio-Clip / fehlende Referenz → Warnung, kein Absturz | H/E | ⛔ |
| AU-3 | Maximale gleichzeitige Stimmen, Priorisierung | H | ⛔ |
| AU-4 | Dynamische Musik reagiert auf KI-Zustand (Jagd) innerhalb definierter Zeit | H | ⛔ |

## 8. Grafikprofile (Owner: Graphics Engine)
| # | Fall | Ebene | Status |
|---|---|---|---|
| GP-1 | Alle eingebauten Profile gültig (Validator) | H | ✅ (Rendering-eigene Tests, 56 grün) |
| GP-2 | **Grafikoptionen werden geändert**: Werte validiert/geklemmt, sofort wirksam, ohne Neustart, persistiert, beim nächsten Start wiederhergestellt | H/P | 🟡 Validierung getestet; Anwendung/Persistenz ⛔ |
| GP-3 | Wechsel des Profils während laufender Szene ohne Hänger > 100 ms | G | ⛔ |
| GP-4 | Jede Unity-Quality-Stufe hat eine Render-Pipeline | E | 🟡 (`ProjectIntegrityTests`) |

## 9. Benchmark-System (Owner: Graphics Engine; Akzeptanz: QA)
| # | Fall | Ebene | Status |
|---|---|---|---|
| BM-1 | MacBook Neo erkannt, passiv gekühlt; iPhone mit gleichem Chip nicht als Neo | H | ✅ |
| BM-2 | Exakt 30 FPS ohne Reserve gilt **nicht** als bestanden | H | ✅ |
| BM-3 | 40 FPS auf Neo besteht mit Reserve | H | ✅ |
| BM-4 | Nichts besteht → ehrliche Empfehlung (Low Confidence, „No profile met …“) | H | ✅ |
| BM-5 | Kein Text verspricht garantierte Bildrate; Thermik-Hinweis immer vorhanden | H | ✅ |
| BM-6 | Validierung ohne Daten besteht nie; keine Läufe → kein Bestehen | H | ✅ |
| BM-7 | Nur kalte Läufe werden markiert | H | ✅ |
| BM-8 | PC-Fallback-Reihenfolge | H | ✅ |
| BM-9 | QA-Messung und Benchmark nutzen identische 1 %-Low/Perzentil-Definition | H | ✅ |
| BM-10 | Validierung scheitert → weitere Reduktion + erneute Validierung | H | ⛔ (Ablauf fehlt) |
| BM-11 | Unterste Stufe hält 30 FPS nicht → Zustand „Ziel unerreichbar“ wird gemeldet | H | ⛔ (API fehlt) |
| BM-12 | Ergebnis wird gespeichert; manuelle Änderung überschreibt Empfehlung und bleibt erhalten | H/P | ⛔ |
| BM-13 | Gegenmessung auf Neo: Prognose vs. 10-min-Soak | G | ⛔ |

## 10. Levelwechsel und Scene Loading (Owner: Lead Architecture / World)
| # | Fall | Ebene | Status |
|---|---|---|---|
| LV-1 | Alle Build-Szenen existieren, keine fehlenden Skripte | E | 🟡 (`ProjectIntegrityTests`) |
| LV-2 | Levelwechsel lädt Ziel, entlädt Quelle, Speicher kehrt auf Basisniveau zurück (Leck-Test über 10 Wechsel) | P/G | 🟡 Soak-Runner misst es; Szenen ⛔ |
| LV-3 | Nicht existierende Szene → kontrollierter Fehler, Spiel bleibt bedienbar | H/P | ✅ für den QA-Soak-Runner (`FailedLoadAbortsWithErrorMarker`); Spiel-Loader ⛔ |
| LV-4 | Lade-Timeout | H | ✅ Soak-Runner; Spiel-Loader ⛔ |
| LV-5 | Doppelter Ladeaufruf während laufender Ladung | H | ✅ Soak-Runner (`UnexpectedCompletion…`); Spiel-Loader ⛔ |
| LV-6 | Levelwechsel während Event (siehe EV-5) und während Speichern (SV-6) | H/P | ⛔ |

## 11. QA-Infrastruktur selbst
| # | Fall | Ebene | Status |
|---|---|---|---|
| QA-1 | Perf-Analyzer: Kennzahlen, Einbrüche, Hänger, Ladephasen, Speicherleck, Thermik, Stufenregel (kurzer Lauf ≠ Langzeittest), abgebrochener Soak, CLI-Exit-Codes | Python | ✅ 31 Tests |
| QA-2 | Integrations-Check: .meta, GUIDs, asmdef-Zyklen/Schichten, doppelte Typen/Systeme, LFS, Build-Szenen, Merge-Marker | Python | ✅ 19 Tests |
| QA-3 | C#-Frame-Statistik, Log-Writer (Kultur-unabhängig), Soak-Zustandsmaschine inkl. Fehlerfälle | H | ✅ 29 Tests |
| QA-4 | C#-Log → Python-Analyzer Gegenprobe | H + Python | ✅ (CI-Schritt) |
| QA-5 | PerfRecorder schreibt pro Frame eine Zeile inkl. Speicher und Error-Markern | P | 🟡 |
| QA-6 | Projekt-Integrität (Build-Szenen, fehlende Skripte, Render-Pipeline, Frame Timing Stats) | E | 🟡 |
