using System.Collections.Generic;
using SnakePuzzle.Sim;
using UnityEngine;

namespace SnakePuzzle.View
{
    /// <summary>Das Rätsel in 3D: Felder, Zahlen, Wände samt Rupf-Animationen, Lösungsschein.</summary>
    public sealed class BoardView
    {
        /// <summary>Höhe, in der der Stab die Wände trifft.</summary>
        public const float AimHeight = 0.22f;
        
        public readonly Transform Root;
        public readonly Board Board;
        public readonly Theme Theme;
        /// <summary>Spieleinheiten je Grid-Einheit und Dicke der Wände.</summary>
        public readonly float Scale, K;

        private sealed class Wall
        {
            public Transform Node;
            public MeshFilter Filter;
            public Mesh Full, Foundation;
            public Vector3 Home;
            public Quaternion Turn;
            public float Length, Wobble, Drop, Shown = 1f;
        }

        private sealed class Flyer { public Transform Node; public Vector3 Velocity, Spin; public float Age; }

        private readonly Wall[] _walls;
        // je Feld eine oder (Zwillinge) zwei Zahlen; bei Zwillingen zeigt ein roter Punkt „zu wenige“
        private readonly TextMesh[,] _numbers;
        private readonly bool[,] _red;
        private readonly Transform[,] _warnings;
        private readonly Transform[] _holders;
        private readonly bool[] _shownRemoved;
        private readonly Mesh[,] _painted;
        /// <summary>Farben der Zwillinge: 1 blau, 2 pink.</summary>
        public static readonly Color[] SnakeColors = { Color.clear, Art.Hex(0x1f6bff), Art.Hex(0xd0127a) };
        private readonly List<Flyer> _flyers = new List<Flyer>();
        private readonly Material _glowMaterial;
        private readonly Transform _solution, _hoverA, _hoverB, _posts;
        private int _grabbed = -1;
        // Orientierungshilfe je Spieler: leuchtender Wandzug, neu gebaut nur bei anderer Wand oder neuem Stand
        private readonly Transform[] _traces = new Transform[2];
        private readonly (int, int)[] _traced = new (int, int)[2];
        private readonly int[] _traceLength = new int[2];
        private Material _traceMaterial;
        private int _version;
        private float _time, _finale = -1;

        public Vector3 World(P p) => Root.TransformPoint(new Vector3(p.X * Scale, 0, p.Y * Scale));
        public Vector3 Local(int vertex)
        {
            var p = Board.Puzzle.Grid.Vertices[vertex];
            return new Vector3(p.X * Scale, 0, p.Y * Scale);
        }

