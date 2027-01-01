using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using SnakePuzzle.Sim;

internal static class Tests
{
    private static int _failed;

    private static void Check(bool ok, string name)
    {
        if (ok) return;
        _failed++;
        Console.WriteLine("FEHLER " + name);
    }

    /// <summary>Unabhängige Gegenprobe: alle Lösungen durch Probieren zählen (höchstens zwei).</summary>
    private static int Count(Grid g, int[] clues)
    {
        var state = new int[g.Edges.Count];
        int found = 0;
        long nodes = 0;
        bool Fits()
        {
            for (int f = 0; f < g.Faces.Count; f++)
            {
                if (clues[f] < 0) continue;
                int on = g.Faces[f].Edges.Count(e => state[e] == 1), open = g.Faces[f].Edges.Count(e => state[e] == 0);
                if (on > clues[f] || on + open < clues[f]) return false;
            }
            for (int v = 0; v < g.Vertices.Count; v++)
            {
                int on = g.VertexEdges[v].Count(e => state[e] == 1), open = g.VertexEdges[v].Count(e => state[e] == 0);
                if (on > 2 || on == 1 && open == 0) return false;
            }
            return true;
        }
        bool OneLoop()
        {
            var on = Enumerable.Range(0, state.Length).Where(e => state[e] == 1).ToList();
            if (on.Count == 0) return false;
            var seen = new HashSet<int> { on[0] };
            var queue = new Queue<int>();
            queue.Enqueue(on[0]);
            while (queue.Count > 0)
            {
                var edge = g.Edges[queue.Dequeue()];
                foreach (int v in new[] { edge.A, edge.B })
                    foreach (int k in g.VertexEdges[v])
                        if (state[k] == 1 && seen.Add(k)) queue.Enqueue(k);
            }
            return seen.Count == on.Count;
        }
        void Search(int e)
        {
            if (found > 1 || ++nodes > 3_000_000) return;
            if (e == state.Length) { if (OneLoop()) found++; return; }
            foreach (int value in new[] { 1, -1 })
            {
                state[e] = value;
                if (Fits()) Search(e + 1);
                state[e] = 0;
            }
        }
        Search(0);
        return nodes > 3_000_000 ? -1 : found;
    }

    /// <summary>Anteil der Sechsecke mit Zahl; ab „Groß“ müssen es im Korbgeflecht deutlich mehr sein.</summary>
    private static double HexShare(Puzzle p, int size)
    {
        var hexes = Enumerable.Range(0, p.Clues.Length).Where(p.Grid.Numbered).ToList();
        double share = hexes.Count(f => p.Clues[f] >= 0) / (double)hexes.Count;
        if (p.Grid.Shape == Shape.Kite && size >= 2) Check(share >= (size == 2 ? 0.63 : 0.67), $"Kites {size}: Zusatzzahlen ({share:P0})");
        if (p.Grid.Shape == Shape.Kagome && size >= 2) Check(share >= (size == 2 ? 0.85 : 0.92), $"Kagome {size}: Zusatzzahlen ({share:P0})");
        return share;
    }

