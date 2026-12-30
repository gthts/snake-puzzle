using System;
using System.Collections.Generic;
using UnityEngine;
using Random = System.Random;

namespace SnakePuzzle.View
{
    /// <summary>
    /// Tischfläche und Schmuck um das Rätsel herum, je Thema, mit kleinem Eigenleben. Hinten darf nichts hoch
    /// stehen (Tilt Five schneidet es dort ab), vorne liegt das Bedienpult.
    /// </summary>
    public sealed class Decor
    {
        public readonly Transform Root;
        private readonly List<(Transform node, Vector3 home, float phase, int kind)> _alive = new List<(Transform, Vector3, float, int)>();
        private float _time;
        private readonly Mesh _still;
        /// <summary>So weit ragt das breiteste Stück (Pyramide, Felsen) von seinem Standort aus.</summary>
        private const float Reach = 0.95f;

        /// <param name="keepClear">Fläche (x, z) des Rätsels, die frei bleibt.</param>
        /// <param name="preview">Fläche der Vorschau im Hauptmenü, ebenfalls frei.</param>
        public Decor(Transform parent, Theme theme, Rect keepClear, Rect preview, int seed)
        {
            Root = Art.Node("Deko", parent);
            var random = new Random(seed);
            float R(float a, float b) => a + (float)random.NextDouble() * (b - a);

            var ground = new MeshBuilder { Grain = theme.Ground };
            ground.Box(new Vector3(0, -0.27f, 0.5f), new Vector3(16f, 0.5f, 17f), theme.Table);
            var still = new MeshBuilder();

            var spots = new List<Vector2>();
            for (int tries = 0; tries < 900 && spots.Count < 46; tries++)
            {
                var p = new Vector2(R(-7.3f, 7.3f), R(-7.4f, 8.6f));
                var clear = new Rect(keepClear.x - Reach, keepClear.y - Reach, keepClear.width + 2 * Reach, keepClear.height + 2 * Reach);
                var back = new Rect(preview.x - Reach, preview.y - Reach, preview.width + 2 * Reach, preview.height + 2 * Reach);
                if (clear.Contains(p) || back.Contains(p) || p.y < keepClear.yMin && Mathf.Abs(p.x) < Mathf.Max(5.5f, keepClear.xMax + Reach)) continue;
                if (spots.Exists(q => (q - p).sqrMagnitude < 1.1f)) continue;
                spots.Add(p);
            }

            for (int i = 0; i < spots.Count; i++)
            {
                var at = new Vector3(spots[i].x, 0, spots[i].y);
                bool low = at.z > 6.5f || at.z < -4f;
                float s = R(0.75f, 1.15f) * (low ? 0.6f : 1f);
                int kind = random.Next(10);
                switch (theme.Walls)
                {
                    case WallStyle.Hedge:
                        if (kind < 4) Flower(still, at, s, kind % 2 == 0 ? Art.Hex(0xff6fa8) : Art.Hex(0xffe14a));
                        else if (kind < 6) Mushroom(still, at, s);
                        else if (kind < 8 && !low) Tree(still, at, s, Art.Hex(0x2f8c3c), Art.Hex(0x57b848));
                        else Tuft(still, at, s, Art.Hex(0x3f9a30), R);
                        break;
                    case WallStyle.Sandstone:
                        if (kind < 3 && !low) Cactus(still, at, s);
                        else if (kind < 6) Rock(still, at, s, Art.Hex(0xb08350), R);
                        else if (kind < 7 && !low) Pyramid(still, at, s);
                        else Tuft(still, at, s, Art.Hex(0x9a8a3a), R);
                        break;
                    case WallStyle.Ice:
                        if (kind < 3 && !low) Snowman(still, at, s);
                        else if (kind < 7 && !low) Pine(still, at, s);
                        else Rock(still, at, s, Art.Hex(0xf4faff), R);
                        break;
                    default:
                        if (kind < 3 && !low) Lollipop(still, at, s, kind);
                        else if (kind < 7) Gumdrop(still, at, s, Color.HSVToRGB((float)random.NextDouble(), 0.65f, 1f));
                        else Sprinkles(still, at, s, random);
                        break;
                }
            }
            Art.Part("Boden", Root, ground.Build());
            _still = still.Build();
            Art.Part("Schmuck", Root, _still);

            // Eigenleben: Schmetterlinge, Schneeflocken, rollende Steppenläufer, Ballons
            int movers = theme.Walls == WallStyle.Ice ? 40 : theme.Walls == WallStyle.Sandstone ? 2 : 5;
            for (int i = 0; i < movers; i++)
            {
                var m = new MeshBuilder();
                var home = new Vector3(R(-7f, 7f), 1.2f, R(-2f, 6f));
                switch (theme.Walls)
                {
                    case WallStyle.Hedge:
                        var wing = i % 2 == 0 ? Art.Hex(0xff9a2e) : Art.Hex(0x58b8ff);
                        m.Ball(new Vector3(-0.13f, 0, 0), new Vector3(0.13f, 0.015f, 0.1f), wing, 8)
                         .Ball(new Vector3(0.13f, 0, 0), new Vector3(0.13f, 0.015f, 0.1f), wing, 8)
                         .Ball(Vector3.zero, new Vector3(0.025f, 0.03f, 0.12f), Art.Hex(0x2a1d12), 6);
                        break;
                    case WallStyle.Sandstone:
                        home = new Vector3(0, 0.3f, Mathf.Max(keepClear.yMax, preview.yMax) + 0.65f + 0.8f * i);
                        for (int j = 0; j < 14; j++)
                        {
                            var a = new Vector3(R(-1, 1), R(-1, 1), R(-1, 1)).normalized * 0.3f;
                            var c = new Vector3(R(-1, 1), R(-1, 1), R(-1, 1)).normalized * 0.3f;
                            m.Tube(a, c, 0.014f, 0.014f, Art.Hex(0x9a7436), 4, false);
                        }
                        break;
                    case WallStyle.Ice:
                        m.Ball(Vector3.zero, R(0.025f, 0.055f), Color.white, 6);
                        break;
                    default:
                        var balloon = Color.HSVToRGB(i / 5f, 0.6f, 1f);
                        home = new Vector3(i % 2 == 0 ? R(-7.2f, -6.5f) : R(6.5f, 7.2f), 1.3f, R(-3f, 6f));
                        m.Ball(Vector3.zero, new Vector3(0.3f, 0.38f, 0.3f), balloon, 14)
                         .Tube(new Vector3(0, -0.38f, 0), new Vector3(0.05f, -1.25f, 0), 0.008f, 0.008f, Color.white, 4, false);
                        break;
                }
                var node = Art.Part("Leben", Root, m.Build(), home);
                _alive.Add((node, home, R(0, 100), (int)theme.Walls));
            }
        }

