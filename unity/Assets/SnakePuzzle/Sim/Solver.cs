using System.Collections.Generic;

namespace SnakePuzzle.Sim
{
    /// <summary>
    /// Löst nur durch Folgern: Zahlenregel, Eckenregel, keine vorzeitig geschlossene Schleife und eine Stufe
    /// „Annehmen und Widerspruch finden“. Bestimmt das alle Kanten, ist die Lösung damit auch eindeutig.
    /// </summary>
    public sealed class Solver
    {
        private const sbyte On = 1, Off = -1, Open = 0;

        private readonly Grid _g;
        private readonly int[] _clues;
        private readonly sbyte[] _state;
        private readonly int[] _faceOn, _faceOpen, _nodeOn, _nodeOpen;
        private readonly int[] _trail;
        private int _count, _head, _onCount;
        private bool _failed;

        public Solver(Grid grid, int[] clues)
        {
            _g = grid;
            _clues = clues;
            _state = new sbyte[grid.Edges.Count];
            _trail = new int[grid.Edges.Count];
            _faceOn = new int[grid.Faces.Count];
            _faceOpen = new int[grid.Faces.Count];
            _nodeOn = new int[grid.Vertices.Count];
            _nodeOpen = new int[grid.Vertices.Count];
            for (int f = 0; f < grid.Faces.Count; f++) _faceOpen[f] = grid.Faces[f].Edges.Length;
            for (int v = 0; v < grid.Vertices.Count; v++) _nodeOpen[v] = grid.VertexEdges[v].Length;
        }

        /// <summary>True, wenn das Folgern alle Kanten bestimmt; <paramref name="solution"/> nennt die Schlange.</summary>
        public static bool Solve(Grid grid, int[] clues, out bool[] solution)
        {
            var s = new Solver(grid, clues);
            solution = null;
            if (!s.Run()) return false;
            solution = new bool[grid.Edges.Count];
            for (int e = 0; e < solution.Length; e++) solution[e] = s._state[e] == On;
            return true;
        }

        private bool Run()
        {
            for (int f = 0; f < _g.Faces.Count; f++) CheckFace(f);
            for (int v = 0; v < _g.Vertices.Count; v++) CheckNode(v);
            if (!Propagate()) return false;
            bool progress = true;
            while (progress && _count < _state.Length)
            {
                progress = false;
                for (int e = 0; e < _state.Length && _count < _state.Length; e++)
                {
                    if (_state[e] != Open || !Interesting(e)) continue;
                    sbyte forced = !Try(e, On) ? Off : !Try(e, Off) ? On : Open;
                    if (forced == Open) continue;
                    Set(e, forced);
                    if (!Propagate()) return false;
                    progress = true;
                }
            }
            return _count == _state.Length && _onCount > 0;
        }

        /// <summary>Nur Kanten neben schon Bekanntem lohnen die Probe.</summary>
        private bool Interesting(int e)
        {
            var edge = _g.Edges[e];
            return Known(edge.A) || Known(edge.B) || edge.Left >= 0 && _clues[edge.Left] >= 0 || edge.Right >= 0 && _clues[edge.Right] >= 0;
        }

        private bool Known(int v) => _nodeOpen[v] < _g.VertexEdges[v].Length;

        private bool Try(int e, sbyte value)
        {
            int mark = _count;
            Set(e, value);
            bool ok = Propagate();
            Undo(mark);
            return ok;
        }

        private void Set(int e, sbyte value)
        {
            if (_state[e] == value) return;
            if (_state[e] != Open) { _failed = true; return; }
            _state[e] = value;
            _trail[_count++] = e;
            var edge = _g.Edges[e];
            int on = value == On ? 1 : 0;
            _onCount += on;
            _nodeOpen[edge.A]--; _nodeOpen[edge.B]--;
            _nodeOn[edge.A] += on; _nodeOn[edge.B] += on;
            if (edge.Left >= 0) { _faceOpen[edge.Left]--; _faceOn[edge.Left] += on; }
            if (edge.Right >= 0) { _faceOpen[edge.Right]--; _faceOn[edge.Right] += on; }
        }