        public BoardView(Transform parent, Board board, Theme theme)
        {
            Board = board;
            Theme = theme;
            var puzzle = board.Puzzle;
            var grid = puzzle.Grid;
            Root = Art.Node("Brett", parent);
            // Die kleinen Drachenbretter dürfen stärker vergrößert werden, sonst bleibt die halbe Fläche leer.
            Scale = Mathf.Min(12f / grid.Width, 10.6f / grid.Height, grid.Shape == Shape.Kite ? 4.5f : 2.3f);
            // Die Drachen haben kurze Wände: schlanke Ausführung
            K = grid.Shape == Shape.Kite ? 0.8f : Mathf.Clamp(Scale / 1.6f, 0.8f, 1.15f);

            var floor = new MeshBuilder { Grain = theme.Ground };
            var discs = new MeshBuilder { Grain = Grain.Plain };
            var random = new System.Random(puzzle.Seed);
            // Die Sechsecke im Korbgeflecht sind doppelt so breit wie die Waben.
            bool wide = grid.Shape == Shape.Kagome;
            // Drachen: auf dem riesigen Feld so geräumig wie dort die Fünfecke, auf kleineren Zahlen bis 1,4-mal so groß.
            float room = grid.Shape == Shape.Kite ? 1.08f * Mathf.Clamp(Scale / 2.18f, 1f, 1.4f) / Scale : wide ? 1.5f : grid.Shape == Shape.Triangle ? 0.74f : grid.Shape == Shape.Cairo ? 0.92f : 1f;
            _numbers = new TextMesh[grid.Faces.Count, 2];
            _red = new bool[grid.Faces.Count, 2];
            _warnings = new Transform[grid.Faces.Count, 2];
            _holders = new Transform[grid.Faces.Count];
            var dot = puzzle.Twin ? new MeshBuilder { Grain = Grain.Plain }.Ring(Vector3.zero, 0, 0.125f * Scale * room, Art.Hex(0xe8141c), Art.Hex(0xe8141c), 20).Build() : null;
            for (int f = 0; f < grid.Faces.Count; f++)
            {
                var face = grid.Faces[f];
                var points = new Vector2[face.Vertices.Length];
                var center = new Vector2(face.Center.X, face.Center.Y) * Scale;
                for (int i = 0; i < points.Length; i++)
                {
                    var p = grid.Vertices[face.Vertices[i]];
                    points[i] = new Vector2(p.X, p.Y) * Scale;
                }
                floor.Polygon(points, 0.02f, Color.Lerp(theme.CellA, theme.CellB, (float)random.NextDouble()));
                int first = puzzle.Clues[f], second = puzzle.Twin ? puzzle.Clues2[f] : -1;
                if (first < 0 && second < 0) continue;
                // Ein Dreieck mit nur einer Farbe: eine kleine Zahl in der Mitte.
                bool single = puzzle.Twin && (first < 0 || second < 0);
                // Stupsquadrate: die Dreiecke sind kleiner als die Quadrate.
                float own = grid.Shape == Shape.Snub && face.Vertices.Length == 3 ? 0.74f : room;
                // Die Zahl bekommt eine helle Scheibe, damit sie sich auf jedem Untergrund liest.
                discs.Ring(new Vector3(center.x, 0.035f, center.y), 0, (single ? 0.23f : puzzle.Twin ? 0.29f : 0.24f) * Scale * (single ? 1f : own), theme.Disc, theme.Disc, 24);
                var holder = _holders[f] = Art.Node("Zahl", Root, new Vector3(center.x, 0.06f, center.y));
                for (int k = 0; k < (puzzle.Twin ? 2 : 1); k++)
                {
                    int clue = k == 0 ? first : second;
                    if (clue < 0) continue;
                    var at = puzzle.Twin && !single ? new Vector3((k == 0 ? -0.13f : 0.13f) * Scale * own, 0, 0) : Vector3.zero;
                    float height = single ? 0.44f * Scale : (puzzle.Twin ? 0.33f : 0.4f) * Scale * (wide ? 1.4f : Mathf.Min(1f, own * 1.08f));
                    _numbers[f, k] = Art.Label(holder, clue.ToString(), height, puzzle.Twin ? SnakeColors[k + 1] : theme.Number, at);
                    _numbers[f, k].transform.localRotation = Quaternion.Euler(90, 0, 0);
                    if (!puzzle.Twin) continue;
                    _warnings[f, k] = Art.Part("Warnung", holder, dot, at + Vector3.down * 0.012f);
                    if (single) _warnings[f, k].localScale = Vector3.one * (1f / room);
                    _warnings[f, k].gameObject.SetActive(false);
                }
            }
            Art.Part("Felder", Root, floor.Build());
            Art.Part("Scheiben", Root, discs.Build());

            var posts = new MeshBuilder();
            for (int v = 0; v < grid.Vertices.Count; v++) theme.Knob(posts, Local(v), K);
            _posts = Art.Part("Pfosten", Root, posts.Build());

            _glowMaterial = new Material(Art.Glow);
            var meshes = new Dictionary<(int, int), Mesh>();
            var bases = new Dictionary<int, Mesh>();
            var paint = new Dictionary<(int, int), Mesh>();
            _painted = new Mesh[grid.Edges.Count, 3];
            _shownRemoved = new bool[grid.Edges.Count];
            _walls = new Wall[grid.Edges.Count];
            for (int e = 0; e < _walls.Length; e++)
            {
                Vector3 a = Local(grid.Edges[e].A), b = Local(grid.Edges[e].B);
                float length = (b - a).magnitude;
                var key = (Mathf.RoundToInt(length * 100), random.Next(3));
                if (!meshes.TryGetValue(key, out var mesh)) meshes[key] = mesh = theme.Wall3D(length, K, key.Item2);
                if (!bases.TryGetValue(key.Item1, out var foundation)) bases[key.Item1] = foundation = Foundation(length, K);
                for (int c = 1; c <= (puzzle.Twin ? 2 : 1); c++)
                {
                    if (!paint.TryGetValue((key.Item1, c), out var painted)) paint[(key.Item1, c)] = painted = Painted(length, K, SnakeColors[c]);
                    _painted[e, c] = painted;
                }
                var wall = new Wall
                {
                    Home = (a + b) / 2,
                    // Nur um die Hochachse: FromToRotation stellt Wände, die genau nach -x laufen, auf den Kopf.
                    Turn = Quaternion.Euler(0, -Mathf.Atan2(b.z - a.z, b.x - a.x) * Mathf.Rad2Deg, 0),
                    Length = length
                };
                wall.Node = Art.Part("Wand", Root, mesh, wall.Home);
                wall.Node.localRotation = wall.Turn;
                wall.Filter = wall.Node.GetComponent<MeshFilter>();
                wall.Full = mesh;
                wall.Foundation = foundation;
                _walls[e] = wall;
            }

            _solution = Art.Node("Lösung", Root);
            var glow = new MeshBuilder();
            for (int e = 0; e < _walls.Length; e++)
            {
                if (!puzzle.Solution[e]) continue;
                Vector3 a = Local(grid.Edges[e].A) + Vector3.up * 0.52f * K, b = Local(grid.Edges[e].B) + Vector3.up * 0.52f * K;
                var shine = Art.Hex(0xffc400, 0.85f);
                if (puzzle.Twin) { shine = SnakeColors[puzzle.Color[e]]; shine.a = 0.9f; }
                glow.Tube(a, b, 0.075f * K, 0.075f * K, shine, 8, false).Ball(a, 0.085f * K, puzzle.Twin ? shine : Art.Hex(0xfff2a0, 0.8f), 8);
            }
            Art.Attach(_solution, glow.Build(), _glowMaterial);
            _solution.gameObject.SetActive(false);

            _hoverA = Art.Part("Zeiger 1", Root, Shine(Art.Hex(0x66e0ff)), default, Art.Glow);
            _hoverB = Art.Part("Zeiger 2", Root, Shine(Art.Hex(0xff8adf)), default, Art.Glow);
            _hoverA.gameObject.SetActive(false);
            _hoverB.gameObject.SetActive(false);
            Seats.Share(_hoverA, 0);
            Seats.Share(_hoverB, 1);
            Refresh();
        }