        /// <summary>Für den Selbsttest: kein festes Stück und kein Steppenläufer liegt über dem Feld (Weltkoordinaten).</summary>
        public bool Clear(Bounds field)
        {
            bool Over(Vector3 p) => p.x > field.min.x && p.x < field.max.x && p.z > field.min.z && p.z < field.max.z;
            foreach (var v in _still.vertices)
                if (Over(Root.TransformPoint(v))) return false;
            foreach (var (_, home, _, kind) in _alive)
                if ((WallStyle)kind == WallStyle.Sandstone)
                    for (float x = -9f; x <= 9f; x += 0.25f)
                        if (Over(Root.TransformPoint(new Vector3(x, home.y, home.z - 0.3f))) || Over(Root.TransformPoint(new Vector3(x, home.y, home.z + 0.3f)))) return false;
            return true;
        }

        public void Update(float dt)
        {
            _time += dt;
            foreach (var (node, home, phase, kind) in _alive)
            {
                float t = _time + phase;
                switch ((WallStyle)kind)
                {
                    case WallStyle.Hedge:
                        var p = home + new Vector3(Mathf.Sin(t * 0.37f) * 2.2f, Mathf.Sin(t * 1.3f) * 0.3f, Mathf.Sin(t * 0.53f) * 1.6f);
                        var move = p - node.localPosition;
                        node.localPosition = p;
                        if (move.sqrMagnitude > 1e-6f)
                            node.localRotation = Quaternion.LookRotation(new Vector3(move.x, 0, move.z) + Vector3.forward * 1e-4f)
                                                 * Quaternion.Euler(0, 0, Mathf.Sin(t * 18f) * 12f);
                        node.localScale = new Vector3(0.45f + 0.55f * Mathf.Abs(Mathf.Sin(t * 14f)), 1, 1);
                        break;
                    case WallStyle.Sandstone:
                        float x = Mathf.Repeat(t * 0.9f, 30f) - 9f;
                        node.gameObject.SetActive(x < 9f);
                        node.localPosition = new Vector3(Mathf.Min(x, 9f), home.y + Mathf.Abs(Mathf.Sin(t * 3f)) * 0.25f, home.z);
                        node.localRotation = Quaternion.Euler(0, 0, -t * 160f);
                        break;
                    case WallStyle.Ice:
                        float fall = 4f - Mathf.Repeat(t * 0.55f, 4f);
                        node.localPosition = new Vector3(home.x + Mathf.Sin(t * 0.9f) * 0.4f, fall, home.z + Mathf.Cos(t * 0.7f) * 0.3f);
                        break;
                    default:
                        node.localPosition = home + new Vector3(Mathf.Sin(t * 0.6f) * 0.15f, Mathf.Sin(t * 1.1f) * 0.2f, 0);
                        break;
                }
            }
        }

