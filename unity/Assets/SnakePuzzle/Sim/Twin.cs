using System;
using System.Collections.Generic;

namespace SnakePuzzle.Sim
{
    /// <summary>
    /// Zwillingsschlangen: zwei Ringe ohne gemeinsame Wand, die sich an mindestens einer Ecke echt kreuzen
    /// (in der Ebene dann immer an mindestens zweien). Dafür braucht es Ecken mit vier Wänden.
    /// </summary>
    public sealed partial class Puzzle
    {
        /// <summary>Zahlen der zweiten Schlange; null beim Rätsel mit einer Schlange.</summary>
        public int[] Clues2;
        /// <summary>Je Wand 0, 1 oder 2: zu welcher der Zwillingsschlangen sie gehört.</summary>
        public int[] Color;
        public int[] Loop2;
        public bool Twin => Clues2 != null;

        private static Puzzle GenerateTwin(Grid grid, int size, int seed)
        {
            var random = new Random(seed);
            for (int attempt = 0; attempt < 400; attempt++)
            {
                var color = TwinLoops(grid, random);
                if (color == null) continue;
                var first = new int[grid.Faces.Count];
                var second = new int[grid.Faces.Count];
                for (int f = 0; f < first.Length; f++)
                    foreach (int e in grid.Faces[f].Edges)
                        if (color[e] == 1) first[f]++;
                        else if (color[e] == 2) second[f]++;
                int left = 0;
                for (int f = 0; f < first.Length; f++)
                    if (grid.Numbered(f)) left++;
                    else first[f] = second[f] = -1;
                if (!TwinSolver.Solve(grid, first, second, out _)) continue;

                // Je Feld bleiben beide Zahlen stehen oder verschwinden beide.
                var order = new int[first.Length];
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
                    int a = first[f], b = second[f];
                    if (a < 0) continue;
                    first[f] = second[f] = -1;
                    if (TwinSolver.Solve(grid, first, second, out _)) left--;
                    else { first[f] = a; second[f] = b; }
                }
                foreach (int f in Hinted(grid, size, first, random))
                {
                    first[f] = second[f] = 0;
                    foreach (int e in grid.Faces[f].Edges)
                        if (color[e] == 1) first[f]++;
                        else if (color[e] == 2) second[f]++;
                }

                if (grid.Shape == Shape.Kagome && size == 3) TriangleHints(grid, color, first, second, random);

                var solution = new bool[color.Length];
                var one = new bool[color.Length];
                var two = new bool[color.Length];
                for (int e = 0; e < color.Length; e++)
                {
                    solution[e] = color[e] != 0;
                    one[e] = color[e] == 1;
                    two[e] = color[e] == 2;
                }
                return new Puzzle
                {
                    Grid = grid, Clues = first, Clues2 = second, Color = color, Solution = solution,
                    Loop = Walk(grid, one), Loop2 = Walk(grid, two), Seed = seed
                };
            }
            throw new InvalidOperationException("Kein Zwillingsrätsel gefunden");
        }

        /// <summary>Anteil der einfarbigen Dreiecke, die auf „Riesig“ eine Zahl bekommen.</summary>
        public const double TriangleShare = 0.3;

        /// <summary>
        /// Welche Schlange an diesem Dreieck allein vorbeikommen kann (1 oder 2), oder 0: Alle drei Sechsecke an
        /// seinen Wänden zeigen Zahlen, und die andere Farbe steht bei allen auf null.
        /// </summary>
        public static int OnlyColor(Grid g, int[] first, int[] second, int f)
        {
            if (g.Numbered(f)) return 0;
            int one = 0, two = 0;
            foreach (int e in g.Faces[f].Edges)
            {
                var edge = g.Edges[e];
                int hex = edge.Left == f ? edge.Right : edge.Left;
                if (hex < 0 || first[hex] < 0) return 0;
                one += first[hex];
                two += second[hex];
            }
            return two == 0 && one > 0 ? 1 : one == 0 && two > 0 ? 2 : 0;
        }

