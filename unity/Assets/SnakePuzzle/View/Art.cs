using System.Collections.Generic;
using UnityEngine;

namespace SnakePuzzle.View
{
    /// <summary>Materialien und Hilfen; alle Grafik entsteht im Code, es gibt keine Bilddateien.</summary>
    public static class Art
    {
        private static Material _toon, _glow, _blend, _text;
        private static Font _font;

        public static Material Toon => _toon ? _toon : _toon = new Material(Resources.Load<Shader>("Shader/Toon")) { enableInstancing = true };
        public static Material Glow => _glow ? _glow : _glow = new Material(Resources.Load<Shader>("Shader/Glow"));
        public static Material Blend => _blend ? _blend : _blend = new Material(Resources.Load<Shader>("Shader/Blend"));

        public static Font Font
        {
            get
            {
                if (_font) return _font;
                _font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
                Font.textureRebuilt += f =>
                {
                    if (f != _font) return;
                    if (_text) _text.mainTexture = _font.material.mainTexture;
                    if (_overText) _overText.mainTexture = _font.material.mainTexture;
                };
                return _font;
            }
        }

        public static Material TextMaterial
        {
            get
            {
                if (_text) return _text;
                var font = Font;
                return _text = new Material(Resources.Load<Shader>("Shader/Text")) { mainTexture = font.material.mainTexture };
            }
        }

        private static Material _overText, _overPlate;

        /// <summary>Schrift, die nichts verdecken kann (Titel und Bedienhilfe im Hauptmenü).</summary>
        public static Material OverText => _overText ? _overText : _overText = Over(new Material(TextMaterial), 3060);
        /// <summary>Flache Fläche in Eckpunktfarben als Grund dafür.</summary>
        public static Material OverPlate => _overPlate ? _overPlate
            : _overPlate = Over(new Material(Resources.Load<Shader>("Shader/Text")) { mainTexture = Texture2D.whiteTexture }, 3050);

        private static Material Over(Material material, int queue)
        {
            material.SetFloat("_ZTest", (float)UnityEngine.Rendering.CompareFunction.Always);
            material.renderQueue = queue;
            return material;
        }

        public static Color Hex(int rgb, float a = 1f) => new Color(((rgb >> 16) & 255) / 255f, ((rgb >> 8) & 255) / 255f, (rgb & 255) / 255f, a);

        public static Transform Node(string name, Transform parent, Vector3 position = default)
        {
            var t = new GameObject(name).transform;
            t.SetParent(parent, false);
            t.localPosition = position;
            return t;
        }

        public static MeshRenderer Attach(Transform node, Mesh mesh, Material material = null)
        {
            node.gameObject.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = node.gameObject.AddComponent<MeshRenderer>();
            r.sharedMaterial = material ? material : Toon;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
            return r;
        }

        public static Transform Part(string name, Transform parent, Mesh mesh, Vector3 position = default, Material material = null)
        {
            var t = Node(name, parent, position);
            Attach(t, mesh, material);
            return t;
        }

        /// <summary>Ganzen Teilbaum auf eine Ebene legen (Spieler-eigene Anzeigen).</summary>
        public static void SetLayer(Transform t, int layer)
        {
            t.gameObject.layer = layer;
            foreach (Transform child in t) SetLayer(child, layer);
        }

        /// <summary>Breite der längsten Zeile in Einheiten (ohne Maßstab).</summary>
        public static float Width(TextMesh mesh)
        {
            mesh.font.RequestCharactersInTexture(mesh.text, mesh.fontSize, mesh.fontStyle);
            float widest = 0, line = 0;
            foreach (var c in mesh.text)
            {
                if (c == '\n') { line = 0; continue; }
                if (mesh.font.GetCharacterInfo(c, out var info, mesh.fontSize, mesh.fontStyle)) line += info.advance;
                widest = Mathf.Max(widest, line);
            }
            return widest * mesh.characterSize * 0.1f;
        }

        /// <summary>Zu breiten Text verkleinern, damit nichts über Tafeln hinausläuft.</summary>
        public static TextMesh Fit(TextMesh mesh, float maxWidth)
        {
            float width = Width(mesh);
            mesh.transform.localScale = Vector3.one * (width > maxWidth ? maxWidth / width : 1f);
            return mesh;
        }

