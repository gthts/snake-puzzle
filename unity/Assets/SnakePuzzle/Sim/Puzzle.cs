using System;
using System.Collections.Generic;

namespace SnakePuzzle.Sim
{
    /// <summary>Ein fertiges Rätsel: Feld, Zahlen (-1 = leer) und die eine Lösung.</summary>
    public sealed partial class Puzzle
    {
        public Grid Grid;
        public int[] Clues;
        public bool[] Solution;
        /// <summary>Ecken der Schlange in Laufreihenfolge (ohne Wiederholung der ersten).</summary>
        public int[] Loop;
        public int Seed;

        /// <summary>So viele Zahlen bleiben mindestens stehen (Anteil der Felder).</summary>
        private const float MinClues = 0.55f;
        /// <summary>Im Korbgeflecht tragen nur die Sechsecke Zahlen; davon bleiben mehr stehen.</summary>
        private const float MinHexClues = 0.75f;
        /// <summary>So viele Felder darf die Schlange höchstens ganz unberührt lassen (Nullen).</summary>
        public const int MaxZeros = 4;
        /// <summary>Höchstens so viele Nullen hängen über gemeinsame Wände zusammen.</summary>
        public const int MaxZeroGroup = 2;

        /// <param name="twin">Zwillingsschlangen (nur sinnvoll, wo vier Wände an einer Ecke zusammentreffen).</param>
        public static Puzzle Generate(Shape shape, int size, int seed, bool twin = false)
        {
            var grid = Grid.Create(shape, size);
            if (twin) return GenerateTwin(grid, size, seed);
            var random = new Random(seed);
            for (int attempt = 0; attempt < 2000; attempt++)
            {
                var inside = Region(grid, random);
                if (!Spread(grid, inside)) continue;
                var solution = Boundary(grid, inside);
                var clues = new int[grid.Faces.Count];
                for (int f = 0; f < clues.Length; f++)
                    foreach (int e in grid.Faces[f].Edges)
                        if (solution[e]) clues[f]++;
                int left = 0;
                for (int f = 0; f < clues.Length; f++)
                    if (grid.Numbered(f)) left++;
                    else clues[f] = -1;
                if (!Solver.Solve(grid, clues, out _)) continue;

                var order = new int[clues.Length];
                for (int i = 0; i < order.Length; i++) order[i] = i;
                for (int i = order.Length - 1; i > 0; i--)
                {
                    int j = random.Next(i + 1);
                    (order[i], order[j]) = (order[j], order[i]);
                }
                int keep = Keep(grid, left);
                foreach (int f in order)
                {
                    if (left <= keep) break;
                    int clue = clues[f];
                    if (clue < 0) continue;
                    clues[f] = -1;
                    if (Solver.Solve(grid, clues, out _)) left--;
                    else clues[f] = clue;
                }
                foreach (int f in Hinted(grid, size, clues, random))
                {
                    clues[f] = 0;
                    foreach (int e in grid.Faces[f].Edges)
                        if (solution[e]) clues[f]++;
                }
                return new Puzzle { Grid = grid, Clues = clues, Solution = solution, Loop = Walk(grid, solution), Seed = seed };
            }
            throw new InvalidOperationException("Kein Rätsel gefunden: " + shape + " " + size);
        }

        /// <summary>
        /// Große Bretter, die sonst zu schwer sind, bekommen einen Teil der leer gebliebenen Zahlen zurück (bei „Groß“
        /// und „Riesig“): im Korbgeflecht die Hälfte und drei Viertel, bei den Drachen 20 und 30 %. Eindeutig bleibt es.
        /// </summary>
        private static IEnumerable<int> Hinted(Grid g, int size, int[] clues, Random random)
        {
            bool woven = g.Shape == Shape.Kagome;
            if (!woven && g.Shape != Shape.Kite || size < 2) yield break;
            double share = size == 2 ? woven ? 0.5 : 0.2 : woven ? 0.75 : 0.3;
            var free = new List<int>();
            for (int f = 0; f < g.Faces.Count; f++)
                if (g.Numbered(f) && clues[f] < 0) free.Add(f);
            for (int n = (int)Math.Round(free.Count * share, MidpointRounding.AwayFromZero); n > 0; n--)
            {
                int i = random.Next(free.Count);
                yield return free[i];
                free.RemoveAt(i);
            }
        }

        private static int Keep(Grid g, int numbered) =>
            (int)Math.Ceiling(numbered * (g.Shape == Shape.Kagome ? MinHexClues : MinClues));

        /// <summary>
        /// Eine verästelte, zusammenhängende Fläche ohne Löcher und Berührstellen wachsen lassen: ihr Rand ist
        /// genau eine kreuzungsfreie Schleife. Gewachsen wird bevorzugt dorthin, wo noch Felder von der Schlange
        /// unberührt sind.
        /// </summary>
        private static bool[] Region(Grid g, Random random)
        {
            int n = g.Faces.Count;
            var inside = new bool[n];
            inside[random.Next(n)] = true;
            int size = 1, target = (int)(n * (0.48 + random.NextDouble() * 0.14));
            var candidates = new List<int>();
            var weights = new List<double>();
            int zeros = Zeros(g, inside);
            while (size < target || zeros > MaxZeros)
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
                    // jede Null weniger zählt viel, jede neue (zugebautes Inneres) ebenso dagegen
                    inside[f] = true;
                    w *= Math.Exp(1.2 * (zeros - Zeros(g, inside)));
                    inside[f] = false;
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
                zeros = Zeros(g, inside);
            }
            Improve(g, inside, random);
            return inside;
        }

