using System.Collections.Generic;
using UnityEngine;

namespace SnakePuzzle.View
{
    /// <summary>
    /// Die freundliche Schlange: ein Schlauch mit Ringelmuster, der einem geschlossenen Weg in der xz-Ebene des
    /// Elternknotens folgt, mit Kulleraugen, Lächeln, Zunge und Blinzeln.
    /// </summary>
    public sealed class Snake
    {
        private const int Sides = 10, MaxRings = 900;
        public readonly Transform Root;
        private readonly Vector3[] _path;
        private readonly float _step, _radius;
        public readonly float Total;
        private readonly Mesh _mesh = new Mesh();
        private readonly Vector3[] _vertices = new Vector3[(MaxRings + 1) * Sides], _normals = new Vector3[(MaxRings + 1) * Sides];
        private readonly Color[] _colors = new Color[(MaxRings + 1) * Sides];
        private readonly Vector2[] _grain = new Vector2[(MaxRings + 1) * Sides];
        private readonly Transform _head, _tongue, _eyeL, _eyeR;
        private float _time;

        /// <summary>Wie weit der Kopf gekrochen ist und wie lang der Körper gerade ist.</summary>
        public float Head, Length;
        public Color Body = Art.Hex(0x52c83c), Stripe = Art.Hex(0xffd93f), Belly = Art.Hex(0xfff2a8);

        public Snake(Transform parent, IList<Vector3> corners, float radius, float rounding, Color? body = null, Color? stripe = null)
        {
            if (body.HasValue) { Body = body.Value; Belly = Color.Lerp(body.Value, Color.white, 0.6f); }
            if (stripe.HasValue) Stripe = stripe.Value;
            Root = Art.Node("Schlange", parent);
            _radius = radius;
            _path = Resample(corners, rounding, out _step);
            Total = _step * _path.Length;
            var triangles = new int[MaxRings * Sides * 6];
            int t = 0;
            for (int i = 0; i < MaxRings; i++)
                for (int s = 0; s < Sides; s++)
                {
                    int a = i * Sides + s, b = i * Sides + (s + 1) % Sides, c = a + Sides, d = b + Sides;
                    triangles[t++] = a; triangles[t++] = c; triangles[t++] = b;
                    triangles[t++] = b; triangles[t++] = c; triangles[t++] = d;
                }
            _mesh.MarkDynamic();
            _mesh.vertices = _vertices;
            _mesh.triangles = triangles;
            Art.Part("Körper", Root, _mesh);

            _head = Art.Node("Kopf", Root);
            _head.localScale = Vector3.one * 1.3f;
            float r = radius;
            var h = new MeshBuilder { Grain = Grain.Plain };
            var skin = Body;
            h.Ball(new Vector3(0, 0.1f * r, 0.35f * r), new Vector3(1.35f, 1.1f, 1.75f) * r, skin, 18);
            // Bäckchen und Nasenlöcher
            h.Ball(new Vector3(-1.02f * r, 0.15f * r, 0.95f * r), new Vector3(0.3f, 0.22f, 0.32f) * r, Art.Hex(0xff8f8f), 10);
            h.Ball(new Vector3(1.02f * r, 0.15f * r, 0.95f * r), new Vector3(0.3f, 0.22f, 0.32f) * r, Art.Hex(0xff8f8f), 10);
            h.Ball(new Vector3(-0.3f * r, 0.62f * r, 1.92f * r), 0.11f * r, Art.Hex(0x1d4a14), 6);
            h.Ball(new Vector3(0.3f * r, 0.62f * r, 1.92f * r), 0.11f * r, Art.Hex(0x1d4a14), 6);
            // Lächeln
            var last = Vector3.zero;
            for (int i = 0; i <= 8; i++)
            {
                float u = i / 4f - 1f;
                var p = new Vector3(u * 0.95f, 0.02f + 0.34f * u * u, 1.98f - 0.55f * u * u) * r;
                if (i > 0) h.Tube(last, p, 0.07f * r, 0.07f * r, Art.Hex(0x21401a), 6);
                last = p;
            }
            // ein Gänseblümchen hinter dem Ohr
            var flower = new Vector3(0.85f, 1.2f, -0.4f) * r;
            for (int i = 0; i < 7; i++)
            {
                float a = i * Mathf.PI * 2 / 7;
                h.Ball(flower + new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)) * 0.42f * r, new Vector3(0.3f, 0.12f, 0.3f) * r, Color.white, 8);
            }
            h.Ball(flower + Vector3.up * 0.08f * r, 0.27f * r, Art.Hex(0xffb81f), 10);
            Art.Part("Gesicht", _head, h.Build());

            Transform Eye(float side)
            {
                var eye = Art.Node("Auge", _head, new Vector3(0.62f * side, 0.95f, 0.85f) * r);
                var b = new MeshBuilder { Grain = Grain.Plain };
                b.Ball(Vector3.zero, 0.55f * r, Color.white, 14);
                b.Ball(new Vector3(-0.06f * side, 0.36f, 0.24f) * r, 0.27f * r, Art.Hex(0x141820), 12);
                b.Ball(new Vector3(-0.1f * side + 0.08f, 0.58f, 0.3f) * r, 0.085f * r, Color.white, 6);
                Art.Part("Kugel", eye, b.Build());
                return eye;
            }
            _eyeL = Eye(-1);
            _eyeR = Eye(1);