        private static void Flower(MeshBuilder b, Vector3 at, float s, Color petal)
        {
            b.Tube(at, at + Vector3.up * 0.3f * s, 0.03f * s, 0.025f * s, Art.Hex(0x3d8a2c), 6);
            var top = at + Vector3.up * 0.32f * s;
            for (int i = 0; i < 6; i++)
            {
                float a = i * Mathf.PI / 3;
                b.Ball(top + new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)) * 0.17f * s, new Vector3(0.13f, 0.05f, 0.13f) * s, petal, 8);
            }
            b.Ball(top + Vector3.up * 0.03f, 0.1f * s, Art.Hex(0xffa21f), 8);
        }

        private static void Mushroom(MeshBuilder b, Vector3 at, float s)
        {
            b.Tube(at, at + Vector3.up * 0.3f * s, 0.12f * s, 0.1f * s, Art.Hex(0xfff0d8), 10);
            b.Ball(at + Vector3.up * 0.34f * s, new Vector3(0.3f, 0.18f, 0.3f) * s, Art.Hex(0xe23b32), 14);
            for (int i = 0; i < 4; i++)
            {
                float a = i * Mathf.PI / 2 + 0.4f;
                b.Ball(at + new Vector3(Mathf.Cos(a) * 0.17f, 0.47f, Mathf.Sin(a) * 0.17f) * s, 0.05f * s, Color.white, 6);
            }
        }

        private static void Tree(MeshBuilder b, Vector3 at, float s, Color dark, Color light)
        {
            b.Tube(at, at + Vector3.up * 0.7f * s, 0.14f * s, 0.1f * s, Art.Hex(0x7a4a28), 8);
            b.Ball(at + Vector3.up * 1.05f * s, 0.5f * s, dark, 12);
            b.Ball(at + new Vector3(0.18f, 1.35f, -0.1f) * s, 0.33f * s, light, 12);
            b.Ball(at + new Vector3(-0.28f, 1.2f, -0.2f) * s, 0.27f * s, light, 10);
        }

        private static void Tuft(MeshBuilder b, Vector3 at, float s, Color c, Func<float, float, float> r)
        {
            for (int i = 0; i < 7; i++)
                b.Tube(at, at + new Vector3(r(-0.25f, 0.25f), r(0.2f, 0.4f), r(-0.25f, 0.25f)) * s, 0.035f * s, 0.004f, c, 4, false);
        }

        private static void Cactus(MeshBuilder b, Vector3 at, float s)
        {
            var c = Art.Hex(0x3f9a55);
            void Limb(Vector3 a, Vector3 z, float r)
            {
                b.Tube(at + a * s, at + z * s, r * s, r * s, c, 10);
                b.Ball(at + z * s, r * s, c, 10);
            }
            Limb(Vector3.zero, new Vector3(0, 1.1f, 0), 0.17f);
            Limb(new Vector3(0, 0.45f, 0), new Vector3(-0.38f, 0.5f, 0), 0.1f);
            Limb(new Vector3(-0.38f, 0.5f, 0), new Vector3(-0.38f, 0.85f, 0), 0.1f);
            Limb(new Vector3(0, 0.65f, 0), new Vector3(0.35f, 0.7f, 0), 0.09f);
            Limb(new Vector3(0.35f, 0.7f, 0), new Vector3(0.35f, 0.95f, 0), 0.09f);
            b.Ball(at + new Vector3(0, 1.28f, 0) * s, 0.08f * s, Art.Hex(0xff5f8f), 8);
        }

        private static void Rock(MeshBuilder b, Vector3 at, float s, Color c, Func<float, float, float> r)
        {
            b.Grain = Grain.Stone;
            for (int i = 0; i < 3; i++)
                b.Ball(at + new Vector3(r(-0.25f, 0.25f), 0.08f, r(-0.25f, 0.25f)) * s, new Vector3(r(0.18f, 0.32f), r(0.12f, 0.24f), r(0.18f, 0.3f)) * s, c * r(0.92f, 1.05f), 8);
            b.Grain = Grain.Auto;
        }

        private static void Pyramid(MeshBuilder b, Vector3 at, float s)
        {
            for (int i = 0; i < 5; i++)
                b.Box(at + Vector3.up * (0.08f + 0.16f * i) * s, new Vector3(1 - 0.19f * i, 0.16f, 1 - 0.19f * i) * s, Art.Hex(i % 2 == 0 ? 0xd9a95c : 0xc8944c));
        }

        private static void Snowman(MeshBuilder b, Vector3 at, float s)
        {
            b.Ball(at + Vector3.up * 0.3f * s, 0.34f * s, Color.white, 14);
            b.Ball(at + Vector3.up * 0.76f * s, 0.23f * s, Color.white, 14);
            b.Tube(at + new Vector3(0, 0.76f, -0.2f) * s, at + new Vector3(0, 0.74f, -0.45f) * s, 0.05f * s, 0.005f, Art.Hex(0xff8a1f), 8);
            b.Ball(at + new Vector3(-0.08f, 0.84f, -0.2f) * s, 0.035f * s, Art.Hex(0x20242c), 6);
            b.Ball(at + new Vector3(0.08f, 0.84f, -0.2f) * s, 0.035f * s, Art.Hex(0x20242c), 6);
            b.Tube(at + Vector3.up * 0.92f * s, at + Vector3.up * 1.18f * s, 0.15f * s, 0.13f * s, Art.Hex(0x33363f), 10);
            b.Tube(at + Vector3.up * 0.57f * s, at + Vector3.up * 0.63f * s, 0.22f * s, 0.2f * s, Art.Hex(0xe0344a), 12);
        }

        private static void Pine(MeshBuilder b, Vector3 at, float s)
        {
            b.Tube(at, at + Vector3.up * 0.3f * s, 0.1f * s, 0.1f * s, Art.Hex(0x6a4028), 8);
            for (int i = 0; i < 3; i++)
            {
                float y = 0.25f + 0.34f * i, r = 0.5f - 0.11f * i;
                b.Tube(at + Vector3.up * y * s, at + Vector3.up * (y + 0.5f) * s, r * s, 0.02f, Art.Hex(0x1f6a58), 10);
                b.Tube(at + Vector3.up * (y + 0.3f) * s, at + Vector3.up * (y + 0.52f) * s, r * 0.46f * s, 0.01f, Color.white, 10, false);
            }
        }

        private static void Lollipop(MeshBuilder b, Vector3 at, float s, int kind)
        {
            b.Tube(at, at + Vector3.up * 0.8f * s, 0.035f * s, 0.035f * s, Color.white, 8);
            var head = at + Vector3.up * 1.05f * s;
            var c = kind == 0 ? Art.Hex(0xff4f7a) : kind == 1 ? Art.Hex(0x4fd0c0) : Art.Hex(0xffb21f);
            b.Ball(head, new Vector3(0.36f, 0.36f, 0.11f) * s, c, 16);
            b.Ball(head + Vector3.back * 0.05f * s, new Vector3(0.24f, 0.24f, 0.09f) * s, Color.white, 14);
            b.Ball(head + Vector3.back * 0.1f * s, new Vector3(0.12f, 0.12f, 0.07f) * s, c, 12);
        }

        private static void Gumdrop(MeshBuilder b, Vector3 at, float s, Color c)
        {
            b.Tube(at, at + Vector3.up * 0.22f * s, 0.27f * s, 0.2f * s, c, 14);
            b.Ball(at + Vector3.up * 0.22f * s, new Vector3(0.2f, 0.17f, 0.2f) * s, c, 14);
        }

        private static void Sprinkles(MeshBuilder b, Vector3 at, float s, Random random)
        {
            for (int i = 0; i < 9; i++)
            {
                var p = at + new Vector3((float)random.NextDouble() - 0.5f, 0.03f, (float)random.NextDouble() - 0.5f) * 0.9f * s;
                var d = Quaternion.Euler(0, random.Next(180), 0) * Vector3.right * 0.09f * s;
                b.Tube(p - d, p + d, 0.03f * s, 0.03f * s, Color.HSVToRGB((float)random.NextDouble(), 0.7f, 1f), 6);
            }
        }
    }
}