        /// <summary>
        /// Wo das Wachsen allein stecken bleibt (vor allem bei Dreiecken): ein Feld oder zwei benachbarte dazu-
        /// bzw. wegnehmen, solange die Schleife heil bleibt. Verschlechterungen werden nur selten angenommen.
        /// </summary>
        private static void Improve(Grid g, bool[] inside, Random random)
        {
            const double Temperature = 0.4;
            int cost = Cost(g, inside);
            for (int step = 0; step < 100000 && !Spread(g, inside); step++)
            {
                int f = random.Next(g.Faces.Count), other = f;
                if (random.Next(2) == 0)
                {
                    var corners = g.Faces[f].Vertices;
                    var edges = g.VertexEdges[corners[random.Next(corners.Length)]];
                    var edge = g.Edges[edges[random.Next(edges.Length)]];
                    other = random.Next(2) == 0 || edge.Right < 0 ? edge.Left : edge.Right;
                }
                inside[f] = !inside[f];
                if (other != f) inside[other] = !inside[other];
                // billige Prüfungen zuerst: Ecken, dann Nullen, erst zuletzt Löcher und Zusammenhang
                if (Simple(g, inside, f) && (other == f || Simple(g, inside, other)))
                {
                    int now = Cost(g, inside);
                    if ((now <= cost || random.NextDouble() < Math.Exp((cost - now) / Temperature))
                        && NoHoles(g, inside) && Connected(g, inside))
                    {
                        cost = now;
                        continue;
                    }
                }
                inside[f] = !inside[f];
                if (other != f) inside[other] = !inside[other];
            }
        }

        private static bool Connected(Grid g, bool[] inside)
        {
            int first = Array.IndexOf(inside, true), count = 0;
            if (first < 0) return false;
            var seen = new bool[g.Faces.Count];
            var queue = new Queue<int>();
            seen[first] = true;
            queue.Enqueue(first);
            while (queue.Count > 0)
            {
                int f = queue.Dequeue();
                count++;
                foreach (int e in g.Faces[f].Edges)
                {
                    var edge = g.Edges[e];
                    int other = edge.Left == f ? edge.Right : edge.Left;
                    if (other >= 0 && inside[other] && !seen[other]) { seen[other] = true; queue.Enqueue(other); }
                }
            }
            foreach (bool b in inside)
                if (b) count--;
            return count == 0;
        }

        /// <summary>Zahl der Felder, an denen die Schlange nirgends entlangläuft.</summary>
        private static int Zeros(Grid g, bool[] inside)
        {
            int zeros = 0;
            for (int f = 0; f < g.Faces.Count; f++)
                if (Untouched(g, inside, f)) zeros++;
            return zeros;
        }

        private static bool Untouched(Grid g, bool[] inside, int f)
        {
            if (!g.Numbered(f)) return false;
            foreach (int e in g.Faces[f].Edges)
                if (Border(g, inside, e)) return false;
            return true;
        }

        /// <summary>Nullen, die über die erlaubte Gruppengröße hinaus zusammenhängen.</summary>
        private static int Crowded(Grid g, bool[] untouched)
        {
            var seen = new bool[g.Faces.Count];
            var queue = new Queue<int>();
            int crowded = 0;
            for (int start = 0; start < g.Faces.Count; start++)
            {
                if (seen[start] || !untouched[start]) continue;
                seen[start] = true;
                queue.Enqueue(start);
                int size = 0;
                while (queue.Count > 0)
                {
                    int f = queue.Dequeue();
                    size++;
                    foreach (int other in g.Near[f])
                        if (!seen[other] && untouched[other]) { seen[other] = true; queue.Enqueue(other); }
                }
                crowded += Math.Max(0, size - MaxZeroGroup);
            }
            return crowded;
        }

        private static bool[] UntouchedAll(Grid g, bool[] inside)
        {
            var result = new bool[g.Faces.Count];
            for (int f = 0; f < result.Length; f++) result[f] = Untouched(g, inside, f);
            return result;
        }

        private static int Cost(Grid g, bool[] inside) => Zeros(g, inside) + Crowded(g, UntouchedAll(g, inside));

        /// <summary>Wenige Nullen, und die gut verteilt.</summary>
        private static bool Spread(Grid g, bool[] inside) => Zeros(g, inside) <= MaxZeros && Crowded(g, UntouchedAll(g, inside)) == 0;

        private static bool Border(Grid g, bool[] inside, int e)
        {
            var edge = g.Edges[e];
            bool a = edge.Left >= 0 && inside[edge.Left], b = edge.Right >= 0 && inside[edge.Right];
            return a != b;
        }

        private static bool Clean(Grid g, bool[] inside, int added) => Simple(g, inside, added) && NoHoles(g, inside);

        /// <summary>An keiner Ecke des Felds berührt oder kreuzt sich der Rand.</summary>
        private static bool Simple(Grid g, bool[] inside, int added)
        {
            foreach (int v in g.Faces[added].Vertices)
            {
                int degree = 0;
                foreach (int e in g.VertexEdges[v])
                    if (Border(g, inside, e)) degree++;
                if (degree > 2) return false;
            }
            return true;
        }

        private static bool NoHoles(Grid g, bool[] inside)
        {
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