        /// <summary>Was von einer ausgerissenen Wand bleibt: eine flache Reihe grauer Grundsteine.</summary>
        private static Mesh Foundation(float length, float k)
        {
            var b = new MeshBuilder { Grain = Grain.Stone };
            float l = length - 0.22f * k;
            int stones = Mathf.Max(3, Mathf.RoundToInt(l / (0.24f * k)));
            for (int i = 0; i < stones; i++)
                b.Box(new Vector3(-l / 2 + l * (i + 0.5f) / stones, 0.04f * k, 0), new Vector3(l / stones - 0.035f, 0.08f * k, (i % 2 == 0 ? 0.14f : 0.12f) * k),
                      i % 2 == 0 ? Art.Hex(0x8d8f97) : Art.Hex(0xa2a4ac));
            return b.Build();
        }

        /// <summary>Eine gefärbte Wand: ganz in der Farbe ihrer Schlange, mit hellen Tupfen.</summary>
        private static Mesh Painted(float length, float k, Color color)
        {
            var b = new MeshBuilder { Grain = Grain.Plain };
            float l = length - 0.2f * k;
            b.Box(new Vector3(0, 0.21f * k, 0), new Vector3(l, 0.42f * k, 0.2f * k), color);
            int dots = Mathf.Max(2, Mathf.RoundToInt(l / (0.3f * k)));
            for (int i = 0; i < dots; i++)
                b.Ball(new Vector3(-l / 2 + l * (i + 0.5f) / dots, 0.42f * k, 0), 0.06f * k, Color.Lerp(color, Color.white, 0.6f), 8);
            return b.Build();
        }