    private static void Twins()
    {
        foreach (var shape in new[] { Shape.Cairo, Shape.Kagome, Shape.Kite })
        for (int size = 0; size < Grid.SizeCount; size++)
        {
            int runs = size < 2 ? 20 : 6, crossings = 0, triangles = 0;
            double worst = 0, share = 0;
            var watch = Stopwatch.StartNew();
            for (int seed = 0; seed < runs; seed++)
            {
                var t = Stopwatch.StartNew();
                var p = Puzzle.Generate(shape, size, seed * 977 + 5, true);
                worst = Math.Max(worst, t.Elapsed.TotalMilliseconds);
                var g = p.Grid;
                Check(TwinSolver.Solve(g, p.Clues, p.Clues2, out var color) && color.SequenceEqual(p.Color), "Zwillinge: lösbar und gleich");
                foreach (int snake in new[] { 1, 2 })
                {
                    var loop = snake == 1 ? p.Loop : p.Loop2;
                    Check(loop.Length == p.Color.Count(c => c == snake) && loop.Distinct().Count() == loop.Length, "Zwillinge: je ein Ring");
                    Check(g.VertexEdges.All(v => { int n = v.Count(e => p.Color[e] == snake); return n == 0 || n == 2; }), "Zwillinge: keine Selbstberührung");
                }
                int crossed = Puzzle.Crossings(g, p.Color.Select(c => c == 1).ToArray(), p.Color.Select(c => c == 2).ToArray());
                Check(crossed >= 2 && crossed % 2 == 0, $"Zwillinge: kreuzen sich ({crossed})");
                crossings += crossed;
                Check(Enumerable.Range(0, g.Faces.Count).Count(f => g.Numbered(f) && !g.Faces[f].Edges.Any(e => p.Solution[e])) <= Puzzle.MaxZeros, "Zwillinge: wenige Nullen");
                share += HexShare(p, size);
                // Dreieckszahlen: nur bei Kagome „Riesig“, nur in einfarbiger Umgebung, eine Farbe, richtig gezählt
                var hinted = Enumerable.Range(0, g.Faces.Count).Where(f => !g.Numbered(f) && (p.Clues[f] >= 0 || p.Clues2[f] >= 0)).ToList();
                int eligible = Enumerable.Range(0, g.Faces.Count).Count(f => Puzzle.OnlyColor(g, p.Clues, p.Clues2, f) > 0);
                Check(hinted.Count == (shape == Shape.Kagome && size == 3 ? (int)Math.Round(eligible * Puzzle.TriangleShare, MidpointRounding.AwayFromZero) : 0), "Zwillinge: Anzahl Dreieckszahlen");
                foreach (int f in hinted)
                {
                    int snake = Puzzle.OnlyColor(g, p.Clues, p.Clues2, f);
                    Check(snake > 0 && (snake == 1 ? p.Clues2 : p.Clues)[f] < 0
                        && (snake == 1 ? p.Clues : p.Clues2)[f] == g.Faces[f].Edges.Count(e => p.Color[e] == snake), "Zwillinge: Dreieckszahl stimmt");
                }
                triangles += hinted.Count;

                var board = new Board(p);
                for (int e = 0; e < g.Edges.Count; e++)
                    if (!p.Solution[e]) board.Toggle(e);
                Check(!board.Solved, "Zwillinge: ohne Farben nicht gelöst");
                board.Paint(Enumerable.Range(0, g.Edges.Count).Where(e => p.Color[e] == 1).ToList(), 1);
                board.Paint(Enumerable.Range(0, g.Edges.Count).Where(e => p.Color[e] == 2).ToList(), 2);
                Check(board.Solved, "Zwillinge: mit Farben gelöst");
                Check(Enumerable.Range(0, g.Faces.Count).All(f => !board.TooFew(f, 1) && !board.TooFew(f, 2)), "Zwillinge: nichts rot");
                Check(board.Undo().Length == p.Loop2.Length && !board.Solved && board.Redo() != null && board.Solved, "Zwillinge: Färben ist ein Schritt");
                Console.Write($"  Zwillinge {size} #{seed} {t.Elapsed.TotalMilliseconds:0} ms    \r");
            }
            Console.WriteLine($"Zwillinge {shape} {size}: Felder mit Zahlen {share / runs:P0}, Kreuzungen im Mittel {crossings / (double)runs:0.0}, "
                + $"Dreieckszahlen im Mittel {triangles / (double)runs:0.0}, "
                + $"im Mittel {watch.Elapsed.TotalMilliseconds / runs:0} ms, Erzeugen höchstens {worst:0} ms");
        }
    }

