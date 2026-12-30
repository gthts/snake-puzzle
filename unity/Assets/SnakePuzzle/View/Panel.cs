using System;
using System.Collections.Generic;
using UnityEngine;

namespace SnakePuzzle.View
{
    /// <summary>
    /// Zum Spieler zurückgelehntes Schild mit Knöpfen, auf die man mit dem Stab (oder der Maus) zeigt.
    /// Lokal liegt es in der xy-Ebene, die Vorderseite bei −z.
    /// </summary>
    public sealed class Panel
    {
        public sealed class Button
        {
            public Rect Area;
            public Action Click;
            public Transform Node;
            public TextMesh Label;
            public MeshRenderer Plate;
            public float Grow;
        }

        public readonly Transform Root;
        public readonly List<Button> Buttons = new List<Button>();
        public readonly Vector2 Size;
        private readonly Material _lit;

        public Panel(Transform parent, string name, Vector2 size, Color back, Color rim)
        {
            Size = size;
            Root = Art.Node(name, parent);
            _lit = new Material(Art.Toon);
            _lit.SetFloat("_Glow", 0.3f);
            _lit.SetColor("_Color", new Color(1.25f, 1.25f, 1.25f, 1));
            if (size.x <= 0) return;
            var b = new MeshBuilder { Grain = Grain.Plain };
            Slab(b, size, 0.14f, 0.45f, rim);
            b.At(new Vector3(0, 0, -0.06f));
            Slab(b, size - Vector2.one * 0.3f, 0.06f, 0.34f, back);
            Art.Part("Grund", Root, b.Build());
        }

        /// <summary>Platte mit runden Ecken in der xy-Ebene.</summary>
        private static void Slab(MeshBuilder b, Vector2 size, float depth, float r, Color c)
        {
            r = Mathf.Min(r, size.y / 2);
            b.Box(Vector3.zero, new Vector3(size.x - 2 * r, size.y, depth), c);
            b.Box(Vector3.zero, new Vector3(size.x, size.y - 2 * r, depth), c);
            for (int x = -1; x <= 1; x += 2)
                for (int y = -1; y <= 1; y += 2)
                {
                    var at = new Vector3(x * (size.x / 2 - r), y * (size.y / 2 - r), 0);
                    b.Tube(at + Vector3.back * depth / 2, at + Vector3.forward * depth / 2, r, r, c, 16);
                }
        }

        public TextMesh Text(string text, float height, Color color, float x, float y, float maxWidth = 0)
        {
            var label = Art.Label(Root, text, height, color, new Vector3(x, y, -0.12f));
            if (maxWidth > 0) Art.Fit(label, maxWidth);
            return label;
        }

        public Button Add(string text, float x, float y, float width, float height, Color color, Action click)
        {
            var node = Art.Node("Knopf " + text, Root, new Vector3(x, y, -0.16f));
            var b = new MeshBuilder { Grain = Grain.Plain };
            b.At(new Vector3(0, -0.08f, 0.04f));
            Slab(b, new Vector2(width, height), 0.08f, height * 0.4f, color * 0.55f);
            b.At(new Vector3(0, 0, -0.04f));
            Slab(b, new Vector2(width, height), 0.1f, height * 0.4f, color);
            var plate = Art.Attach(Art.Node("Platte", node), b.Build());
            var label = Art.Label(node, text, height * 0.52f, Color.white, new Vector3(0, 0, -0.12f));
            var shade = Art.Label(node, text, height * 0.52f, new Color(0, 0, 0, 0.55f), new Vector3(0.035f, -0.04f, -0.105f));
            Art.Fit(label, width - 0.25f);
            shade.transform.localScale = label.transform.localScale;
            var button = new Button { Area = new Rect(x - width / 2, y - height / 2, width, height), Click = click, Node = node, Label = label, Plate = plate };
            Buttons.Add(button);
            return button;
        }

        public bool Visible
        {
            get => Root.gameObject.activeSelf;
            set => Root.gameObject.SetActive(value);
        }

        /// <summary>Trifft der Strahl das Schild? Dann auch, welchen Knopf.</summary>
        public bool Hit(Ray ray, out Vector3 point, out Button button)
        {
            button = null;
            point = default;
            if (!Visible) return false;
            var plane = new Plane(Root.forward, Root.position - Root.forward * 0.2f * Root.lossyScale.z);
            if (!plane.Raycast(ray, out float t)) return false;
            point = ray.GetPoint(t);
            var local = Root.InverseTransformPoint(point);
            foreach (var b in Buttons)
                if (b.Area.Contains(new Vector2(local.x, local.y))) { button = b; return true; }
            return Size.x > 0 && Mathf.Abs(local.x) < Size.x / 2 && Mathf.Abs(local.y) < Size.y / 2;
        }

        public void Update(float dt, Button first, Button second)
        {
            foreach (var b in Buttons)
            {
                bool lit = b == first || b == second;
                b.Grow = Mathf.MoveTowards(b.Grow, lit ? 1f : 0f, dt * 8f);
                b.Node.localScale = Vector3.one * (1f + 0.08f * b.Grow);
                var material = lit ? _lit : Art.Toon;
                if (b.Plate.sharedMaterial != material) b.Plate.sharedMaterial = material;
            }
        }

        public void Destroy()
        {
            UnityEngine.Object.Destroy(Root.gameObject);
            UnityEngine.Object.Destroy(_lit);
        }
    }
}