        /// <summary>Text in der Welt; <paramref name="height"/> ist die Zeilenhöhe in Einheiten.</summary>
        public static TextMesh Label(Transform parent, string text, float height, Color color, Vector3 position, TextAnchor anchor = TextAnchor.MiddleCenter)
        {
            var t = Node("Text", parent, position);
            var mesh = t.gameObject.AddComponent<TextMesh>();
            mesh.font = Font;
            mesh.fontSize = 64;
            mesh.fontStyle = FontStyle.Bold;
            mesh.characterSize = height * 10f / 64f;
            mesh.anchor = anchor;
            mesh.alignment = TextAlignment.Center;
            mesh.color = color;
            mesh.text = text;
            var r = t.GetComponent<MeshRenderer>();
            r.sharedMaterial = TextMaterial;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            return mesh;
        }
    }

    /// <summary>Baut Netze mit Eckpunktfarben; viele Teile ergeben ein Netz und damit einen Zeichenaufruf.</summary>
    /// <summary>Feine Oberflächenstruktur, die der Toon-Shader rechnet. Auto = nach der Farbe geraten.</summary>
    public enum Grain { Auto, Plain, Grass, Wood, Sand, Stone, Fur, Water, Ice }

    public sealed class MeshBuilder
    {
        /// <summary>Gilt für alles, was danach gebaut wird.</summary>
        public Grain Grain;
        private readonly List<Vector2> _grain = new List<Vector2>();

        private static Grain Guess(Color c)
        {
            float max = Mathf.Max(c.r, c.g, c.b), min = Mathf.Min(c.r, c.g, c.b);
            if (c.g > c.r * 1.15f && c.g > c.b * 1.1f) return Grain.Grass;
            if (c.r > c.g && c.g > c.b && c.r < 0.82f && c.r - c.b > 0.2f && c.g < c.r * 0.82f) return Grain.Wood;
            if (c.r > 0.8f && c.g > c.r * 0.75f && c.r > c.g && c.b > 0.35f && c.b < 0.65f) return Grain.Sand;
            if (max - min < 0.12f && max > 0.35f && max < 0.75f) return Grain.Stone;
            return Grain.Plain;
        }

        private readonly List<Vector3> _v = new List<Vector3>(), _n = new List<Vector3>();
        private readonly List<Color> _c = new List<Color>();
        private readonly List<int> _t = new List<int>();
        public Matrix4x4 Frame = Matrix4x4.identity;

        public MeshBuilder At(Vector3 position, Quaternion? rotation = null, Vector3? scale = null)
        {
            Frame = Matrix4x4.TRS(position, rotation ?? Quaternion.identity, scale ?? Vector3.one);
            return this;
        }

        private int Vertex(Vector3 p, Vector3 n, Color c)
        {
            _v.Add(Frame.MultiplyPoint3x4(p));
            _n.Add(Frame.inverse.transpose.MultiplyVector(n).normalized);
            _c.Add(c);
            _grain.Add(new Vector2((int)(Grain == Grain.Auto ? Guess(c) : Grain) - 1, 0));
            return _v.Count - 1;
        }

        public MeshBuilder Ball(Vector3 center, Vector3 radii, Color color, int segments = 14)
        {
            int rows = Mathf.Max(4, segments * 2 / 3), start = _v.Count;
            var inverse = Frame.inverse.transpose;
            for (int y = 0; y <= rows; y++)
            {
                float a = Mathf.PI * y / rows - Mathf.PI / 2;
                for (int x = 0; x <= segments; x++)
                {
                    float b = Mathf.PI * 2 * x / segments;
                    var u = new Vector3(Mathf.Cos(a) * Mathf.Cos(b), Mathf.Sin(a), Mathf.Cos(a) * Mathf.Sin(b));
                    _v.Add(Frame.MultiplyPoint3x4(center + Vector3.Scale(u, radii)));
                    _n.Add(inverse.MultiplyVector(new Vector3(u.x / radii.x, u.y / radii.y, u.z / radii.z)).normalized);
                    _c.Add(color);
                    _grain.Add(new Vector2((int)(Grain == Grain.Auto ? Guess(color) : Grain) - 1, 0));
                }
            }
            for (int y = 0; y < rows; y++)
                for (int x = 0; x < segments; x++)
                {
                    int i = start + y * (segments + 1) + x, j = i + segments + 1;
                    Tri(i, j, i + 1);
                    Tri(i + 1, j, j + 1);
                }
            return this;
        }

        public MeshBuilder Ball(Vector3 center, float radius, Color color, int segments = 14) => Ball(center, Vector3.one * radius, color, segments);