        /// <summary>Für den Selbsttest: keine Wand steht schief oder unter dem Boden.</summary>
        public bool Upright => System.Array.TrueForAll(_walls, w => (w.Turn * Vector3.up).y > 0.999f);

        private static Mesh Shine(Color c) =>
            new MeshBuilder().Box(Vector3.zero, new Vector3(1, 0.035f, 0.3f), new Color(c.r, c.g, c.b, 0.75f)).Build();

        public bool SolutionShown
        {
            get => _solution.gameObject.activeSelf;
            set => _solution.gameObject.SetActive(value);
        }

        /// <summary>Zahlen in Leserichtung des Sitzenden drehen.</summary>
        public void Face(float yaw)
        {
            foreach (var holder in _holders)
                if (holder) holder.rotation = Quaternion.Euler(0, yaw, 0);
        }

        public bool IsRed(int face, int snake = 1) => _red[face, snake - 1];

        /// <summary>Die Wand, die einem Weltpunkt auf Zielhöhe am nächsten liegt, oder -1.</summary>
        public int Nearest(Vector3 world)
        {
            var p = Root.InverseTransformPoint(world);
            p.y = 0;
            int best = -1;
            float bestDistance = Mathf.Min(0.36f * Scale, 0.85f);
            for (int e = 0; e < _walls.Length; e++)
            {
                var edge = Board.Puzzle.Grid.Edges[e];
                Vector3 a = Local(edge.A), ab = Local(edge.B) - a;
                float t = Mathf.Clamp(Vector3.Dot(p - a, ab) / ab.sqrMagnitude, 0.12f, 0.88f);
                float d = (p - a - ab * t).magnitude;
                if (d < bestDistance) { bestDistance = d; best = e; }
            }
            return best;
        }

        /// <summary>Den Wandzug durch die Wand aufleuchten lassen; -1 löscht ihn.</summary>
        public void Trace(int player, int edge)
        {
            bool on = edge >= 0 && !Board.Removed[edge];
            if (_traces[player]) _traces[player].gameObject.SetActive(on);
            if (!on || _traces[player] && _traced[player] == (edge, _version)) return;
            _traced[player] = (edge, _version);
            var path = Board.Path(edge);
            _traceLength[player] = path.Count;
            // bei den Zwillingen andere Farben als die der Schlangen
            var color = Board.Puzzle.Twin ? (player == 0 ? Art.Hex(0xffc400, 0.9f) : Art.Hex(0x00c8b0, 0.9f))
                : player == 0 ? Art.Hex(0xff1fb4, 0.9f) : Art.Hex(0x2458ff, 0.9f);
            var glow = new MeshBuilder();
            foreach (int e in path)
            {
                var wall = Board.Puzzle.Grid.Edges[e];
                Vector3 a = Local(wall.A) + Vector3.up * 0.5f * K, b = Local(wall.B) + Vector3.up * 0.5f * K;
                glow.Tube(a, b, 0.095f * K, 0.095f * K, color, 8, false).Ball(a, 0.12f * K, color, 8).Ball(b, 0.12f * K, color, 8);
            }
            if (!_traces[player])
            {
                if (!_traceMaterial) _traceMaterial = new Material(Art.Glow);
                _traces[player] = Art.Node("Wandzug", Root);
                Art.Attach(_traces[player], glow.Build(), _traceMaterial);
                Seats.Share(_traces[player], player);
                return;
            }
            var filter = _traces[player].GetComponent<MeshFilter>();
            Object.Destroy(filter.sharedMesh);
            filter.sharedMesh = glow.Build();
            Seats.Share(_traces[player], player);
        }

