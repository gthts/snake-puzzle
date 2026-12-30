using System;
using SnakePuzzle.Sim;
using SnakePuzzle.View;
using UnityEngine;

namespace SnakePuzzle.Play
{
    /// <summary>Alle Schilder: Hauptmenü mit Titel, Pult im Spiel, Pause und Siegerschild.</summary>
    public sealed class Screens
    {
        public static readonly string[] ShapeNames = { "Dreiecke", "Vierecke", "Fünfecke", "Sechsecke" };
        public static readonly string[] SizeNames = { "Klein", "Mittel", "Groß", "Riesig" };

        public readonly Transform Root;
        public readonly Panel Menu, Pult, Pause, End;

        private readonly TextMesh _shape, _size, _theme;
        private readonly Transform[] _volume = new Transform[10], _pauseVolume = new Transform[10];
        private readonly Transform[] _letters;
        private readonly Vector3[] _letterHome;
        private readonly Snake _mascot;
        private float _time;

        private static readonly Color Back = Art.Hex(0x3b2a5e), Rim = Art.Hex(0xffc93c), Cream = Art.Hex(0xfff1c9),
            Green = Art.Hex(0x35a852), Blue = Art.Hex(0x3d7bd9), Orange = Art.Hex(0xf08a24), Red = Art.Hex(0xd6455b), Violet = Art.Hex(0x8a5ac9);

        public Screens(Transform parent, GameApp app)
        {
            Root = Art.Node("Schilder", parent);

            // ---- Hauptmenü
            Menu = new Panel(Root, "Hauptmenü", new Vector2(9.8f, 7f), Back, Rim);
            Menu.Root.localPosition = new Vector3(0, 2.3f, -4.1f);
            Menu.Root.localRotation = Quaternion.Euler(55, 0, 0);
            const string title = "SNAKE PUZZLE";
            _letters = new Transform[title.Length];
            _letterHome = new Vector3[title.Length];
            float x = -3.75f;
            for (int i = 0; i < title.Length; i++)
            {
                float width = title[i] == ' ' ? 0.35f : 0.68f;
                var home = new Vector3(x + width / 2, 2.55f, -0.22f);
                x += width;
                var node = Art.Node("Buchstabe", Menu.Root, home);
                string c = title[i].ToString();
                Art.Label(node, c, 1.05f, i < 5 ? Art.Hex(0x8dea4a) : Art.Hex(0xffd23f), Vector3.zero);
                Art.Label(node, c, 1.05f, Art.Hex(0x12301a), new Vector3(0.07f, -0.08f, 0.06f));
                _letters[i] = node;
                _letterHome[i] = home;
            }

            Menu.Text("Feld", 0.45f, Cream, -3.4f, 1.3f);
            Menu.Add("<", -1.7f, 1.3f, 0.8f, 0.8f, Blue, () => app.ChangeShape(-1));
            _shape = Menu.Text("", 0.55f, Color.white, 0.9f, 1.3f);
            Menu.Add(">", 3.5f, 1.3f, 0.8f, 0.8f, Blue, () => app.ChangeShape(1));

            Menu.Text("Größe", 0.45f, Cream, -3.4f, 0.3f);
            Menu.Add("<", -1.7f, 0.3f, 0.8f, 0.8f, Blue, () => app.ChangeSize(-1));
            _size = Menu.Text("", 0.52f, Color.white, 0.9f, 0.3f);
            Menu.Add(">", 3.5f, 0.3f, 0.8f, 0.8f, Blue, () => app.ChangeSize(1));

            Menu.Text("Musik", 0.45f, Cream, -3.4f, -0.7f);
            Menu.Add("−", -1.7f, -0.7f, 0.8f, 0.8f, Violet, () => app.ChangeVolume(-1));
            Bars(Menu, _volume, -0.72f, -0.7f);
            Menu.Add("+", 3.5f, -0.7f, 0.8f, 0.8f, Violet, () => app.ChangeVolume(1));

            Menu.Add("Spielen", -0.9f, -1.95f, 4.6f, 1.15f, Green, app.StartGame);
            Menu.Add("Beenden", 3.0f, -1.95f, 2.4f, 0.8f, Red, app.Quit);
            _theme = Menu.Text("", 0.27f, Art.Hex(0xb9a8e6), 0, -2.95f, 9f);

            var trail = Art.Node("Menüschlange", Menu.Root, new Vector3(0, 0, -0.1f));
            trail.localRotation = Quaternion.Euler(-90, 0, 0);
            _mascot = new Snake(trail, new[] { new Vector3(-4.9f, 0, -3.5f), new Vector3(-4.9f, 0, 3.5f), new Vector3(4.9f, 0, 3.5f), new Vector3(4.9f, 0, -3.5f) }, 0.13f, 0.9f)
            { Length = 7f };

            // ---- Pult während des Spiels
            Pult = new Panel(Root, "Pult", new Vector2(10.4f, 1.55f), Back, Rim);
            Pult.Root.localRotation = Quaternion.Euler(50, 0, 0);
            Pult.Text("Abzug halten und ziehen: Wand ausreißen", 0.31f, Cream, 0, 0.47f, 9.8f);
            Pult.Add("1  Zurück", -3.75f, -0.2f, 2.3f, 0.78f, Blue, app.Undo);
            Pult.Add("2  Vor", -1.25f, -0.2f, 2.3f, 0.78f, Blue, app.Redo);
            Pult.Add("X  Lösung", 1.25f, -0.2f, 2.3f, 0.78f, Orange, app.ToggleSolution);
            Pult.Add("Menü", 3.75f, -0.2f, 2.3f, 0.78f, Violet, app.OpenPause);

            // ---- Pause
            Pause = new Panel(Root, "Pause", new Vector2(6.6f, 6.6f), Back, Rim);
            Pause.Root.localPosition = new Vector3(0, 2.3f, -3.8f);
            Pause.Root.localRotation = Quaternion.Euler(55, 0, 0);
            Pause.Text("Pause", 0.75f, Rim, 0, 2.6f);
            Pause.Add("Weiter", 0, 1.55f, 4.8f, 0.85f, Green, app.Resume);
            Pause.Add("Neu anfangen", 0, 0.5f, 4.8f, 0.85f, Blue, app.Again);
            Pause.Add("Neues Puzzle", 0, -0.55f, 4.8f, 0.85f, Orange, app.NewOne);
            Pause.Add("−", -2.5f, -1.6f, 0.75f, 0.75f, Violet, () => app.ChangeVolume(-1));
            Bars(Pause, _pauseVolume, -1.6f, -1.6f);
            Pause.Add("+", 2.5f, -1.6f, 0.75f, 0.75f, Violet, () => app.ChangeVolume(1));
            Pause.Add("Hauptmenü", 0, -2.65f, 4.8f, 0.85f, Red, app.ToMenu);

            // ---- nach dem Sieg
            End = new Panel(Root, "Geschafft", new Vector2(10.2f, 3f), Back, Rim);
            End.Root.localRotation = Quaternion.Euler(52, 0, 0);
            End.Text("Geschafft!", 0.85f, Rim, 0, 0.75f);
            End.Add("Nochmal", -3.3f, -0.6f, 3f, 0.95f, Blue, app.Again);
            End.Add("Neues Puzzle", 0, -0.6f, 3.2f, 0.95f, Green, app.NewOne);
            End.Add("Hauptmenü", 3.3f, -0.6f, 3f, 0.95f, Red, app.ToMenu);
        }