        private void Tri(int a, int b, int c)
        {
            // gespiegelte Rahmen drehen den Umlaufsinn um
            if (Frame.determinant < 0) { _t.Add(a); _t.Add(c); _t.Add(b); }
            else { _t.Add(a); _t.Add(b); _t.Add(c); }
        }

        /// <summary>Kegelstumpf von a nach b.</summary>
        public MeshBuilder Tube(Vector3 a, Vector3 b, float ra, float rb, Color color, int segments = 10, bool caps = true)
        {
            var axis = b - a;
            if (axis.sqrMagnitude < 1e-8f) return this;
            var dir = axis.normalized;
            var u = Vector3.Cross(dir, Mathf.Abs(dir.y) > 0.9f ? Vector3.right : Vector3.up).normalized;
            var w = Vector3.Cross(dir, u);
            float slope = (ra - rb) / axis.magnitude;
            int start = _v.Count;
            for (int i = 0; i <= segments; i++)
            {
                float t = Mathf.PI * 2 * i / segments;
                var r = u * Mathf.Cos(t) + w * Mathf.Sin(t);
                var n = (r + dir * slope).normalized;
                Vertex(a + r * ra, n, color);
                Vertex(b + r * rb, n, color);
            }
            for (int i = 0; i < segments; i++)
            {
                int k = start + i * 2;
                Tri(k, k + 2, k + 1);
                Tri(k + 1, k + 2, k + 3);
            }
            if (caps)
            {
                Cap(a, -dir, u, w, ra, color, segments);
                Cap(b, dir, u, w, rb, color, segments);
            }
            return this;
        }

        private void Cap(Vector3 c, Vector3 n, Vector3 u, Vector3 w, float r, Color color, int segments)
        {
            if (r < 0.001f) return;
            int center = Vertex(c, n, color), start = _v.Count;
            for (int i = 0; i <= segments; i++)
            {
                float t = Mathf.PI * 2 * i / segments;
                Vertex(c + (u * Mathf.Cos(t) + w * Mathf.Sin(t)) * r, n, color);
            }
            bool forward = Vector3.Dot(Vector3.Cross(u, w), n) > 0;
            for (int i = 0; i < segments; i++)
            {
                if (forward) Tri(center, start + i, start + i + 1);
                else Tri(center, start + i + 1, start + i);
            }
        }

        public MeshBuilder Box(Vector3 center, Vector3 size, Color color)
        {
            var h = size * 0.5f;
            for (int axis = 0; axis < 3; axis++)
                for (int sign = -1; sign <= 1; sign += 2)
                {
                    var n = Vector3.zero; n[axis] = sign;
                    var u = Vector3.zero; u[(axis + 1) % 3] = 1;
                    var v = Vector3.zero; v[(axis + 2) % 3] = 1;
                    var o = center + Vector3.Scale(n, h);
                    var du = Vector3.Scale(u, h);
                    var dv = Vector3.Scale(v, h);
                    int a = Vertex(o - du - dv, n, color), b = Vertex(o + du - dv, n, color);
                    int c = Vertex(o + du + dv, n, color), d = Vertex(o - du + dv, n, color);
                    if (sign > 0) { Tri(a, b, c); Tri(a, c, d); }
                    else { Tri(a, c, b); Tri(a, d, c); }
                }
            return this;
        }

        /// <summary>Flaches Vieleck in der xz-Ebene (Boden, Linien, Schatten), von oben sichtbar.</summary>
        public MeshBuilder Floor(float x0, float z0, float x1, float z1, float y, Color color)
        {
            int a = Vertex(new Vector3(x0, y, z0), Vector3.up, color), b = Vertex(new Vector3(x0, y, z1), Vector3.up, color);
            int c = Vertex(new Vector3(x1, y, z1), Vector3.up, color), d = Vertex(new Vector3(x1, y, z0), Vector3.up, color);
            Tri(a, b, c); Tri(a, c, d);
            return this;
        }

        /// <summary>Band zwischen zwei Linien, von oben sichtbar; <paramref name="left"/> liegt in Laufrichtung links.</summary>
        public MeshBuilder Strip(IList<Vector3> left, IList<Vector3> right, System.Func<int, Vector3, Color> color, System.Func<Vector3, Vector3> normal)
        {
            for (int i = 0; i + 1 < left.Count; i++)
            {
                int a = Vertex(left[i], normal(left[i]), color(i, left[i])), b = Vertex(left[i + 1], normal(left[i + 1]), color(i, left[i + 1]));
                int c = Vertex(right[i + 1], normal(right[i + 1]), color(i, right[i + 1])), d = Vertex(right[i], normal(right[i]), color(i, right[i]));
                Tri(a, b, c); Tri(a, c, d);
            }
            return this;
        }

