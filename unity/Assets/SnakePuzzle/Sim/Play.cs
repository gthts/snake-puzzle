using System.Collections.Generic;

namespace SnakePuzzle.Sim
{
    /// <summary>Spielstand: welche Wände ausgerissen sind, samt beliebig tiefem Zurück und Vor.</summary>
    public sealed class Board
    {
        public readonly Puzzle Puzzle;
        public readonly bool[] Removed;
        /// <summary>Färbung der Wände: 0 ungefärbt, 1 oder (nur bei den Zwillingen) 2.</summary>
        public readonly int[] Color;
        // Ein Schritt merkt sich den vorigen Zustand aller Wände, die er ändert.
        private readonly Stack<(int edge, bool removed, int color)[]> _undo = new Stack<(int, bool, int)[]>(),
            _redo = new Stack<(int, bool, int)[]>();

        public Board(Puzzle puzzle)
        {
            Puzzle = puzzle;
            Removed = new bool[puzzle.Grid.Edges.Count];
            Color = new int[puzzle.Grid.Edges.Count];
        }

        public bool CanUndo => _undo.Count > 0;
        public bool CanRedo => _redo.Count > 0;

        /// <summary>Wand ausreißen (sie verliert ihre Farbe) oder wieder einsetzen.</summary>
        public void Toggle(int edge)
        {
            _undo.Push(new[] { (edge, Removed[edge], Color[edge]) });
            _redo.Clear();
            Removed[edge] = !Removed[edge];
            Color[edge] = 0;
        }

        /// <summary>Mehrere Wände in einem Schritt färben.</summary>
        public void Paint(IList<int> edges, int color)
        {
            var before = new (int, bool, int)[edges.Count];
            for (int i = 0; i < edges.Count; i++)
            {
                int e = edges[i];
                before[i] = (e, Removed[e], Color[e]);
                Color[e] = color;
            }
            _undo.Push(before);
            _redo.Clear();
        }

        /// <summary>Liefert die betroffenen Wände oder null.</summary>
        public int[] Undo() => Step(_undo, _redo);
        public int[] Redo() => Step(_redo, _undo);

        private int[] Step(Stack<(int edge, bool removed, int color)[]> from, Stack<(int edge, bool removed, int color)[]> to)
        {
            if (from.Count == 0) return null;
            var step = from.Pop();
            var edges = new int[step.Length];
            var back = new (int, bool, int)[step.Length];
            for (int i = 0; i < step.Length; i++)
            {
                var (e, removed, color) = step[i];
                edges[i] = e;
                back[i] = (e, Removed[e], Color[e]);
                Removed[e] = removed;
                Color[e] = color;
            }
            to.Push(back);
            return edges;
        }

        public int Standing(int face)
        {
            int n = 0;
            foreach (int e in Puzzle.Grid.Faces[face].Edges)
                if (!Removed[e]) n++;
            return n;
        }

        /// <summary>
        /// Der Wandzug durch <paramref name="edge"/>: in beide Richtungen weiter, solange an der Ecke genau zwei
        /// Wände stehen. Leer, wenn die Wand ausgerissen ist.
        /// </summary>
        public List<int> Path(int edge)
        {
            var path = new List<int>();
            if (Removed[edge]) return path;
            path.Add(edge);
            var grid = Puzzle.Grid;
            foreach (int end in new[] { grid.Edges[edge].A, grid.Edges[edge].B })
            {
                int v = end, from = edge;
                while (true)
                {
                    int next = -1, degree = 0;
                    foreach (int e in grid.VertexEdges[v])
                    {
                        if (Removed[e]) continue;
                        degree++;
                        if (e != from) next = e;
                    }
                    // Kreuzung oder Sackgasse; oder der Zug hat sich zum Ring geschlossen
                    if (degree != 2 || path.Contains(next)) break;
                    path.Add(next);
                    from = next;
                    v = grid.Edges[next].A == v ? grid.Edges[next].B : grid.Edges[next].A;
                }
            }
            return path;
        }

        /// <summary>
        /// Weniger Wände, als die Zahl verlangt. Bei den Zwillingen zählt je Schlange, was ihre Farbe trägt oder
        /// noch ungefärbt ist; <paramref name="snake"/> ist 1 oder 2.
        /// </summary>
        public bool TooFew(int face, int snake = 1)
        {
            int clue = (snake == 1 ? Puzzle.Clues : Puzzle.Clues2)[face];
            if (clue < 0) return false;
            if (!Puzzle.Twin) return Standing(face) < clue;
            int possible = 0;
            foreach (int e in Puzzle.Grid.Faces[face].Edges)
                if (!Removed[e] && (Color[e] == 0 || Color[e] == snake)) possible++;
            return possible < clue || Standing(face) < Puzzle.Clues[face] + Puzzle.Clues2[face];
        }

        /// <summary>Ein Fehler steht auf dem Brett: eine Schlangenwand fehlt oder eine Wand trägt die falsche Farbe.</summary>
        public bool Wrong
        {
            get
            {
                for (int e = 0; e < Removed.Length; e++)
                    if (Removed[e] ? Puzzle.Solution[e]
                        : Color[e] != 0 && (Puzzle.Twin ? Color[e] != Puzzle.Color[e] : !Puzzle.Solution[e])) return true;
                return false;
            }
        }

        /// <summary>Genau die Schlange steht noch; die Zwillinge auch in den richtigen Farben.</summary>
        public bool Solved
        {
            get
            {
                for (int e = 0; e < Removed.Length; e++)
                    if (Removed[e] == Puzzle.Solution[e] || Puzzle.Twin && !Removed[e] && Color[e] != Puzzle.Color[e]) return false;
                return true;
            }
        }
    }
}
