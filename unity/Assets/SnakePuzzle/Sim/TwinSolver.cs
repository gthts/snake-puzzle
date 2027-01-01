using System;
using System.Collections.Generic;

namespace SnakePuzzle.Sim
{
    /// <summary>
    /// Wie <see cref="Solver"/>, für zwei Schlangen: Je Wand bleiben die Möglichkeiten leer, erste, zweite Schlange
    /// (Bits 1, 2, 4). Gefolgert wird nur, mit einer Stufe „Annehmen und Widerspruch finden“.
    /// </summary>
    public sealed class TwinSolver
    {
        private const int Off = 1, First = 2, Second = 4;

        private readonly Grid _g;
        private readonly int[][] _clues;
        private readonly int[] _dom, _saved, _parent;
        // Zu prüfende Regeln: erst die Felder, dann die Ecken
        private readonly Queue<int> _queue = new Queue<int>();
        private readonly bool[] _queued;
        private bool _failed;

        private TwinSolver(Grid g, int[] first, int[] second)
        {
            _g = g;
            _clues = new[] { first, second };
            _dom = new int[g.Edges.Count];
            _saved = new int[g.Edges.Count];
            _parent = new int[g.Vertices.Count];
            _queued = new bool[g.Faces.Count + g.Vertices.Count];
            for (int e = 0; e < _dom.Length; e++) _dom[e] = Off | First | Second;
        }

        /// <summary>True, wenn das Folgern alle Wände bestimmt; <paramref name="color"/> ist dann 0, 1 oder 2 je Wand.</summary>
        public static bool Solve(Grid g, int[] first, int[] second, out int[] color)
        {
            var s = new TwinSolver(g, first, second);
            color = null;
            if (!s.Run()) return false;
            color = new int[g.Edges.Count];
            for (int e = 0; e < color.Length; e++) color[e] = s._dom[e] == First ? 1 : s._dom[e] == Second ? 2 : 0;
            return true;
        }

        private static bool Single(int d) => d == Off || d == First || d == Second;

        private bool Run()
        {
            for (int i = 0; i < _queued.Length; i++) Push(i);
            if (!Propagate()) return false;
            bool progress = true;
            while (progress)
            {
                progress = false;
                for (int e = 0; e < _dom.Length; e++)
                {
                    if (Single(_dom[e]) || !Interesting(e)) continue;
                    for (int value = Off; value <= Second; value <<= 1)
                    {
                        if ((_dom[e] & value) == 0 || Single(_dom[e])) continue;
                        Array.Copy(_dom, _saved, _dom.Length);
                        Narrow(e, value);
                        bool ok = Propagate();
                        Array.Copy(_saved, _dom, _dom.Length);
                        _failed = false;
                        if (ok) continue;
                        Narrow(e, _dom[e] & ~value);
                        if (!Propagate()) return false;
                        progress = true;
                    }
                }
            }
            bool one = false, two = false;
            foreach (int d in _dom)
            {
                if (!Single(d)) return false;
                one |= d == First;
                two |= d == Second;
            }
            return one && two;
        }

        private bool Interesting(int e)
        {
            var edge = _g.Edges[e];
            if (edge.Left >= 0 && _clues[0][edge.Left] >= 0 || edge.Right >= 0 && _clues[0][edge.Right] >= 0) return true;
            foreach (int k in _g.VertexEdges[edge.A]) if (_dom[k] != (Off | First | Second)) return true;
            foreach (int k in _g.VertexEdges[edge.B]) if (_dom[k] != (Off | First | Second)) return true;
            return false;
        }

        private void Push(int rule)
        {
            if (_queued[rule]) return;
            _queued[rule] = true;
            _queue.Enqueue(rule);
        }

        private void Narrow(int e, int domain)
        {
            domain &= _dom[e];
            if (domain == _dom[e]) return;
            _dom[e] = domain;
            if (domain == 0) { _failed = true; return; }
            var edge = _g.Edges[e];
            if (edge.Left >= 0) Push(edge.Left);
            if (edge.Right >= 0) Push(edge.Right);
            Push(_g.Faces.Count + edge.A);
            Push(_g.Faces.Count + edge.B);
        }