        /// <summary>Wände im leuchtenden Zug eines Spielers (für den Selbsttest).</summary>
        public int TraceLength(int player) => _traces[player] && _traces[player].gameObject.activeSelf ? _traceLength[player] : 0;

        public void Hover(int player, int edge)
        {
            var bar = player == 0 ? _hoverA : _hoverB;
            bar.gameObject.SetActive(edge >= 0);
            if (edge < 0) return;
            var w = _walls[edge];
            bar.localPosition = w.Home + Vector3.up * (Board.Removed[edge] ? 0.12f : 0.46f * K);
            bar.localRotation = w.Turn;
            bar.localScale = new Vector3(w.Length * 0.9f, 1, 1f + 0.15f * Mathf.Sin(_time * 8f));
        }

        /// <summary>Die gepackte Wand folgt dem Zug: <paramref name="drag"/> in Welteinheiten, 0..1 gespannt.</summary>
        public void Stretch(int edge, Vector3 drag, float tension)
        {
            _grabbed = edge;
            var w = _walls[edge];
            var d = Root.InverseTransformVector(drag);
            d.y = 0;
            d = Vector3.ClampMagnitude(d, 1.1f);
            float shake = tension >= 1f ? Mathf.Sin(_time * 55f) * 0.04f : 0f;
            w.Node.localPosition = w.Home + d * 0.55f + Vector3.up * (0.65f * tension) + new Vector3(shake, 0, -shake);
            w.Node.localRotation = Quaternion.AngleAxis(Mathf.Sin(_time * 30f) * 6f * tension, Vector3.up) * w.Turn;
            w.Node.localScale = new Vector3(1 + 0.22f * tension, 1 - 0.18f * tension, 1 - 0.18f * tension);
        }

        /// <summary>Losgelassen, ohne zu reißen: zurückschnappen.</summary>
        public void Snap(int edge)
        {
            _grabbed = -1;
            _walls[edge].Wobble = 1f;
        }

        public void Release() => _grabbed = -1;

        /// <summary>Darstellung nach einer Änderung im Spielstand nachziehen; <paramref name="edge"/> fliegt oder fällt.</summary>
        public void Changed(int edge, Vector3 pull)
        {
            var w = _walls[edge];
            bool was = _shownRemoved[edge];
            // Nur gefärbt: nichts fliegt oder fällt
            if (was == Board.Removed[edge]) { Refresh(); return; }
            if (Board.Removed[edge])
            {
                var copy = Object.Instantiate(w.Node.gameObject, Root).transform;
                var dir = Root.InverseTransformVector(pull);
                dir.y = 0;
                dir = dir.sqrMagnitude > 0.01f ? dir.normalized : Vector3.forward;
                _flyers.Add(new Flyer
                {
                    Node = copy,
                    Velocity = dir * 3.5f + Vector3.up * 5f,
                    Spin = new Vector3(Random.Range(-500f, 500f), Random.Range(-500f, 500f), Random.Range(-500f, 500f))
                });
            }
            else w.Drop = 1f;
            w.Node.localPosition = w.Home;
            w.Node.localRotation = w.Turn;
            w.Node.localScale = Vector3.one;
            Refresh();
        }

