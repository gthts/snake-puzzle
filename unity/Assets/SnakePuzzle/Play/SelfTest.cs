using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using SnakePuzzle.Platform;
using SnakePuzzle.Sim;
using Grid = SnakePuzzle.Sim.Grid;
using SnakePuzzle.View;
using UnityEngine;

namespace SnakePuzzle.Play
{
    /// <summary>
    /// Automatischer Durchlauf mit Bildern (stumm, ohne Brille). Ein gedachter Stab rupft Wände über denselben Weg
    /// wie ein echter. Schreibt selftest.txt und beendet das Programm.
    /// </summary>
    public sealed class SelfTest : MonoBehaviour
    {
        public GameApp App;
        private string _folder;
        private readonly List<string> _log = new List<string>();
        private readonly List<string> _errors = new List<string>();

        private void Start()
        {
            var args = Environment.GetCommandLineArgs();
            _folder = args[Array.IndexOf(args, "-selftest") + 1];
            Directory.CreateDirectory(_folder);
            Application.logMessageReceived += (text, stack, type) =>
            {
                if (type == LogType.Exception || type == LogType.Error) _errors.Add(text + " " + stack);
            };
            StartCoroutine(Run());
        }

        private IEnumerator Shot(string name)
        {
            yield return new WaitForEndOfFrame();
            var texture = ScreenCapture.CaptureScreenshotAsTexture();
            File.WriteAllBytes(Path.Combine(_folder, name + ".png"), texture.EncodeToPNG());
            Destroy(texture);
        }

        private void Check(bool ok, string name) => _log.Add((ok ? "ok    " : "FEHLER ") + name);

        private Pointer Hand => App.Pointers[3];

        private void Aim(Vector3 point)
        {
            Hand.Active = true;
            var from = new Vector3(point.x, 6f, point.z - 4f);
            Hand.Ray = new Ray(from, (point - from).normalized);
            Hand.Grip = from;
        }

        private void Press(float trigger, Buttons held = Buttons.None) => Hand.Feed(trigger, held, Vector2.zero);

        private Vector3 Middle(int edge)
        {
            var e = App.View.Board.Puzzle.Grid.Edges[edge];
            var p = (App.View.Root.TransformPoint(App.View.Local(e.A)) + App.View.Root.TransformPoint(App.View.Local(e.B))) / 2;
            p.y = BoardView.AimHeight;
            return p;
        }

        /// <summary>Zeigen, drücken, um <paramref name="pull"/> ziehen, loslassen.</summary>
        private IEnumerator Pluck(int edge, float pull, string shot = null, float rest = 0)
        {
            var at = Middle(edge);
            Aim(at); Press(0); yield return null;
            if (rest > 0) yield return new WaitForSeconds(rest);
            Press(1); yield return null;
            Aim(at + new Vector3(pull, 0, pull * 0.3f)); Press(1); yield return null;
            if (shot != null) { yield return null; yield return Shot(shot); }
            Press(0); yield return null;
            yield return null;
        }

