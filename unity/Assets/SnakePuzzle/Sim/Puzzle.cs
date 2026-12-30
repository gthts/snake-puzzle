using System;
using System.Collections.Generic;

namespace SnakePuzzle.Sim
{
    /// <summary>Ein fertiges Rätsel: Feld, Zahlen (-1 = leer) und die eine Lösung.</summary>
    public sealed class Puzzle
    {
        public Grid Grid;
        public int[] Clues;
        public bool[] Solution;
        /// <summary>Ecken der Schlange in Laufreihenfolge (ohne Wiederholung der ersten).</summary>
        public int[] Loop;
        public int Seed;

        /// <summary>So viele Zahlen bleiben mindestens stehen (Anteil der Felder).</summary>
        private const float MinClues = 0.55f;

        public static Puzzle Generate(Shape shape, int size, int seed)
        {
            var grid = Grid.Create(shape, size);
            var random = new Random(seed);
            for (int attempt = 0; attempt < 200; attempt++)
            {
                var inside = Region(grid, random);
                var solution = Boundary(grid, inside);
                var clues = new int[grid.Faces.Count];
                for (int f = 0; f < clues.Length; f++)
                    foreach (int e in grid.Faces[f].Edges)
                        if (solution[e]) clues[f]++;
                if (!Solver.Solve(grid, clues, out _)) continue;

                var order = new int[clues.Length];
                for (int i = 0; i < order.Length; i++) order[i] = i;
                for (int i = order.Length - 1; i > 0; i--)
                {
                    int j = random.Next(i + 1);
                    (order[i], order[j]) = (order[j], order[i]);
                }
                int left = clues.Length, keep = (int)Math.Ceiling(clues.Length * MinClues);
                foreach (int f in order)
                {
                    if (left <= keep) break;
                    int clue = clues[f];
                    clues[f] = -1;
                    if (Solver.Solve(grid, clues, out _)) left--;
                    else clues[f] = clue;
                }
                return new Puzzle { Grid = grid, Clues = clues, Solution = solution, Loop = Walk(grid, solution), Seed = seed };
            }
            throw new InvalidOperationException("Kein Rätsel gefunden: " + shape + " " + size);
        }

        /// <summary>
        /// Eine verästelte, zusammenhängende Fläche ohne Löcher und Berührstellen wachsen lassen: ihr Rand ist
        /// genau eine kreuzungsfreie Schleife.
        /// </summary>
        private static bool[] Region(Grid g, Random random)
        {
            int n = g.Faces.Count;
            var inside = new bool[n];
            inside[random.Next(n)] = true;
            int size = 1, target = (int)(n * (0.48 + random.NextDouble() * 0.14));
            var candidates = new List<int>();
            var weights = new List<double>();
            while (size < target)
            {
                candidates.Clear();
                weights.Clear();
                double total = 0;
                for (int f = 0; f < n; f++)
                {
                    if (inside[f]) continue;
                    int near = 0;
                    foreach (int e in g.Faces[f].Edges)
                    {
                        var edge = g.Edges[e];
                        int other = edge.Left == f ? edge.Right : edge.Left;
                        if (other >= 0 && inside[other]) near++;
                    }
                    if (near == 0) continue;
                    // wenige Nachbarn bevorzugen: das gibt Arme und Buchten statt eines Klumpens
                    double w = near == 1 ? 8 : near == 2 ? 2 : 0.5;
                    candidates.Add(f);
                    weights.Add(w);
                    total += w;
                }
                bool added = false;
                while (!added && candidates.Count > 0)
                {
                    double pick = random.NextDouble() * total;
                    int i = 0;
                    while (i < candidates.Count - 1 && (pick -= weights[i]) > 0) i++;
                    int f = candidates[i];
                    inside[f] = true;
                    if (Clean(g, inside, f)) added = true;
                    else
                    {
                        inside[f] = false;
                        total -= weights[i];
                        candidates.RemoveAt(i);
                        weights.RemoveAt(i);
                    }
                }
                if (!added) break;
                size++;
            }
            return inside;
        }

        private static bool Border(Grid g, bool[] inside, int e)
        {
            var edge = g.Edges[e];
            bool a = edge.Left >= 0 && inside[edge.Left], b = edge.Right >= 0 && inside[edge.Right];
            return a != b;
        }

        private static bool Clean(Grid g, bool[] inside, int added)
        {
            foreach (int v in g.Faces[added].Vertices)
            {
                int degree = 0;
                foreach (int e in g.VertexEdges[v])
                    if (Border(g, inside, e)) degree++;
                if (degree > 2) return false;
            }
            // Alles Äußere muss noch vom Spielfeldrand aus erreichbar sein (kein Loch).
            var seen = new bool[g.Faces.Count];
            var queue = new Queue<int>();
            foreach (var edge in g.Edges)
                if (edge.Right < 0 && !inside[edge.Left] && !seen[edge.Left]) { seen[edge.Left] = true; queue.Enqueue(edge.Left); }
            while (queue.Count > 0)
            {
                int f = queue.Dequeue();
                foreach (int e in g.Faces[f].Edges)
                {
                    var edge = g.Edges[e];
                    int other = edge.Left == f ? edge.Right : edge.Left;
                    if (other >= 0 && !inside[other] && !seen[other]) { seen[other] = true; queue.Enqueue(other); }
                }
            }
            for (int f = 0; f < g.Faces.Count; f++)
                if (!inside[f] && !seen[f]) return false;
            return true;
        }

        private static bool[] Boundary(Grid g, bool[] inside)
        {
            var result = new bool[g.Edges.Count];
            for (int e = 0; e < result.Length; e++) result[e] = Border(g, inside, e);
            return result;
        }

        private static int[] Walk(Grid g, bool[] solution)
        {
            int first = Array.IndexOf(solution, true), from = first, v = g.Edges[first].B, start = g.Edges[first].A;
            var loop = new List<int> { start };
            while (v != start)
            {
                loop.Add(v);
                foreach (int e in g.VertexEdges[v])
                {
                    if (e == from || !solution[e]) continue;
                    from = e;
                    v = g.Edges[e].A == v ? g.Edges[e].B : g.Edges[e].A;
                    break;
                }
            }
            return loop.ToArray();
        }
    }
}
