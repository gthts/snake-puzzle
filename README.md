# Snake Puzzle

Rundweg-Puzzle für Tilt Five: Durch die Wände des Feldes schlängelt sich eine Schlange, eine geschlossene Linie, die
sich nie kreuzt oder berührt. Jede Zahl nennt, wie viele Wände ihres Feldes zur Schlange gehören. Reiße alle
anderen Wände aus.

## Starten

`release-<x.y.z>\SnakePuzzle.exe`

| Schalter | Wirkung |
|---|---|
| `-stumm` | kein Ton |
| `-ohnebrille` | Tilt Five nicht ansprechen (Maus und Tastatur) |

## Bedienung

| Tilt-Five-Stab | Maus / Tastatur | Wirkung |
|---|---|---|
| zeigen, Abzug halten, ziehen, loslassen | linke Taste ziehen | Wand ausreißen |
| Abzug auf den Schemen einer Wand | Klick | Wand wieder einsetzen |
| 1 / 2 (halten wiederholt) | 1 / 2 | zurück / vor, beliebig weit |
| X | X | Lösung ein- und ausblenden |
| Menütaste (T5) oder B | Esc | Pause |
| Stick und A | Pfeiltasten und Enter | in Schildern auswählen |

Eine Zahl wird **rot**, wenn an ihrem Feld weniger Wände stehen, als sie verlangt.

Im Hauptmenü wählt man Feldform (Waben oder Cairo-Fünfecke), Größe und Musiklautstärke; das Rätsel dahinter ist
schon das, was man spielt. Jedes Rätsel hat genau eine Lösung und lässt sich ohne Raten erschließen.

| Größe | Waben | Fünfecke |
|---|---|---|
| Klein | 16 | 24 |
| Mittel | 30 | 40 |
| Groß | 56 | 84 |
| Riesig | 90 | 144 |

## Aufbau

Unity 6000.7.1f1, Tilt-Five-SDK 1.4.x. Alle Grafik entsteht im Code.

```
unity/Assets/SnakePuzzle/
  Sim/       Feldnetze, Erzeugung, Löser, Spielstand (ohne Unity)
  View/      Brett, Themen, Deko, Schlange, Schilder
  Play/      Ablauf, Zeiger, Selbsttest
  Platform/  Stab und Brillen      (aus KnuffiSports)
  Audio/     Klänge am PC und je Brille
unity/Assets/Resources/Klang/      Musik und Geräusche (von voice-magic)
```

Neue Feldform (Dreiecke, Vierecke, Kites): in `Sim/Grid.cs` einen Erbauer ergänzen, der die Felder als Vielecke
liefert, und in `Play/Screens.cs` einen Namen. Erzeugung, Löser und Darstellung arbeiten auf jedem solchen Netz.

## Entwicklung (PowerShell, im Projektordner)

| Befehl | Zweck |
|---|---|
| `tools\test.ps1` | Tests der Rätsellogik, ohne Unity |
| `tools\build.ps1 -Test` | Bau nach `tests\build\` und Selbsttest mit Bildern (`tests\out\selftest\`) |
| `tools\build.ps1 -Version x.y.z -Test` | Release nach `release-x.y.z\`, ältere werden entfernt |

Testläufe sind stumm und belegen keine Brillen. git nur lokal; jedes Release bekommt das Tag `vx.y.z`.