        private void Refresh()
        {
            _version++;
            for (int e = 0; e < _walls.Length; e++)
            {
                var mesh = Board.Removed[e] ? _walls[e].Foundation : Board.Color[e] > 0 ? _painted[e, Board.Color[e]] : _walls[e].Full;
                if (_walls[e].Filter.sharedMesh != mesh) _walls[e].Filter.sharedMesh = mesh;
                _shownRemoved[e] = Board.Removed[e];
            }
            for (int f = 0; f < _holders.Length; f++)
                for (int k = 0; k < 2; k++)
                {
                    var number = _numbers[f, k];
                    if (!number) continue;
                    _red[f, k] = Board.TooFew(f, k + 1);
                    bool twin = Board.Puzzle.Twin;
                    number.color = twin ? (_red[f, k] ? Color.white : SnakeColors[k + 1]) : _red[f, k] ? Art.Hex(0xe8141c) : Theme.Number;
                    number.transform.localScale = Vector3.one;
                    if (twin) _warnings[f, k].gameObject.SetActive(_red[f, k]);
                }
        }

        /// <summary>Gelöst: die Grundmauern verschwinden, die Schlangenwände sinken zum Weg ab.</summary>
        public void StartFinale()
        {
            _finale = 0;
            SolutionShown = false;
            Hover(0, -1);
            Hover(1, -1);
            Trace(0, -1);
            Trace(1, -1);
        }

        public void Update(float dt)
        {
            _time += dt;
            if (_traceMaterial) _traceMaterial.SetColor("_Color", new Color(1, 1, 1, 0.75f + 0.25f * Mathf.Sin(_time * 7f)));
            if (_solution.gameObject.activeSelf)
                _glowMaterial.SetColor("_Color", new Color(1, 1, 1, 0.65f + 0.35f * Mathf.Sin(_time * 5f)));

            for (int f = 0; f < _holders.Length; f++)
                for (int k = 0; k < 2; k++)
                    if (_red[f, k]) _numbers[f, k].transform.localScale = Vector3.one * (1f + 0.12f * Mathf.Sin(_time * 7f));

            for (int e = 0; e < _walls.Length; e++)
            {
                var w = _walls[e];
                if (w.Wobble > 0 && e != _grabbed)
                {
                    w.Wobble = Mathf.Max(0, w.Wobble - dt * 2.2f);
                    float s = Mathf.Sin(w.Wobble * 22f) * w.Wobble;
                    w.Node.localPosition = w.Home + Vector3.up * Mathf.Abs(s) * 0.25f;
                    w.Node.localRotation = Quaternion.AngleAxis(s * 14f, Vector3.up) * w.Turn;
                    w.Node.localScale = Vector3.one;
                }
                if (w.Drop > 0)
                {
                    w.Drop = Mathf.Max(0, w.Drop - dt * 2.6f);
                    float u = 1 - w.Drop;
                    w.Node.localPosition = w.Home + Vector3.up * (u < 0.65f ? 1.4f * (1 - u / 0.65f * (u / 0.65f)) : Mathf.Sin((u - 0.65f) / 0.35f * Mathf.PI) * 0.16f);
                }
            }

            for (int i = _flyers.Count - 1; i >= 0; i--)
            {
                var f = _flyers[i];
                f.Age += dt;
                f.Velocity += Vector3.down * 13f * dt;
                f.Node.localPosition += f.Velocity * dt;
                f.Node.Rotate(f.Spin * dt, Space.Self);
                f.Node.localScale = Vector3.one * Mathf.Clamp01(1.6f - f.Age * 1.7f);
                if (f.Age < 0.95f) continue;
                Object.Destroy(f.Node.gameObject);
                _flyers.RemoveAt(i);
            }

            if (_finale < 0) return;
            _finale += dt;
            float fade = Mathf.Clamp01(_finale / 1.2f);
            for (int e = 0; e < _walls.Length; e++)
                _walls[e].Node.localScale = Board.Removed[e]
                    ? new Vector3(1 - fade, 1 - fade, 1 - fade)
                    : new Vector3(1, Mathf.Lerp(1, 0.22f, fade), 1);
            _posts.localScale = new Vector3(1, Mathf.Lerp(1, 0.25f, fade), 1);
        }

        public void Destroy()
        {
            Object.Destroy(Root.gameObject);
            Object.Destroy(_glowMaterial);
            if (_traceMaterial) Object.Destroy(_traceMaterial);
        }
    }
}
