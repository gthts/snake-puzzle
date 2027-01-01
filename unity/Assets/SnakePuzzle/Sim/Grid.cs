using System;
using System.Collections.Generic;

namespace SnakePuzzle.Sim
{
    /// <summary>Feldformen, nach Eckenzahl geordnet; später Dazugekommenes (Korbgeflecht, Drachen,
    /// Stupsquadrate) hängt hinten an.</summary>
    public enum Shape { Triangle, Square, Cairo, Honeycomb, Kagome, Kite, Snub }

    public struct P
    {
        public float X, Y;
        public P(float x, float y) { X = x; Y = y; }
    }

    public sealed class Edge
    {
        public int A, B;
        /// <summary>Angrenzende Felder; -1 = außen.</summary>
        public int Left = -1, Right = -1;
    }

    public sealed class Face
    {
        public int[] Vertices, Edges;
        public P Center;
    }

    /// <summary>Ein Spielfeld als ebener Graph: Ecken, Kanten (Wände), Felder.</summary>
    public sealed class Grid
    {
        public readonly List<P> Vertices = new List<P>();
        public readonly List<Edge> Edges = new List<Edge>();
        public readonly List<Face> Faces = new List<Face>();
        public int[][] VertexEdges;
        /// <summary>Breite und Höhe in Grid-Einheiten; der Ursprung liegt in der Mitte.</summary>
        public float Width, Height;
        public Shape Shape;
        /// <summary>Je Feld die Nachbarn, mit denen zusammen es eine Nullen-Gruppe bildet.</summary>
        public int[][] Near;

        /// <summary>Kann dieses Feld eine Zahl tragen? Im Korbgeflecht nur die Sechsecke.</summary>
        public bool Numbered(int face) => Shape != Shape.Kagome || Faces[face].Edges.Length == 6;
        /// <summary>Nur hier gibt es überall oder oft Ecken mit vier Wänden, wo sich Zwillinge kreuzen.</summary>
        public static bool Twins(Shape shape) => shape == Shape.Cairo || shape == Shape.Kagome || shape == Shape.Kite;

        private readonly Dictionary<(int, int), int> _vertexAt = new Dictionary<(int, int), int>();
        private readonly Dictionary<(int, int), int> _edgeAt = new Dictionary<(int, int), int>();

        public static readonly int SizeCount = 4;

        public static Grid Create(Shape shape, int size)
        {
            var g = new Grid { Shape = shape };
            if (shape == Shape.Triangle)
            {
                int[] w = { 3, 4, 5, 7 }, h = { 3, 4, 6, 7 };
                g.Triangles(w[size], h[size]);
            }
            else if (shape == Shape.Square)
            {
                int[] n = { 4, 6, 8, 10 };
                g.Squares(n[size]);
            }
            else if (shape == Shape.Kagome)
            {
                int[] n = { 3, 4, 5, 6 };
                g.Kagome(n[size], n[size]);
            }
            else if (shape == Shape.Kite)
            {
                int[] n = { 2, 3, 4, 5 };
                g.Kites(n[size], n[size]);
            }
            else if (shape == Shape.Snub)
            {
                int[] n = { 5, 6, 7, 9 };
                g.Snub(n[size]);
            }
            else if (shape == Shape.Honeycomb)
            {
                int[] w = { 4, 6, 8, 10 }, h = { 4, 5, 7, 9 };
                g.Honeycomb(w[size], h[size]);
            }
            else
            {
                int[] n = { 4, 5, 7, 9 };
                g.Cairo(n[size], n[size]);
            }
            g.Finish();
            return g;
        }

        /// <summary>
        /// Gleichseitige Dreiecke in Reihen: abwechselnd unten und oben breit, mit je 2 × Spalten − 1 Dreiecken.
        /// </summary>
        private void Triangles(int columns, int rows)
        {
            float height = (float)Math.Sqrt(3) / 2;
            for (int row = 0; row < rows; row++)
            {
                bool wide = row % 2 == 0; // breite Seite unten
                float y = row * height, bottom = wide ? 0f : 0.5f, top = wide ? 0.5f : 0f;
                for (int i = 0; i < 2 * columns - 1; i++)
                {
                    float x = i * 0.5f;
                    bool up = (i % 2 == 0) == wide;
                    AddFace(up
                        ? new List<P> { new P(x, y), new P(x + 1, y), new P(x + 0.5f, y + height) }
                        : new List<P> { new P(x + 0.5f, y), new P(x + 1, y + height), new P(x, y + height) });
                }
            }
        }

        private void Squares(int n)
        {
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                    AddFace(new List<P> { new P(x, y), new P(x + 1, y), new P(x + 1, y + 1), new P(x, y + 1) });
        }

        /// <summary>Waben mit Spitze nach oben, jede zweite Reihe um eine halbe Wabe versetzt.</summary>
        private void Honeycomb(int columns, int rows)
        {
            float r = 1f / (float)Math.Sqrt(3); // Breite einer Wabe = 1
            for (int row = 0; row < rows; row++)
                for (int col = 0; col < columns; col++)
                {
                    float x = col + (row % 2) * 0.5f, y = row * 1.5f * r;
                    var points = new List<P>();
                    for (int i = 0; i < 6; i++)
                    {
                        double a = Math.PI / 180 * (60 * i + 30);
                        points.Add(new P(x + r * (float)Math.Cos(a), y + r * (float)Math.Sin(a)));
                    }
                    AddFace(points);
                }
        }

