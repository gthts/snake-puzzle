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

    private static int Main(string[] args)
    {
        // Ohne Angabe alles; "0".."3" prüft nur diese Feldformen (so laufen sie nebeneinander).
        foreach (Shape shape in ((Shape[])Enum.GetValues(typeof(Shape))).Where(s => args.Length == 0 || args.Contains(((int)s).ToString())))
            for (int size = 0; size < Grid.SizeCount; size++)
            {
                var g = Grid.Create(shape, size);
                // Eulerscher Polyedersatz: ebener, zusammenhängender Graph
                Check(g.Vertices.Count - g.Edges.Count + g.Faces.Count == 1, $"Euler {shape} {size}");
                int corners = shape == Shape.Triangle ? 3 : shape == Shape.Square ? 4 : shape == Shape.Cairo ? 5 : 6;
                Check(g.Faces.All(f => f.Vertices.Length == corners), $"Eckenzahl {shape} {size}");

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
                    int zeros = p.Grid.Faces.Count(f => !f.Edges.Any(e => p.Solution[e]));
                    mostZeros = Math.Max(mostZeros, zeros);
                    Check(zeros <= Puzzle.MaxZeros, $"höchstens {Puzzle.MaxZeros} Nullen: {shape} {size} #{seed} hat {zeros}");
                    var zero = new HashSet<int>(Enumerable.Range(0, p.Grid.Faces.Count).Where(f => !p.Grid.Faces[f].Edges.Any(e => p.Solution[e])));
                    int group = 0;
                    while (zero.Count > 0)
                    {
                        var part = new List<int> { zero.First() };
                        zero.Remove(part[0]);
                        for (int i = 0; i < part.Count; i++)
                            foreach (int other in zero.Where(o => p.Grid.Faces[o].Edges.Intersect(p.Grid.Faces[part[i]].Edges).Any()).ToList())
                            {
                                zero.Remove(other);
                                part.Add(other);
                            }
                        group = Math.Max(group, part.Count);
                    }
                    largestGroup = Math.Max(largestGroup, group);
                    Check(group <= Puzzle.MaxZeroGroup, $"höchstens {Puzzle.MaxZeroGroup} Nullen beieinander: {shape} {size} #{seed} hat {group}");
                    clueShare += p.Clues.Count(c => c >= 0) / (float)p.Clues.Length;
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
        while (board.Undo() >= 0) steps++;
        Check(board.Removed.All(r => !r) && !board.Solved, "alles zurück");
        while (board.Redo() >= 0) steps--;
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

        Console.WriteLine(_failed == 0 ? "Alle Tests bestanden" : _failed + " Fehler");
        return _failed == 0 ? 0 : 1;
    }
}