        /// <summary>Zwei gedachte Stäbe zugleich am selben Brett; der zweite kommt erst während des Spiels dazu.</summary>
        private IEnumerator TwoPlayers()
        {
            App.FakeWands = true;
            App.StartGame();
            yield return new WaitForSeconds(1f);
            var board = App.View.Board;
            var spare = Enumerable.Range(0, board.Removed.Length).Where(e => !board.Puzzle.Solution[e]).ToList();
            int[] target = { spare[0], spare[spare.Count - 1] };
            var from = App.Screen.transform.position;
            void Hold(int player, float trigger, float pull)
            {
                var hand = App.Pointers[player];
                var at = Middle(target[player]) + new Vector3(pull, 0, pull * 0.3f);
                var origin = from + Vector3.right * (player == 0 ? -4f : 4f);
                hand.Active = true;
                hand.Ray = new Ray(origin, (at - origin).normalized);
                hand.Grip = origin;
                hand.Feed(trigger, Buttons.None, Vector2.zero);
            }
            Hold(0, 0, 0); yield return null;
            Check(!App.Pointers[1].Active, "anfangs nur ein Stab");
            Hold(0, 1, 0); yield return null;
            // der zweite Spieler steigt ein, während der erste schon zieht
            Hold(0, 1, 0); Hold(1, 0, 0); yield return null;
            Hold(0, 1, 0); Hold(1, 1, 0); yield return null;
            Hold(0, 1, 1.6f); Hold(1, 1, 1.6f); yield return null; yield return null;
            int normal = App.Screen.cullingMask;
            for (int player = 0; player < 2; player++)
            {
                App.Screen.cullingMask = Seats.Mask(player);
                yield return Shot($"20-sicht-spieler{player + 1}");
                Hold(0, 1, 1.6f); Hold(1, 1, 1.6f);
            }
            App.Screen.cullingMask = normal;
            Hold(0, 0, 1.6f); Hold(1, 0, 1.6f); yield return null; yield return null;
            Check(board.Removed[target[0]] && board.Removed[target[1]], "beide reißen gleichzeitig je eine Wand aus");
            bool Sees(int player, int layer) => (Seats.Mask(player) & (1 << layer)) != 0;
            Check(Enumerable.Range(0, 2).All(p => Sees(p, Seats.Own(p)) && !Sees(p, Seats.Pale(p)) && Sees(p, Seats.Pale(1 - p)) && !Sees(p, Seats.Own(1 - p)) && Sees(p, 0)),
                "eigener Zeiger kräftig, der andere nur blass");
            for (int i = 0; i < 2; i++) { App.Pointers[i].Active = false; App.Pointers[i].Feed(0, Buttons.None, Vector2.zero); }
            yield return null;
            App.FakeWands = false;
            App.ToMenu();
            yield return new WaitForSeconds(0.5f);
        }

        private IEnumerator Forward(int edge)
        {
            Aim(Middle(edge));
            Hand.Feed(0, Buttons.None, new Vector2(0, 1)); yield return null;
            Press(0); yield return null;
        }

        private IEnumerator Tap(Buttons key)
        {
            Press(0, key); yield return null;
            Press(0); yield return null;
        }

        private IEnumerator Click(string label)
        {
            var panel = new[] { App.Screens.Menu, App.Screens.Pult, App.Screens.Pause, App.Screens.End, App.Screens.Help }.First(p => p.Visible);
            var button = panel.Buttons.First(b => b.Label.text == label);
            yield return Click(button);
        }

        private IEnumerator Click(Panel.Button button)
        {
            var from = App.Screen.transform.position;
            Hand.Active = true;
            Hand.Ray = new Ray(from, (button.Node.position - from).normalized);
            Press(0); yield return null;
            Press(1); yield return null;
            Press(0); yield return null;
        }