            _tongue = Art.Node("Zunge", _head, new Vector3(0, -0.1f * r, 1.8f * r));
            var tongue = new MeshBuilder { Grain = Grain.Plain };
            var red = Art.Hex(0xff3560);
            tongue.Tube(Vector3.zero, new Vector3(0, 0, 0.9f * r), 0.11f * r, 0.1f * r, red, 6);
            tongue.Tube(new Vector3(0, 0, 0.9f * r), new Vector3(-0.3f * r, 0, 1.35f * r), 0.1f * r, 0.02f * r, red, 6);
            tongue.Tube(new Vector3(0, 0, 0.9f * r), new Vector3(0.3f * r, 0, 1.35f * r), 0.1f * r, 0.02f * r, red, 6);
            Art.Part("Spitze", _tongue, tongue.Build());
            Root.gameObject.SetActive(false);
        }

        /// <summary>Ecken abrunden und den Ring in gleich lange Schritte teilen.</summary>
        private static Vector3[] Resample(IList<Vector3> corners, float rounding, out float step)
        {
            var smooth = new List<Vector3>();
            int n = corners.Count;
            for (int i = 0; i < n; i++)
            {
                Vector3 p = corners[i], before = corners[(i + n - 1) % n], after = corners[(i + 1) % n];
                Vector3 a = p + Vector3.ClampMagnitude(before - p, Mathf.Min(rounding, (before - p).magnitude * 0.45f));
                Vector3 b = p + Vector3.ClampMagnitude(after - p, Mathf.Min(rounding, (after - p).magnitude * 0.45f));
                for (int k = 0; k <= 6; k++)
                {
                    float t = k / 6f;
                    smooth.Add((1 - t) * (1 - t) * a + 2 * t * (1 - t) * p + t * t * b);
                }
            }
            float total = 0;
            for (int i = 0; i < smooth.Count; i++) total += (smooth[(i + 1) % smooth.Count] - smooth[i]).magnitude;
            int count = Mathf.Max(8, Mathf.RoundToInt(total / 0.09f));
            step = total / count;
            var result = new Vector3[count];
            int segment = 0;
            float passed = 0;
            for (int i = 0; i < count; i++)
            {
                float s = i * step;
                float length = (smooth[(segment + 1) % smooth.Count] - smooth[segment]).magnitude;
                while (passed + length < s && segment < smooth.Count - 1)
                {
                    passed += length;
                    segment++;
                    length = (smooth[(segment + 1) % smooth.Count] - smooth[segment]).magnitude;
                }
                result[i] = Vector3.Lerp(smooth[segment], smooth[(segment + 1) % smooth.Count], length > 1e-5f ? (s - passed) / length : 0);
            }
            return result;
        }

        private Vector3 Point(float s)
        {
            float f = Mathf.Repeat(s, Total) / _step;
            int i = (int)f % _path.Length;
            return Vector3.Lerp(_path[i], _path[(i + 1) % _path.Length], f - Mathf.Floor(f));
        }

        /// <summary>Punkt des Körpers, <paramref name="back"/> hinter dem Kopf, samt Schlängeln.</summary>
        private Vector3 Spine(float back, out Vector3 tangent)
        {
            float s = Head - back;
            tangent = (Point(s + 0.12f) - Point(s - 0.12f)).normalized;
            var side = new Vector3(tangent.z, 0, -tangent.x);
            float wiggle = Mathf.Sin(back * 3.2f / (_radius * 5f) - _time * 7f) * _radius * 0.45f * Mathf.Clamp01(back / (_radius * 6f));
            return Point(s) + side * wiggle;
        }

        public void Update(float dt)
        {
            _time += dt;
            Root.gameObject.SetActive(Length > 0.05f);
            if (Length <= 0.05f) return;
            int rings = Mathf.Clamp(Mathf.CeilToInt(Length / 0.09f), 2, MaxRings);
            float stripe = _radius * 4.2f;
            for (int i = 0; i <= MaxRings; i++)
            {
                float back = Length * Mathf.Min(i, rings) / rings;
                var p = Spine(back, out var tangent);
                var side = new Vector3(tangent.z, 0, -tangent.x);
                // Hals, dicker Leib, spitzer Schwanz
                float tail = Mathf.Clamp01((Length - back) / Mathf.Min(Length, _radius * 16f));
                float radius = i >= rings ? 0 : _radius * Mathf.Lerp(0.12f, 1f, Mathf.Sqrt(tail)) * (back < _radius * 2f ? 0.85f + 0.075f * back / _radius : 1f);
                float band = Mathf.Repeat(back, stripe) / stripe;
                for (int k = 0; k < Sides; k++)
                {
                    float a = Mathf.PI * 2 * k / Sides;
                    var normal = side * Mathf.Cos(a) + Vector3.up * Mathf.Sin(a);
                    int v = i * Sides + k;
                    _vertices[v] = p + normal * radius + Vector3.up * _radius;
                    _normals[v] = normal;
                    _colors[v] = normal.y < -0.3f ? Belly : band < 0.28f ? Stripe : Body;
                    _grain[v] = new Vector2(0, 0);
                }
            }
            _mesh.vertices = _vertices;
            _mesh.normals = _normals;
            _mesh.colors = _colors;
            _mesh.uv = _grain;
            _mesh.RecalculateBounds();

            var neck = Spine(0, out var forward);
            _head.localPosition = neck + Vector3.up * (_radius * (1.1f + 0.15f * Mathf.Sin(_time * 4f)));
            _head.localRotation = Quaternion.LookRotation(forward) * Quaternion.Euler(-8f, Mathf.Sin(_time * 3.5f) * 9f, Mathf.Sin(_time * 2.1f) * 5f);
            float flick = Mathf.Repeat(_time, 1.7f);
            _tongue.localScale = new Vector3(1, 1, flick < 0.45f ? Mathf.Abs(Mathf.Sin(flick * 14f)) : 0.001f);
            float blink = Mathf.Repeat(_time, 3.1f) < 0.13f ? 0.12f : 1f;
            _eyeL.localScale = _eyeR.localScale = new Vector3(1, blink, 1);
        }
    }
}
