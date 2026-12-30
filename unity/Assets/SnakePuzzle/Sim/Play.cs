using System.Collections.Generic;

namespace SnakePuzzle.Sim
{
    /// <summary>Spielstand: welche Wände ausgerissen sind, samt beliebig tiefem Zurück und Vor.</summary>
    public sealed class Board
    {
        public readonly Puzzle Puzzle;
        public readonly bool[] Removed;
        private readonly Stack<int> _undo = new Stack<int>(), _redo = new Stack<int>();

        public Board(Puzzle puzzle)
        {
            Puzzle = puzzle;
            Removed = new bool[puzzle.Grid.Edges.Count];
        }

        public bool CanUndo => _undo.Count > 0;
        public bool CanRedo => _redo.Count > 0;

        /// <summary>Wand ausreißen oder wieder einsetzen.</summary>
        public void Toggle(int edge)
        {
            Removed[edge] = !Removed[edge];
            _undo.Push(edge);
            _redo.Clear();
        }

        /// <summary>Liefert die betroffene Wand oder -1.</summary>
        public int Undo() => Step(_undo, _redo);
        public int Redo() => Step(_redo, _undo);

        private int Step(Stack<int> from, Stack<int> to)
        {
            if (from.Count == 0) return -1;
            int edge = from.Pop();
            Removed[edge] = !Removed[edge];
            to.Push(edge);
            return edge;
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

        /// <summary>Weniger Wände, als die Zahl verlangt.</summary>
        public bool TooFew(int face) => Puzzle.Clues[face] >= 0 && Standing(face) < Puzzle.Clues[face];

        /// <summary>Genau die Schlange steht noch.</summary>
        public bool Solved
        {
            get
            {
                for (int e = 0; e < Removed.Length; e++)
                    if (Removed[e] == Puzzle.Solution[e]) return false;
                return true;
            }
        }
    }
}