        /// <summary>Ring in der xz-Ebene mit Farbverlauf von innen nach außen.</summary>
        /// <summary>Gewölbte Fläche über der xz-Ebene; Höhe, Steigung und Farbe je Punkt.</summary>
        public MeshBuilder Surface(float halfWidth, float halfLength, int across, int along, System.Func<float, float, float> height, System.Func<float, float, float, Color> color)
        {
            int start = _v.Count;
            const float e = 0.05f;
            for (int i = 0; i <= across; i++)
                for (int j = 0; j <= along; j++)
                {
                    float x = -halfWidth + 2 * halfWidth * i / across, z = -halfLength + 2 * halfLength * j / along, y = height(x, z);
                    var normal = new Vector3(height(x - e, z) - height(x + e, z), 2 * e, height(x, z - e) - height(x, z + e)).normalized;
                    Vertex(new Vector3(x, y, z), normal, color(x, z, y));
                }
            for (int i = 0; i < across; i++)
                for (int j = 0; j < along; j++)
                {
                    int a = start + i * (along + 1) + j, b = a + 1, d = a + along + 1, c = d + 1;
                    Tri(a, b, c);
                    Tri(a, c, d);
                }
            return this;
        }

        public MeshBuilder Ring(Vector3 center, float inner, float outer, Color innerColor, Color outerColor, int segments = 32)
        {
            int start = _v.Count;
            for (int i = 0; i <= segments; i++)
            {
                float t = Mathf.PI * 2 * i / segments;
                var r = new Vector3(Mathf.Cos(t), 0, Mathf.Sin(t));
                Vertex(center + r * inner, Vector3.up, innerColor);
                Vertex(center + r * outer, Vector3.up, outerColor);
            }
            for (int i = 0; i < segments; i++)
            {
                int k = start + i * 2;
                Tri(k, k + 2, k + 1);
                Tri(k + 1, k + 2, k + 3);
            }
            return this;
        }

        /// <summary>Beliebiges einfaches Vieleck in der xz-Ebene, von oben sichtbar (Ohren abschneiden).</summary>
        public MeshBuilder Polygon(Vector2[] points, float y, Color color)
        {
            var index = new List<int>();
            float area = 0;
            for (int i = 0; i < points.Length; i++)
            {
                var p = points[i];
                var q = points[(i + 1) % points.Length];
                area += p.x * q.y - q.x * p.y;
                index.Add(i);
            }
            if (area < 0) index.Reverse();
            var at = new int[points.Length];
            for (int i = 0; i < points.Length; i++) at[i] = Vertex(new Vector3(points[i].x, y, points[i].y), Vector3.up, color);
            float Turn(Vector2 a, Vector2 b, Vector2 c) => (b.x - a.x) * (c.y - a.y) - (b.y - a.y) * (c.x - a.x);
            for (int guard = 0; index.Count > 2 && guard < 200; guard++)
                for (int i = 0; i < index.Count; i++)
                {
                    int ia = index[(i + index.Count - 1) % index.Count], ib = index[i], ic = index[(i + 1) % index.Count];
                    Vector2 a = points[ia], b = points[ib], c = points[ic];
                    if (Turn(a, b, c) <= 0) continue;
                    bool free = true;
                    foreach (int k in index)
                        if (k != ia && k != ib && k != ic && Turn(a, b, points[k]) >= 0 && Turn(b, c, points[k]) >= 0 && Turn(c, a, points[k]) >= 0) { free = false; break; }
                    if (!free) continue;
                    // gegen den Uhrzeigersinn in xz heißt von oben gesehen umgedreht
                    Tri(at[ia], at[ic], at[ib]);
                    index.RemoveAt(i);
                    break;
                }
            return this;
        }

        public Mesh Build()
        {
            var mesh = new Mesh();
            if (_v.Count > 65000) mesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
            mesh.SetVertices(_v);
            mesh.SetNormals(_n);
            mesh.SetColors(_c);
            mesh.SetUVs(0, _grain);
            mesh.SetTriangles(_t, 0);
            mesh.RecalculateBounds();
            return mesh;
        }
    }
}