        private bool Propagate()
        {
            while (true)
            {
                while (!_failed && _queue.Count > 0)
                {
                    int rule = _queue.Dequeue();
                    _queued[rule] = false;
                    if (rule < _g.Faces.Count) Face(rule);
                    else Node(rule - _g.Faces.Count);
                }
                if (!_failed) Loop(First);
                if (!_failed) Loop(Second);
                if (_failed || _queue.Count == 0) break;
            }
            if (!_failed) return true;
            _queue.Clear();
            Array.Clear(_queued, 0, _queued.Length);
            return false;
        }

        private void Face(int f)
        {
            int a = _clues[0][f], b = _clues[1][f];
            if (a < 0 && b < 0) return;
            var edges = _g.Faces[f].Edges;
            // Dreiecke im Korbgeflecht nennen nur eine Farbe
            if (a < 0) { Count(edges, Second, b); return; }
            if (b < 0) { Count(edges, First, a); return; }
            Count(edges, First, a);
            Count(edges, Second, b);
            // zusammen: so viele Wände sind belegt
            int must = 0, may = 0;
            foreach (int e in edges)
            {
                if ((_dom[e] & Off) == 0) must++;
                if ((_dom[e] & ~Off) != 0) may++;
            }
            if (must > a + b || may < a + b) { _failed = true; return; }
            if (must == a + b)
                foreach (int e in edges) { if ((_dom[e] & Off) != 0) Narrow(e, Off); }
            else if (may == a + b)
                foreach (int e in edges) { if ((_dom[e] & ~Off) != 0) Narrow(e, First | Second); }
        }

        private void Count(int[] edges, int color, int clue)
        {
            int on = 0, possible = 0;
            foreach (int e in edges)
            {
                if (_dom[e] == color) on++;
                if ((_dom[e] & color) != 0) possible++;
            }
            if (on > clue || possible < clue) { _failed = true; return; }
            if (on == possible) return;
            if (on == clue)
                foreach (int e in edges) { if (_dom[e] != color) Narrow(e, ~color); }
            else if (possible == clue)
                foreach (int e in edges) { if ((_dom[e] & color) != 0) Narrow(e, color); }
        }

        private void Node(int v)
        {
            var edges = _g.VertexEdges[v];
            for (int color = First; color <= Second; color <<= 1)
            {
                int on = 0, possible = 0;
                foreach (int e in edges)
                {
                    if (_dom[e] == color) on++;
                    if ((_dom[e] & color) != 0) possible++;
                }
                if (on > 2 || on == 1 && possible == 1) { _failed = true; return; }
                if (on == possible) continue;
                if (on == 2 || on == 0 && possible == 1)
                    foreach (int e in edges) { if (_dom[e] != color) Narrow(e, ~color); }
                else if (on == 1 && possible == 2)
                    foreach (int e in edges) { if ((_dom[e] & color) != 0) Narrow(e, color); }
            }
        }

        private int Find(int x)
        {
            while (_parent[x] != x) x = _parent[x] = _parent[_parent[x]];
            return x;
        }

        /// <summary>Jede Farbe ist genau ein Ring: nichts schließt sich vorzeitig.</summary>
        private void Loop(int color)
        {
            for (int i = 0; i < _parent.Length; i++) _parent[i] = i;
            int ring = -1, count = 0;
            for (int e = 0; e < _dom.Length; e++)
            {
                if (_dom[e] != color) continue;
                count++;
                int x = Find(_g.Edges[e].A), y = Find(_g.Edges[e].B);
                if (x != y) { _parent[x] = y; continue; }
                if (ring >= 0) { _failed = true; return; }
                ring = x;
            }
            if (count == 0) return;
            if (ring >= 0)
            {
                ring = Find(ring);
                for (int e = 0; e < _dom.Length; e++)
                {
                    if (_dom[e] == color) { if (Find(_g.Edges[e].A) != ring) { _failed = true; return; } }
                    else if ((_dom[e] & color) != 0) Narrow(e, ~color);
                }
                return;
            }
            for (int e = 0; e < _dom.Length; e++)
            {
                if (_dom[e] == color || (_dom[e] & color) == 0) continue;
                int x = Find(_g.Edges[e].A);
                if (x != Find(_g.Edges[e].B)) continue;
                // Diese Wand schlösse einen Ring, obwohl anderswo noch Stücke liegen.
                for (int k = 0; k < _dom.Length; k++)
                    if (_dom[k] == color && Find(_g.Edges[k].A) != x) { Narrow(e, ~color); break; }
            }
        }
    }
}
