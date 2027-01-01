# Snake Puzzle – Entwicklung

Rundweg-Puzzle für Tilt Five: Durch die Wände des Feldes schlängelt sich eine Schlange, eine geschlossene Linie, die
sich nie kreuzt oder berührt. Jede Zahl nennt, wie viele Wände ihres Feldes zur Schlange gehören. Reiße alle
anderen Wände aus.

Die Schlange füllt das Feld gut aus: höchstens 4 Felder berührt sie gar nicht (Nullen), davon grenzen höchstens je 2
aneinander; verdeckte Zahlen mitgezählt.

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
| auf der Grundmauer verharren, Abzug | Klick | Wand wieder einsetzen |
| 1 / 2 (halten wiederholt) | 1 / 2 | zurück / vor, beliebig weit |
| X | X | Lösung ein- und ausblenden |
| Menütaste (T5) oder B | Esc | Pause |
| Stick und A | Pfeiltasten und Enter | in Schildern auswählen |

Eingesetzt wird nur, wenn der Zeiger vor dem Abziehen 0,2 s auf der Grundmauer ruht. Beim Gedrückthalten bricht erst ein deutlicher Zug ab
(0,55 Wandmaße), weil der Abzug den Stab verreißt; Player.log nennt die gemessenen Wege („EINSETZEN").
Zisch-Hinweis: Steht 2 min Spielzeit lang ein Fehler auf dem Brett (Schlangenwand fehlt oder falsche Farbe),
zischt es, danach alle 30 s, bis alles stimmt (Klang „zischen" von voice-magic).

Bei den Kites wird ab „Groß“ ein Teil der leeren Zellen doch beschriftet (20 %, bei „Riesig“ 30 %). Stick nach
vorn färbt auch bei der Einzelschlange den Wandzug (eine Farbe, reine Merkhilfe).

Nach dem Ausreißen ist das Wiedereinsetzen 0,3 s lang gesperrt, damit ein nachzuckender Abzug keine Nachbarwand
zurückholt.

Zeigt man auf eine Wand und drückt den **Stick** in eine beliebige Richtung, leuchtet ihr ganzer Wandzug: alle
Wände, die über Ecken mit genau zwei Wänden mit ihr verbunden sind.

Im Hauptmenü erklärt **Anleitung** die Regeln und die Tasten.

Eine Zahl wird **rot**, wenn an ihrem Feld weniger Wände stehen, als sie verlangt.

Im Hauptmenü wählt man Feldform (Dreiecke, Vierecke, Cairo-Fünfecke, Sechsecke, Kagome, Kites oder Stupsquadrate; im Kagome tragen nur die Sechsecke Zahlen; ab „Groß“ wird die Hälfte der leeren doch beschriftet, bei „Riesig“
drei Viertel. Bei den Zwillingen bekommen auf „Riesig“ außerdem 30 % der Dreiecke, deren drei Sechsecke die
andere Farbe mit 0 angeben, eine Zahl in der verbleibenden Farbe), Größe, Musiklautstärke und Sprache (Deutsch oder Englisch, Vorgabe ist die Systemsprache); das Rätsel dahinter ist
schon das, was man spielt. Jedes Rätsel hat genau eine Lösung und lässt sich ohne Raten erschließen.

| Größe | Dreiecke | Vierecke | Fünfecke | Sechsecke |
|---|---|---|---|---|
| Klein | 15 | 16 | 24 | 16 |
| Mittel | 28 | 36 | 40 | 30 |
| Groß | 54 | 64 | 84 | 56 |
| Riesig | 91 | 100 | 144 | 90 |

## Zwillingsschlangen

Im Hauptmenü wählbar, nur auf Fünfecken, Kagome und Kites (dort treffen an manchen Ecken vier Wände zusammen, an denen sich die
Schlangen kreuzen). Zwei Ringe ohne gemeinsame Wand, die sich kreuzen; je Feld zwei Zahlen in den Farben der
Schlangen. **Stick nach vorn** färbt den gezeigten Wandzug: ungefärbt, blau, pink, ungefärbt (die gezeigte Wand
zählt). Gewonnen ist, wenn genau die Schlangenwände stehen und jede die richtige Farbe hat.
Erzeugung in `Sim/Twin.cs`, Löser in `Sim/TwinSolver.cs`; `tools\test.ps1 4` prüft nur die Zwillinge.

## Zwei Spieler

Eine zweite Brille samt Stab kann jederzeit dazukommen. Beide arbeiten am selben Brett, mit gemeinsamem Zurück und
Vor. Den eigenen Zeiger (Strahl, Zielpunkt, Wandbalken, Wandzug) sieht man kräftig, den fremden fast durchsichtig
(`View/Seats.cs`). Menü und Pult sind zur Seite von Spieler 1 gedreht.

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
unity/Assets/Resources/Sprachen/   alle Anzeigetexte (de.txt, en.txt); keine im Code
```

Neue Feldform (etwa Kites): in `Sim/Grid.cs` einen Erbauer ergänzen, der die Felder als Vielecke
liefert, und in beiden Sprachdateien einen Namen (`form.N`). Erzeugung, Löser und Darstellung arbeiten auf jedem solchen Netz.

## Entwicklung (PowerShell, im Projektordner)

| Befehl | Zweck |
|---|---|
| `tools\test.ps1` | Tests der Rätsellogik, ohne Unity |
| `tools\build.ps1 -Test` | Bau nach `tests\build\` und Selbsttest mit Bildern (`tests\out\selftest\`) |
| `tools\build.ps1 -Version x.y.z -Test` | Release nach `release-x.y.z\`, ältere werden entfernt |

Testläufe sind stumm und belegen keine Brillen. Jedes Release bekommt das Tag `vx.y.z`. Veröffentlicht wird auf github.com/gthts/snake-puzzle mit
`tools\veroeffentlichen.ps1` (nach Bau, Commit und Tag): Installer und Portable-ZIP, Download-Links der Startseite
werden nachgezogen. Commits nur mit der Platzhalter-Adresse aus der lokalen git-Konfiguration; SDK-Dateien nie
einchecken. Die Werkzeuge (`gh`, Inno Setup) liegen in `D:\Devel\werkzeuge`.