        private IEnumerator Run()
        {
            yield return new WaitForSeconds(2f);
            yield return Shot("01-menue");

            yield return Click("Anleitung");
            Check(App.State == State.Help, "Anleitung öffnet");
            yield return new WaitForSeconds(0.5f);
            yield return Shot("015-anleitung");
            yield return Click("Zurück");
            Check(App.State == State.Menu, "Zurück führt ins Hauptmenü");

            yield return Click(">");
            Check(App.Shape == Shape.Cairo, "Feldform wechselt nach Eckenzahl");
            yield return new WaitForSeconds(0.6f);
            yield return Shot("02-menue-fuenfecke");
            yield return Click("Spielen");
            Check(App.State == State.Playing, "Spielen startet");
            yield return new WaitForSeconds(1.2f);
            yield return Shot("03-spiel-fuenfecke");

            var board = App.View.Board;
            var solution = board.Puzzle.Solution;
            var spare = Enumerable.Range(0, solution.Length).Where(e => !solution[e]).ToList();
            var needed = Enumerable.Range(0, solution.Length).Where(e => solution[e]).ToList();

            yield return Pluck(spare[0], 0.2f);
            Check(!board.Removed[spare[0]], "kurzes Zupfen reißt nicht");
            yield return Pluck(spare[0], 1.6f, "04-ziehen");
            Check(board.Removed[spare[0]], "Ziehen reißt die Wand aus");
            yield return Pluck(spare[0], 0f);
            Check(board.Removed[spare[0]], "direkt nach dem Ausreißen ist das Wiedereinsetzen gesperrt");
            yield return new WaitForSeconds(GameApp.RestoreLock + 0.1f);
            float rest = GameApp.RestoreDwell + 0.1f;
            Aim(Middle(needed[0])); Press(0); yield return null;
            yield return Pluck(spare[0], 0f);
            Check(board.Removed[spare[0]], "Abziehen ohne Verharren setzt nichts ein");
            yield return Pluck(spare[0], 1.6f, null, rest);
            Check(board.Removed[spare[0]], "Rupfbewegung auf dem Grundstein setzt nichts ein");
            yield return Pluck(spare[0], 0.8f, null, rest);
            Check(board.Removed[spare[0]], "ein Zug bis zur Rupfweite setzt nichts ein");
            yield return Pluck(spare[0], 0.3f, null, rest);
            Check(!board.Removed[spare[0]], "Verharren und antippen setzt die Grundmauer wieder ein");

            int clued = Enumerable.Range(0, board.Puzzle.Clues.Length).First(f => board.Puzzle.Clues[f] >= 2);
            var around = board.Puzzle.Grid.Faces[clued].Edges;
            int torn = 0;
            foreach (int e in around.Take(around.Length - board.Puzzle.Clues[clued] + 1))
            {
                yield return Pluck(e, 1.6f);
                torn++;
            }
            Check(board.TooFew(clued) && App.View.IsRed(clued), "zu wenige Wände: Zahl rot");
            yield return new WaitForSeconds(1f);
            yield return Shot("05-rote-zahl");
            for (int i = 0; i < torn; i++) yield return Tap(Buttons.One);
            Check(!board.TooFew(clued) && !App.View.IsRed(clued) && !board.Removed.Any(r => r), "Taste 1 nimmt alles zurück");
            for (int i = 0; i < torn; i++) yield return Tap(Buttons.Two);
            Check(board.TooFew(clued), "Taste 2 stellt wieder her");
            while (board.CanUndo) yield return Tap(Buttons.One);

            // Zisch-Hinweis: erst nach zwei Minuten, dann alle 30 s, und nur solange der Fehler steht
            yield return Pluck(needed[0], 1.6f);
            int before = App.Hisses;
            Check(board.Wrong && App.Hisses == before, "Fehler: zunächst Ruhe");
            App.WrongFor = GameApp.HissAfter - 0.05f;
            yield return new WaitForSeconds(0.3f);
            Check(App.Hisses == before + 1, "nach zwei Minuten zischt es");
            App.WrongFor = GameApp.HissAfter + GameApp.HissEvery - 0.05f;
            yield return new WaitForSeconds(0.3f);
            Check(App.Hisses == before + 2, "30 s später wieder");
            yield return Tap(Buttons.One);
            yield return null;
            Check(!board.Wrong && App.WrongFor == 0, "Fehler behoben: Ruhe");

            // Einzelschlange: Stick nach vorn merkt einen Wandzug in einer Farbe vor
            yield return Forward(spare[0]);
            Check(board.Color[spare[0]] == 1 && board.Wrong, "Einzelschlange: Stick vor färbt; falsche Wand gilt als Fehler");
            yield return Forward(spare[0]);
            Check(board.Color[spare[0]] == 0 && !board.Wrong, "noch einmal: wieder ungefärbt, nur eine Farbe");
            yield return Tap(Buttons.One);
            yield return Tap(Buttons.One);

            foreach (int e in spare.Take(12)) yield return Pluck(e, 1.6f);
            // Orientierungshilfe: die Wand mit dem längsten Zug
            int longest = Enumerable.Range(0, solution.Length).OrderByDescending(e => board.Path(e).Count).First();
            Aim(Middle(longest));
            Hand.Feed(0, Buttons.None, new Vector2(-0.7f, 0.7f)); yield return null; yield return null;
            Check(board.Path(longest).Count > 1 && App.View.TraceLength(0) == board.Path(longest).Count, $"Stick zeigt den Wandzug ({board.Path(longest).Count} Wände)");
            yield return Shot("045-wandzug");
            Press(0); yield return null;
            Check(App.View.TraceLength(0) == 0, "ohne Stick erlischt der Wandzug");
            yield return Tap(Buttons.X);
            Check(App.View.SolutionShown, "X zeigt die Lösung");
            yield return new WaitForSeconds(1f);
            yield return Shot("06-loesung");
            yield return Tap(Buttons.X);
            Check(!App.View.SolutionShown, "X blendet sie wieder aus");

            yield return Tap(Buttons.Menu);
            Check(App.State == State.Paused, "Menütaste pausiert");
            yield return new WaitForSeconds(0.5f);
            yield return Shot("07-pause");
            yield return Click("Weiter");

            foreach (int e in spare.Where(e => !board.Removed[e]).ToList())
            {
                if (App.State != State.Playing) break;
                yield return Pluck(e, 1.6f);
            }
            Check(App.State == State.Winning && needed.All(e => !board.Removed[e]), "nur die Schlange übrig: gewonnen");
            yield return new WaitForSeconds(4f);
            yield return Shot("08-schlange-kommt");
            yield return new WaitForSeconds(5f);
            Check(App.State == State.Done && App.Snake != null, "Schild nach dem Schlangenfest");
            yield return Shot("09-geschafft");
            yield return Click("Nochmal");
            Check(App.State == State.Playing && App.View.Board.Puzzle == board.Puzzle && !App.View.Board.Removed.Any(r => r), "Nochmal: gleiches Rätsel, volle Wände");
            yield return Tap(Buttons.Menu);
            yield return Click("Neues Puzzle");
            Check(App.State == State.Playing && App.View.Board.Puzzle != board.Puzzle, "Neues Puzzle");
            yield return Tap(Buttons.Menu);
            yield return Click("Hauptmenü");
            Check(App.State == State.Menu, "zurück ins Hauptmenü");

            yield return Click(App.Screens.NextLanguage);
            Check(L.Code == "en" && App.Screens.Menu.Buttons.Any(b => b.Label.text == "Play"), "Sprache auf Englisch umschalten");
            yield return new WaitForSeconds(0.5f);
            yield return Shot("12-menu-english");
            yield return Click("Play");
            yield return new WaitForSeconds(1f);
            yield return Shot("13-game-english");
            yield return Tap(Buttons.Menu);
            yield return Shot("14-pause-english");
            yield return Click("Main menu");
            yield return Click("How to play");
            yield return new WaitForSeconds(0.5f);
            yield return Shot("15-help-english");
            yield return Tap(Buttons.B);
            Check(App.State == State.Menu, "B schließt die Anleitung");
            yield return Click(App.Screens.NextLanguage);
            Check(L.Code == "de" && App.Screens.Menu.Buttons.Any(b => b.Label.text == "Spielen"), "zurück auf Deutsch");

            yield return TwoPlayers();

            // Zwillinge: Wahl im Menü, färben mit dem Stick, gewinnen nur mit richtigen Farben
            while (App.Shape != Shape.Square) App.ChangeShape(1);
            App.ChangeMode(1);
            Check(App.Twin && App.Shape == Shape.Cairo, "Zwillinge wählen stellt auf Fünfecke");
            yield return new WaitForSeconds(0.5f);
            yield return Shot("16-menue-zwillinge");
            App.StartGame();
            yield return new WaitForSeconds(1f);
            var twins = App.View.Board;
            var colors = twins.Puzzle.Color;
            var walls = Enumerable.Range(0, colors.Length).ToList();
            yield return Forward(walls[0]);
            Check(twins.Color[walls[0]] == 1 && twins.Path(walls[0]).All(e => twins.Color[e] == 1), "Stick vor färbt den Wandzug");
            yield return Forward(walls[0]);
            Check(twins.Color[walls[0]] == 2, "noch einmal: zweite Farbe");
            yield return Forward(walls[0]);
            Check(twins.Color[walls[0]] == 0, "und wieder ungefärbt");
            for (int i = 0; i < 3; i++) yield return Tap(Buttons.One);
            Check(!twins.CanUndo && twins.Color.All(c => c == 0), "jede Färbung ist ein Schritt zurück");
            // alles bis auf die Schlangen ausreißen, dann die Züge färben
            foreach (int e in walls.Where(e => colors[e] == 0)) yield return Pluck(e, 1.6f);
            yield return new WaitForSeconds(1f);
            yield return Shot("17-zwillinge-ungefaerbt");
            Check(App.State == State.Playing, "ohne Farben noch nicht gewonnen");
            foreach (int e in walls.Where(e => colors[e] != 0))
                for (int i = 0; i < 3 && twins.Color[e] != colors[e] && App.State == State.Playing; i++)
                {
                    if (i == 0 && walls.Count(k => colors[k] != 0 && twins.Color[k] != colors[k]) <= 3) yield return Shot("18-zwillinge-gefaerbt");
                    yield return Forward(e);
                }
            Check(App.State == State.Winning, "richtige Farben: gewonnen");
            yield return new WaitForSeconds(6f);
            Check(App.SecondSnake != null, "zwei Schlangen kriechen");
            yield return Shot("19-zwei-schlangen");
            yield return new WaitForSeconds(3f);
            App.ToMenu();
            App.ChangeMode(1);
            Check(!App.Twin, "zurück zur einzelnen Schlange");

            while (App.Shape != Shape.Snub) App.ChangeShape(1);
            App.ChangeMode(1);
            Check(App.Twin && App.Shape == Shape.Cairo, "Stupsquadrate ohne Zwillinge: die Wahl wechselt zu den Fünfecken");
            App.ChangeMode(1);
            while (App.Shape != Shape.Kite) App.ChangeShape(1);
            App.ChangeMode(1);
            Check(App.Twin && App.Shape == Shape.Kite, "Zwillinge auf Kites");
            App.ChangeSize(1);
            App.ChangeSize(1);
            App.StartGame();
            yield return new WaitForSeconds(1f);
            yield return Shot("23-kites-riesig-zwillinge");
            App.ToMenu();
            App.ChangeSize(1);
            App.ChangeSize(1);
            App.ChangeMode(1);

            while (App.Shape != Shape.Kagome) App.ChangeShape(1);
            App.ChangeMode(1);
            Check(App.Twin && App.Shape == Shape.Kagome, "Zwillinge bleiben im Korbgeflecht");
            App.StartGame();
            yield return new WaitForSeconds(1f);
            var woven = App.View.Board.Puzzle;
            Check(Enumerable.Range(0, woven.Clues.Length).All(f => woven.Grid.Numbered(f) || woven.Clues[f] < 0), "Kagome: Zahlen nur in Sechsecken");
            yield return Shot("21-kagome-zwillinge");
            App.ToMenu();
            App.ChangeSize(1);
            App.ChangeSize(1);
            App.StartGame();
            yield return new WaitForSeconds(1f);
            var large = App.View.Board.Puzzle;
            Check(Enumerable.Range(0, large.Clues.Length).Any(f => !large.Grid.Numbered(f) && (large.Clues[f] >= 0) != (large.Clues2[f] >= 0)), "Kagome riesig: einfarbige Dreieckszahlen");
            yield return Shot("22-kagome-riesig-zwillinge");
            App.ToMenu();
            App.ChangeSize(1);
            App.ChangeSize(1);
            App.ChangeMode(1);

            // Alle Formen und Größen samt Themen ansehen
            while (App.Shape != Shape.Triangle) App.ChangeShape(1);
            for (int size = 0; size < Grid.SizeCount; size++)
                for (int shape = 0; shape < 7; shape++)
                {
                    while (App.State != State.Menu) yield return null;
                    for (int i = 0; i < 14 && (int)App.Shape != shape; i++) App.ChangeShape(1);
                    for (int i = 0; i < 8 && App.Size != size; i++) App.ChangeSize(1);
                    var covered = new List<string>();
                    for (int theme = 0; theme < Theme.All.Length; theme++)
                        foreach (float yaw in new[] { 0f, 90f, 180f, 270f })
                            if (!App.TestDecor(theme, yaw)) covered.Add($"{Theme.All[theme].Name}/{yaw}");
                    Check(covered.Count == 0, $"Deko neben dem Feld: {(Shape)shape} {size} {string.Join(" ", covered)}");
                    // Bilder: Wüste bei den großen Feldern, sonst reihum
                    App.TestDecor(size >= 2 ? 1 : (shape + size) % Theme.All.Length, 0);
                    App.StartGame();
                    yield return new WaitForSeconds(1f);
                    Check(App.View.Upright, $"alle Wände aufrecht: {(Shape)shape} {size}");
                    yield return Shot($"10-{(Shape)shape}-{size}-{App.ThemeIndex}");
                    App.ToMenu();
                }
            yield return new WaitForSeconds(0.8f);
            yield return Shot("11-menue-spaeter");

            var expected = new[] { "rupf1", "rupf2", "rupf3", "zurueck", "greifen", "dehnen", "undo", "redo", "sieg", "schlange", "mampf", "ui_ok", "ui_wahl", "musik", "musik2", "musik3", "zischen" };
            var absent = expected.Where(n => !App.Sound.Has(n)).ToList();
            Check(absent.Count == 0, "alle Klänge vorhanden " + string.Join(",", absent));
            Check(_errors.Count == 0, "Keine Fehlermeldungen (" + _errors.Count + ")");
            _log.AddRange(_errors.Distinct().Take(10));
            File.WriteAllLines(Path.Combine(_folder, "selftest.txt"), _log);
            Application.Quit();
        }
    }
}