        private void Undo(int mark)
        {
            while (_count > mark)
            {
                int e = _trail[--_count];
                var edge = _g.Edges[e];
                int on = _state[e] == On ? 1 : 0;
                _state[e] = Open;
                _onCount -= on;
                _nodeOpen[edge.A]++; _nodeOpen[edge.B]++;
                _nodeOn[edge.A] -= on; _nodeOn[edge.B] -= on;
                if (edge.Left >= 0) { _faceOpen[edge.Left]++; _faceOn[edge.Left] -= on; }
                if (edge.Right >= 0) { _faceOpen[edge.Right]++; _faceOn[edge.Right] -= on; }
            }
            _head = mark;
            _failed = false;
        }

        private bool Propagate()
        {
            while (!_failed && _head < _count)
            {
                int e = _trail[_head++];
                var edge = _g.Edges[e];
                if (edge.Left >= 0) CheckFace(edge.Left);
                if (edge.Right >= 0) CheckFace(edge.Right);
                CheckNode(edge.A);
                CheckNode(edge.B);
                if (_state[e] == On && !_failed) CheckPath(e);
            }
            return !_failed;
        }

        private void CheckFace(int f)
        {
            int clue = _clues[f];
            if (clue < 0) return;
            int on = _faceOn[f], open = _faceOpen[f];
            if (on > clue || on + open < clue) { _failed = true; return; }
            if (open == 0) return;
            if (on == clue) Fill(_g.Faces[f].Edges, Off);
            else if (on + open == clue) Fill(_g.Faces[f].Edges, On);
        }

        private void CheckNode(int v)
        {
            int on = _nodeOn[v], open = _nodeOpen[v];
            if (on > 2 || on == 1 && open == 0) { _failed = true; return; }
            if (open == 0) return;
            if (on == 2 || on == 0 && open == 1) Fill(_g.VertexEdges[v], Off);
            else if (on == 1 && open == 1) Fill(_g.VertexEdges[v], On);
        }

        private void Fill(int[] edges, sbyte value)
        {
            foreach (int e in edges)
                if (_state[e] == Open) Set(e, value);
        }

        /// <summary>
        /// Den Weg durch die neue Kante ablaufen. Ist er geschlossen, muss er alles sein; ist er offen und fehlt
        /// nur noch eine Kante zum Ring, darf sie nur gesetzt werden, wenn damit alles aufgeht.
        /// </summary>
        private void CheckPath(int e)
        {
            var edge = _g.Edges[e];
            int length = 1, a = Walk(edge.A, e, edge.B, ref length);
            if (_failed) return;
            if (a == edge.B) { Closed(length); return; }
            int b = Walk(edge.B, e, a, ref length);
            if (_failed) return;
            foreach (int k in _g.VertexEdges[a])
            {
                if (_state[k] != Open) continue;
                var other = _g.Edges[k];
                if ((other.A == a ? other.B : other.A) != b) continue;
                if (length != _onCount || !CluesMet(k)) Set(k, Off);
            }
        }

        private int Walk(int v, int from, int stop, ref int length)
        {
            while (v != stop)
            {
                int next = -1;
                foreach (int k in _g.VertexEdges[v])
                    if (k != from && _state[k] == On) { next = k; break; }
                if (next < 0) break;
                from = next;
                var edge = _g.Edges[next];
                v = edge.A == v ? edge.B : edge.A;
                // Eine Ecke mit drei Wänden, die noch nicht geprüft ist, ließe den Lauf sonst ewig kreisen.
                if (++length > _onCount) { _failed = true; break; }
            }
            return v;
        }

        private void Closed(int length)
        {
            if (length != _onCount || !CluesMet(-1)) { _failed = true; return; }
            for (int k = 0; k < _state.Length; k++)
                if (_state[k] == Open) Set(k, Off);
        }

        private bool CluesMet(int extra)
        {
            for (int f = 0; f < _clues.Length; f++)
            {
                if (_clues[f] < 0) continue;
                int on = _faceOn[f];
                if (extra >= 0 && (_g.Edges[extra].Left == f || _g.Edges[extra].Right == f)) on++;
                if (on != _clues[f]) return false;
            }
            return true;
        }
    }
}