        /// <summary>
        /// Cairo-Fünfecke: Im Schachbrett liegt in jedem Quadrat abwechselnd ein kurzer waagrechter oder senkrechter
        /// Steg, dessen Enden zu den Ecken des Quadrats führen. Um jede innere Quadratkante entsteht so ein Fünfeck.
        /// </summary>
        private void Cairo(int w, int h)
        {
            const float t = 0.2743f; // (√7 − 1) / 6: alle fünf Seiten gleich lang
            P[] Bar(int i, int j)
            {
                float cx = i + 0.5f, cy = j + 0.5f;
                return ((i + j) & 1) == 0
                    ? new[] { new P(cx - t, cy), new P(cx + t, cy) }
                    : new[] { new P(cx, cy - t), new P(cx, cy + t) };
            }
            for (int i = 0; i < w; i++)
                for (int j = 0; j < h; j++)
                {
                    bool flat = ((i + j) & 1) == 0;
                    if (i + 1 < w)
                    {
                        // senkrechte Quadratkante zwischen (i,j) und (i+1,j)
                        P lo = new P(i + 1, j), hi = new P(i + 1, j + 1);
                        P[] l = Bar(i, j), r = Bar(i + 1, j);
                        AddFace(flat ? new List<P> { lo, r[0], r[1], hi, l[1] } : new List<P> { lo, r[0], hi, l[1], l[0] });
                    }
                    if (j + 1 < h)
                    {
                        // waagrechte Quadratkante zwischen (i,j) und (i,j+1)
                        P lo = new P(i, j + 1), hi = new P(i + 1, j + 1);
                        P[] d = Bar(i, j), u = Bar(i, j + 1);
                        AddFace(flat ? new List<P> { lo, d[0], d[1], hi, u[0] } : new List<P> { lo, d[1], hi, u[1], u[0] });
                    }
                }
        }

        /// <summary>Sechsecke (Seite 1), die sich an den Ecken berühren; dazwischen Dreiecke.</summary>
        private void Kagome(int columns, int rows)
        {
            float h = (float)Math.Sqrt(3);
            var at = new Dictionary<(int, int), P>();
            for (int r = 0; r < rows; r++)
                for (int c = 0; c < columns; c++)
                {
                    int q = c - r / 2;
                    at[(q, r)] = new P(2 * q + r, h * r);
                }
            foreach (var p in at.Values)
            {
                var points = new List<P>();
                for (int i = 0; i < 6; i++)
                {
                    double a = Math.PI / 3 * i;
                    points.Add(new P(p.X + (float)Math.Cos(a), p.Y + (float)Math.Sin(a)));
                }
                AddFace(points);
            }
            P Mid(P a, P b) => new P((a.X + b.X) / 2, (a.Y + b.Y) / 2);
            foreach (var kv in at)
            {
                var (q, r) = kv.Key;
                foreach (var (b, c) in new[] { ((q + 1, r), (q, r + 1)), ((q + 1, r), (q + 1, r - 1)) })
                    if (at.TryGetValue(b, out var pb) && at.TryGetValue(c, out var pc))
                        AddFace(new List<P> { Mid(kv.Value, pb), Mid(pb, pc), Mid(pc, kv.Value) });
            }
        }

        /// <summary>Jede Wabe in sechs Drachen: Mitte, Seitenmitte, Ecke, Seitenmitte.</summary>
        private void Kites(int columns, int rows)
        {
            float r = 1f / (float)Math.Sqrt(3);
            for (int row = 0; row < rows; row++)
                for (int col = 0; col < columns; col++)
                {
                    float x = col + (row % 2) * 0.5f, y = row * 1.5f * r;
                    P Corner(int i) { double a = Math.PI / 180 * (60 * i + 30); return new P(x + r * (float)Math.Cos(a), y + r * (float)Math.Sin(a)); }
                    P Mid(int i) { P a = Corner(i), b = Corner(i + 1); return new P((a.X + b.X) / 2, (a.Y + b.Y) / 2); }
                    for (int i = 0; i < 6; i++)
                    {
                        var corner = Corner(i);
                        AddFace(new List<P> { new P(x, y), Mid(i + 5), corner, Mid(i) });
                        // Mitte des Inkreises statt Mittel der Ecken: dort steht die Zahl am freiesten
                        const float at = 0.634f;
                        Faces[Faces.Count - 1].Center = new P(x + (corner.X - x) * at, y + (corner.Y - y) * at);
                    }
                }
        }