    private static int Main(string[] args)
    {
        // Ohne Angabe alles; "0".."6" prüft nur diese Feldformen, "z" nur die Zwillinge (so laufen sie nebeneinander).
        foreach (Shape shape in ((Shape[])Enum.GetValues(typeof(Shape))).Where(s => args.Length == 0 || args.Contains(((int)s).ToString())))
            for (int size = 0; size < Grid.SizeCount; size++)
            {
                var g = Grid.Create(shape, size);
                // Eulerscher Polyedersatz: ebener, zusammenhängender Graph
                Check(g.Vertices.Count - g.Edges.Count + g.Faces.Count == 1, $"Euler {shape} {size}");
                int corners = shape == Shape.Triangle ? 3 : shape == Shape.Square || shape == Shape.Kite || shape == Shape.Snub ? 4 : shape == Shape.Cairo ? 5 : 6;
                Check(g.Faces.All(f => f.Vertices.Length == corners || (shape == Shape.Kagome || shape == Shape.Snub) && f.Vertices.Length == 3), $"Eckenzahl {shape} {size}");

                var watch = Stopwatch.StartNew();
                double worst = 0;
                int runs = size < 2 ? 40 : 10;
                float clueShare = 0;
                int proven = 0, mostZeros = 0, largestGroup = 0;
                for (int seed = 0; seed < runs; seed++)
                {
                    var t = Stopwatch.StartNew();
                    var p = Puzzle.Generate(shape, size, seed * 977 + 5);
                    worst = Math.Max(worst, t.Elapsed.TotalMilliseconds);
                    Check(Solver.Solve(p.Grid, p.Clues, out var solved) && solved.SequenceEqual(p.Solution), "lösbar und gleich");
                    Check(p.Loop.Length == p.Solution.Count(b => b), "eine Schleife");
                    Check(p.Loop.Distinct().Count() == p.Loop.Length, "kreuzungsfrei");
                    // Null = Feld, das die Schlange gar nicht berührt (auch wenn seine Zahl verdeckt ist)
                    var untouched = Enumerable.Range(0, p.Grid.Faces.Count).Where(f => p.Grid.Numbered(f) && !p.Grid.Faces[f].Edges.Any(e => p.Solution[e])).ToList();
                    Check(Enumerable.Range(0, p.Grid.Faces.Count).All(f => p.Grid.Numbered(f) || p.Clues[f] < 0), "Zahlen nur, wo sie hingehören");
                    int zeros = untouched.Count;
                    mostZeros = Math.Max(mostZeros, zeros);
                    Check(zeros <= Puzzle.MaxZeros, $"höchstens {Puzzle.MaxZeros} Nullen: {shape} {size} #{seed} hat {zeros}");
                    var zero = new HashSet<int>(untouched);
                    int group = 0;
                    while (zero.Count > 0)
                    {
                        var part = new List<int> { zero.First() };
                        zero.Remove(part[0]);
                        for (int i = 0; i < part.Count; i++)
                            foreach (int other in zero.Where(o => p.Grid.Near[part[i]].Contains(o)).ToList())
                            {
                                zero.Remove(other);
                                part.Add(other);
                            }
                        group = Math.Max(group, part.Count);
                    }
                    largestGroup = Math.Max(largestGroup, group);
                    Check(group <= Puzzle.MaxZeroGroup, $"höchstens {Puzzle.MaxZeroGroup} Nullen beieinander: {shape} {size} #{seed} hat {group}");
                    clueShare += (float)HexShare(p, size);
                    if (size == 0 && seed < 6)
                    {
                        int count = Count(p.Grid, p.Clues);
                        if (count >= 0) proven++;
                        Check(count == 1 || count < 0, $"eindeutig {shape} {seed}: {count}");
                    }
                    Console.Write($"  {shape} {size} #{seed} {t.Elapsed.TotalMilliseconds:0} ms    \r");
                }
                Console.WriteLine($"{shape} {size}: {g.Faces.Count} Felder, {g.Edges.Count} Wände, {g.Width:0.0}×{g.Height:0.0}, "
                    + $"Zahlen {clueShare / runs:P0}, im Mittel {watch.Elapsed.TotalMilliseconds / runs:0} ms, höchstens {worst:0} ms, Gegenprobe {proven}, Nullen höchstens {mostZeros}, davon benachbart {largestGroup}");
            }

        var languages = new[] { "de", "en" }.Select(code => System.IO.File.ReadAllLines(System.IO.Path.Combine(
            AppContext.BaseDirectory, "..", "..", "unity", "Assets", "Resources", "Sprachen", code + ".txt"))
            .Where(l => l.Length > 0 && l[0] != '#')
            .ToDictionary(l => l.Substring(0, l.IndexOf('=')), l => l.Substring(l.IndexOf('=') + 1))).ToArray();
        Check(languages[0].Keys.OrderBy(k => k).SequenceEqual(languages[1].Keys.OrderBy(k => k)), "Sprachen: gleiche Schlüssel");
        foreach (var key in languages[0].Keys.Where(languages[1].ContainsKey))
            foreach (var slot in new[] { "{0}", "{1}" })
                Check(languages[0][key].Contains(slot) == languages[1][key].Contains(slot), "Sprachen: Einsetzungen in " + key);

        var board = new Board(Puzzle.Generate(Shape.Honeycomb, 0, 1));
        for (int e = 0; e < board.Removed.Length; e++)
            if (!board.Puzzle.Solution[e]) board.Toggle(e);
        Check(board.Solved, "gelöst");
        Check(Enumerable.Range(0, board.Puzzle.Grid.Faces.Count).All(f => !board.TooFew(f)), "keine roten Zahlen in der Lösung");
        int steps = 0;
        while (board.Undo() != null) steps++;
        Check(board.Removed.All(r => !r) && !board.Solved, "alles zurück");
        while (board.Redo() != null) steps--;
        Check(steps == 0 && board.Solved, "alles wieder vor");
        var snake = Enumerable.Range(0, board.Removed.Length).Where(e => board.Puzzle.Solution[e]).ToList();
        Check(board.Path(snake[0]).OrderBy(e => e).SequenceEqual(snake), "Wandzug: in der Lösung der ganze Ring");
        Check(board.Path(Array.IndexOf(board.Puzzle.Solution, false)).Count == 0, "Wandzug: ausgerissene Wand leer");
        board.Toggle(snake[0]);
        Check(board.Path(snake[1]).Count == snake.Count - 1, "Wandzug: offener Ring bis zu beiden Enden");
        board.Toggle(snake[0]);
        var full = new Board(board.Puzzle);
        var graph = board.Puzzle.Grid;
        for (int e = 0; e < full.Removed.Length; e++)
        {
            var path = full.Path(e);
            // innen haben alle Ecken des Zugs Grad 2; er endet nur an Kreuzungen
            var ends = path.SelectMany(k => new[] { graph.Edges[k].A, graph.Edges[k].B }).GroupBy(v => v).Where(g => g.Count() == 1).Select(g => g.Key);
            Check(path.Distinct().Count() == path.Count && ends.All(v => graph.VertexEdges[v].Length != 2), "Wandzug endet an Kreuzungen");
        }

        board.Toggle(Array.IndexOf(board.Puzzle.Solution, true));
        Check(Enumerable.Range(0, board.Puzzle.Grid.Faces.Count).Any(f => board.TooFew(f)) || board.Puzzle.Clues.Any(c => c < 0), "rot bei zu wenigen");

        if (args.Length == 0 || args.Contains("z")) Twins();

        Console.WriteLine(_failed == 0 ? "Alle Tests bestanden" : _failed + " Fehler");
        return _failed == 0 ? 0 : 1;
    }
}