        private static void Bars(Panel panel, Transform[] bars, float left, float y)
        {
            var mesh = new MeshBuilder { Grain = Grain.Plain }.Box(Vector3.zero, new Vector3(0.24f, 0.55f, 0.08f), Color.white).Build();
            for (int i = 0; i < bars.Length; i++)
            {
                bars[i] = Art.Part("Balken", panel.Root, mesh, new Vector3(left + 0.36f * i, y, -0.14f), new Material(Art.Toon));
            }
        }

        public void Show(int shape, int size, int fields, string theme, float volume)
        {
            _shape.text = ShapeNames[shape];
            _size.text = SizeNames[size] + " · " + fields + " Felder";
            Art.Fit(_size, 3.9f);
            _theme.text = "Thema: " + theme + "      bald auch: Kites";
            Art.Fit(_theme, 9f);
            for (int i = 0; i < 10; i++)
            {
                bool on = i < Mathf.RoundToInt(volume * 10);
                foreach (var bar in new[] { _volume[i], _pauseVolume[i] })
                {
                    bar.localScale = new Vector3(1, on ? 0.55f + 0.05f * i : 0.25f, 1);
                    bar.GetComponent<MeshRenderer>().material.SetColor("_Color", on ? Art.Hex(0x7dff8a) : Art.Hex(0x6a5a90));
                }
            }
        }

        public void Update(float dt)
        {
            _time += dt;
            if (!Menu.Visible) return;
            for (int i = 0; i < _letters.Length; i++)
            {
                float t = _time * 3f - i * 0.45f;
                _letters[i].localPosition = _letterHome[i] + new Vector3(0, Mathf.Sin(t) * 0.09f, 0);
                _letters[i].localRotation = Quaternion.Euler(0, 0, Mathf.Sin(t * 0.7f) * 6f);
            }
            _mascot.Head += dt * 2.6f;
            _mascot.Update(dt);
        }
    }
}