        /// <summary>
        /// Stupsquadrate: Quadrate im Schachbrett, abwechselnd um 15° nach links und rechts gedreht; die rautenförmigen
        /// Lücken füllen je zwei gleichseitige Dreiecke.
        /// </summary>
        private void Snub(int n)
        {
            double s = (Math.Sqrt(3) + 1) / (2 * Math.Sqrt(2));
            var squares = new Dictionary<(int, int), P[]>();
            for (int i = 0; i < n; i++)
                for (int j = 0; j < n; j++)
                {
                    if (((i + j) & 1) != 0) continue;
                    var q = new P[4];
                    for (int k = 0; k < 4; k++)
                    {
                        double a = (45 + (i % 2 == 0 ? 15 : -15) + 90 * k) * Math.PI / 180;
                        q[k] = new P((float)(i * s + Math.Cos(a) / Math.Sqrt(2)), (float)(j * s + Math.Sin(a) / Math.Sqrt(2)));
                    }
                    squares[(i, j)] = q;
                    AddFace(new List<P>(q));
                }
            double D(P a, P b) => Math.Sqrt((a.X - b.X) * (a.X - b.X) + (a.Y - b.Y) * (a.Y - b.Y));
            for (int i = 0; i < n; i++)
                for (int j = 0; j < n; j++)
                {
                    if (((i + j) & 1) == 0) continue;
                    var c = new P((float)(i * s), (float)(j * s));
                    // Ecken der Lücke: zwei nahe (kurze Diagonale) und bis zu zwei ferne
                    var near = new List<P>();
                    var far = new List<P>();
                    foreach (var key in new[] { (i + 1, j), (i, j + 1), (i - 1, j), (i, j - 1) })
                        if (squares.TryGetValue(key, out var q))
                            foreach (var v in q)
                            {
                                double d = D(v, c);
                                var list = d < 0.6 ? near : d < 0.9 ? far : null;
                                if (list != null && !list.Exists(w => D(v, w) < 0.01)) list.Add(v);
                            }
                    if (near.Count == 2)
                        foreach (var f in far) AddFace(new List<P> { near[0], near[1], f });
                }
        }

        private int Vertex(P p)
        {
            var key = ((int)Math.Round(p.X * 1000), (int)Math.Round(p.Y * 1000));
            if (_vertexAt.TryGetValue(key, out int v)) return v;
            Vertices.Add(p);
            return _vertexAt[key] = Vertices.Count - 1;
        }

        private void AddFace(List<P> points)
        {
            int face = Faces.Count, n = points.Count;
            var f = new Face { Vertices = new int[n], Edges = new int[n] };
            float x = 0, y = 0;
            for (int i = 0; i < n; i++)
            {
                f.Vertices[i] = Vertex(points[i]);
                x += points[i].X;
                y += points[i].Y;
            }
            f.Center = new P(x / n, y / n);
            for (int i = 0; i < n; i++)
            {
                int a = f.Vertices[i], b = f.Vertices[(i + 1) % n];
                var key = a < b ? (a, b) : (b, a);
                if (!_edgeAt.TryGetValue(key, out int e))
                {
                    _edgeAt[key] = e = Edges.Count;
                    Edges.Add(new Edge { A = key.Item1, B = key.Item2, Left = face });
                }
                else Edges[e].Right = face;
                f.Edges[i] = e;
            }
            Faces.Add(f);
        }

        /// <summary>Auf die Mitte schieben und die Nachbarschaft der Ecken aufbauen.</summary>
        private void Finish()
        {
            float minX = float.MaxValue, maxX = float.MinValue, minY = float.MaxValue, maxY = float.MinValue;
            foreach (var p in Vertices)
            {
                minX = Math.Min(minX, p.X); maxX = Math.Max(maxX, p.X);
                minY = Math.Min(minY, p.Y); maxY = Math.Max(maxY, p.Y);
            }
            Width = maxX - minX;
            Height = maxY - minY;
            float cx = (minX + maxX) / 2, cy = (minY + maxY) / 2;
            for (int i = 0; i < Vertices.Count; i++) Vertices[i] = new P(Vertices[i].X - cx, Vertices[i].Y - cy);
            foreach (var f in Faces) f.Center = new P(f.Center.X - cx, f.Center.Y - cy);
            var lists = new List<int>[Vertices.Count];
            for (int i = 0; i < lists.Length; i++) lists[i] = new List<int>();
            for (int e = 0; e < Edges.Count; e++)
            {
                lists[Edges[e].A].Add(e);
                lists[Edges[e].B].Add(e);
            }
            VertexEdges = new int[lists.Length][];
            for (int i = 0; i < lists.Length; i++) VertexEdges[i] = lists[i].ToArray();

            // Nachbarn: über eine gemeinsame Wand; Sechsecke im Korbgeflecht schon über eine Ecke
            Near = new int[Faces.Count][];
            for (int f = 0; f < Faces.Count; f++)
            {
                var near = new List<int>();
                for (int o = 0; o < Faces.Count; o++)
                {
                    if (o == f || !Numbered(f) || !Numbered(o)) continue;
                    var mine = Shape == Shape.Kagome ? Faces[f].Vertices : Faces[f].Edges;
                    var theirs = Shape == Shape.Kagome ? Faces[o].Vertices : Faces[o].Edges;
                    if (Array.Exists(mine, x => Array.IndexOf(theirs, x) >= 0)) near.Add(o);
                }
                Near[f] = near.ToArray();
            }
        }
    }
}