        /// <summary>Solche Dreiecke tragen nur eine Zahl, in ihrer Farbe: für zwei ist kein Platz.</summary>
        private static void TriangleHints(Grid g, int[] color, int[] first, int[] second, Random random)
        {
            var free = new List<int>();
            for (int f = 0; f < g.Faces.Count; f++)
                if (OnlyColor(g, first, second, f) > 0) free.Add(f);
            for (int n = (int)Math.Round(free.Count * TriangleShare, MidpointRounding.AwayFromZero); n > 0; n--)
            {
                int i = random.Next(free.Count), f = free[i], snake = OnlyColor(g, first, second, f), count = 0;
                free.RemoveAt(i);
                foreach (int e in g.Faces[f].Edges)
                    if (color[e] == snake) count++;
                (snake == 1 ? first : second)[f] = count;
            }
        }

        /// <summary>
        /// Zwei Flächen wachsen und schrumpfen lassen, bis ihre Ränder keine Wand teilen, sich kreuzen, lang genug
        /// sind und zusammen das Feld ausfüllen.
        /// </summary>
        private static int[] TwinLoops(Grid g, Random random)
        {
            var a = new bool[g.Faces.Count];
            var b = new bool[g.Faces.Count];
            a[random.Next(a.Length)] = true;
            b[random.Next(b.Length)] = true;
            var borderA = Boundary(g, a);
            var borderB = Boundary(g, b);
            int cost = TwinCost(g, borderA, borderB);
            for (int step = 0; step < 60000 && cost > 0; step++)
            {
                bool first = random.Next(2) == 0;
                var region = first ? a : b;
                var border = first ? borderA : borderB;
                int f = random.Next(g.Faces.Count);
                region[f] = !region[f];
                if (Simple(g, region, f))
                {
                    var edges = g.Faces[f].Edges;
                    foreach (int e in edges) border[e] = !border[e];
                    int now = TwinCost(g, borderA, borderB);
                    if ((now <= cost || random.NextDouble() < Math.Exp((cost - now) / 0.5))
                        && NoHoles(g, region) && Connected(g, region))
                    {
                        cost = now;
                        continue;
                    }
                    foreach (int e in edges) border[e] = !border[e];
                }
                region[f] = !region[f];
            }
            if (cost > 0) return null;
            var color = new int[g.Edges.Count];
            for (int e = 0; e < color.Length; e++) color[e] = borderA[e] ? 1 : borderB[e] ? 2 : 0;
            return color;
        }

        private static int TwinCost(Grid g, bool[] a, bool[] b)
        {
            int shared = 0, lengthA = 0, lengthB = 0;
            for (int e = 0; e < a.Length; e++)
            {
                if (a[e]) lengthA++;
                if (b[e]) lengthB++;
                if (a[e] && b[e]) shared++;
            }
            var untouched = new bool[g.Faces.Count];
            int zeros = 0;
            for (int f = 0; f < untouched.Length; f++)
            {
                untouched[f] = g.Numbered(f);
                foreach (int e in g.Faces[f].Edges)
                    if (a[e] || b[e]) { untouched[f] = false; break; }
                if (untouched[f]) zeros++;
            }
            int shortest = g.Edges.Count / 8;
            int cost = 2 * shared + Math.Max(0, zeros - MaxZeros) + Math.Max(0, shortest - lengthA) + Math.Max(0, shortest - lengthB)
                       + Crowded(g, untouched);
            // Das Kreuzen erst prüfen, wenn sonst alles passt
            if (cost == 0 && Crossings(g, a, b) == 0) cost = 1;
            return cost;
        }

        /// <summary>Ecken, an denen sich die beiden Ringe echt kreuzen (nicht nur berühren).</summary>
        public static int Crossings(Grid g, bool[] a, bool[] b)
        {
            int count = 0;
            var around = new List<(double angle, bool first)>();
            for (int v = 0; v < g.Vertices.Count; v++)
            {
                if (g.VertexEdges[v].Length < 4) continue;
                around.Clear();
                int na = 0, nb = 0;
                foreach (int e in g.VertexEdges[v])
                {
                    if (!a[e] && !b[e]) continue;
                    var p = g.Vertices[g.Edges[e].A == v ? g.Edges[e].B : g.Edges[e].A];
                    around.Add((Math.Atan2(p.Y - g.Vertices[v].Y, p.X - g.Vertices[v].X), a[e]));
                    if (a[e]) na++; else nb++;
                }
                if (na != 2 || nb != 2) continue;
                around.Sort((x, y) => x.angle.CompareTo(y.angle));
                if (around[0].first != around[1].first && around[1].first != around[2].first) count++;
            }
            return count;
        }
    }
}
