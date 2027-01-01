using System;
using System.Collections.Generic;
using System.Linq;
using SnakePuzzle.Audio;
using SnakePuzzle.Platform;
using SnakePuzzle.Sim;
using Grid = SnakePuzzle.Sim.Grid;
using SnakePuzzle.View;
using UnityEngine;
using Random = UnityEngine.Random;

namespace SnakePuzzle.Play
{
    public enum State { Menu, Playing, Paused, Winning, Done, Help }

    /// <summary>Spielablauf: Hauptmenü mit Vorschau, Knobeln, Pause, Schlangenfest.</summary>
    public sealed class GameApp : MonoBehaviour
    {
        /// <summary>So weit (Spieleinheiten, 20 je Meter) muss gezogen werden, bis eine Wand reißt.</summary>
        public const float Pull = 0.8f;
        /// <summary>So lange nach einem Ausreißen setzt kein Abzug eine Wand wieder ein.</summary>
        public const float RestoreLock = 0.3f;
        /// <summary>So lange muss der Zeiger vor dem Abziehen auf einem Grundstein ruhen.</summary>
        public const float RestoreDwell = 0.2f;
        /// <summary>So weit darf der Zeiger beim Verharren zittern (je Wandmaß K).</summary>
        public const float RestoreDrift = 0.3f;
        /// <summary>Erst so weit weg gilt der Zug am Grundstein als Rupfen (je K): der Abzug verreißt den Stab.</summary>
        public const float RestoreCancel = 0.55f;
        private static readonly int Shapes = Enum.GetValues(typeof(Shape)).Length;

        public State State { get; private set; }
        public BoardView View { get; private set; }
        public Sound Sound { get; private set; }
        public Screens Screens { get; private set; }
        public Camera Screen { get; private set; }
        public Shape Shape { get; private set; }
        public int Size { get; private set; }
        public int ThemeIndex { get; private set; }
        public float Yaw { get; private set; }
        public Snake Snake { get; private set; }
        public Snake SecondSnake { get; private set; }

        /// <summary>0 und 1: Stäbe, 2: Maus, 3: Selbsttest.</summary>
        public readonly Pointer[] Pointers = { new Pointer(), new Pointer(), new Pointer(), new Pointer() };
        public bool TestRun { get; private set; }

        private TiltFiveRig _rig;
        private Transform _world, _table;
        private Decor _decor;
        private readonly Transform[] _beams = new Transform[2], _dots = new Transform[2];
        private readonly List<(Transform node, Vector3 velocity, float spin, float age)> _confetti = new List<(Transform, Vector3, float, float)>();
        private Mesh[] _confettiMeshes;
        private float _party;
        private bool _closed;
        private Vector3 _lastMouse;
        private float _mouseIdle;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Boot() => new GameObject("SnakePuzzle").AddComponent<GameApp>();

        private void Awake()
        {
            var args = Environment.GetCommandLineArgs();
            TestRun = args.Contains("-selftest");
            bool mute = TestRun || args.Contains("-stumm");
            // Testläufe belegen keine Brillen.
            bool glasses = !args.Contains("-ohnebrille") && !TestRun;
            Application.targetFrameRate = 60;
            QualitySettings.antiAliasing = 4;
            QualitySettings.shadows = ShadowQuality.Disable;
            Application.runInBackground = true;

            Screen = new GameObject("Bildschirm").AddComponent<Camera>();
            Screen.clearFlags = CameraClearFlags.SolidColor;
            Screen.backgroundColor = new Color(0.09f, 0.07f, 0.15f);
            Screen.fieldOfView = 42f;
            Screen.nearClipPlane = 0.3f;
            Screen.farClipPlane = 200f;
            // fast senkrechte Draufsicht
            Screen.transform.position = new Vector3(0, 21f, -6.6f);
            Screen.transform.LookAt(new Vector3(0, 0, 0.1f));
            Screen.gameObject.AddComponent<AudioListener>();

            if (glasses)
            {
                try { _rig = new TiltFiveRig(Screen); }
                catch (Exception ex) { Debug.LogWarning("Tilt Five nicht verfügbar: " + ex.Message); }
            }
            Sound = gameObject.AddComponent<Sound>();
            Sound.Init(mute, _rig != null);

            // Testläufe haben eine feste Sprache und rühren die gespeicherte Wahl nicht an.
            L.Init(TestRun ? "de" : null);
            _world = new GameObject("Welt").transform;
            Screens = new Screens(_world, this);
            for (int i = 0; i < 2; i++)
            {
                var color = i == 0 ? Art.Hex(0x66e0ff, 0.55f) : Art.Hex(0xff8adf, 0.55f);
                _beams[i] = Art.Part("Strahl", _world, new MeshBuilder().Tube(Vector3.zero, Vector3.forward, 0.025f, 0.012f, color, 6, false).Build(), default, Art.Glow);
                _dots[i] = Art.Part("Zielpunkt", _world, new MeshBuilder().Ring(Vector3.zero, 0.09f, 0.16f, color, color, 20).Ball(Vector3.zero, 0.05f, color, 8).Build(), default, Art.Glow);
                _beams[i].gameObject.SetActive(false);
                _dots[i].gameObject.SetActive(false);
                Seats.Share(_beams[i], i);
                Seats.Share(_dots[i], i);
            }
            Screen.cullingMask = Seats.ScreenMask;
            _confettiMeshes = new[] { 0xff5a6a, 0xffd23f, 0x5ad86a, 0x4fb8ff, 0xd070ff }
                .Select(c => new MeshBuilder { Grain = Grain.Plain }.Box(Vector3.zero, new Vector3(0.22f, 0.03f, 0.13f), Art.Hex(c)).Build()).ToArray();

            // "form" bis 1.0.x: 0 = Sechsecke, 1 = Fünfecke
            var old = PlayerPrefs.GetInt("form", 0) == 1 ? Shape.Cairo : Shape.Honeycomb;
            Shape = TestRun ? Shape.Square : (Shape)Mathf.Clamp(PlayerPrefs.GetInt("feld", (int)old), 0, Shapes - 1);
            Size = Mathf.Clamp(TestRun ? 1 : PlayerPrefs.GetInt("groesse", 1), 0, Grid.SizeCount - 1);
            ThemeIndex = TestRun ? 0 : Random.Range(0, Theme.All.Length);
            Twins = !TestRun && PlayerPrefs.GetInt("zwilling", 0) == 1;
            NewPuzzle(Seed());
            Show(State.Menu);
            PlaceBoard(1000f);
            if (TestRun) gameObject.AddComponent<SelfTest>().App = this;
        }

        private int Seed() => TestRun ? 4711 + Size * 31 + (int)Shape : Random.Range(1, int.MaxValue);

        // ---- Rätsel ---------------------------------------------------------

        private void NewPuzzle(int seed) => Build(Puzzle.Generate(Shape, Size, seed, Twin));

        /// <summary>Wunsch aus dem Menü; gespielt werden die Zwillinge nur auf Fünfecken, Drachen und im Korbgeflecht.</summary>
        public bool Twins;
        public bool Twin => Twins && Grid.Twins(Shape);

        public void ChangeMode(int step)
        {
            Twins = !Twin;
            // Kreuzen können sich die Schlangen nur an Ecken mit vier Wänden: sonst geht es zu den Fünfecken.
            if (Twins && !Grid.Twins(Shape))
            {
                Shape = Shape.Cairo;
                if (!TestRun) PlayerPrefs.SetInt("feld", (int)Shape);
            }
            if (!TestRun) PlayerPrefs.SetInt("zwilling", Twins ? 1 : 0);
            NewPuzzle(Seed());
        }

        private void Build(Puzzle puzzle)
        {
            View?.Destroy();
            Snake = SecondSnake = null;
            ClearConfetti();
            foreach (var p in Pointers) p.Wall = -1;
            var theme = Theme.All[ThemeIndex];
            View = new BoardView(_world, new Board(puzzle), theme);
            BuildDecor();
            View.Face(Yaw);
            UpdateTexts();
            PlaceBoard(1000f);
        }

        /// <summary>Schmuck um das Feld, in Blickrichtung des Sitzenden gebaut und mit ihr gedreht.</summary>
        private void BuildDecor()
        {
            if (_decor != null)
            {
                _decor.Root.gameObject.SetActive(false);
                Destroy(_decor.Root.gameObject);
            }
            var puzzle = View.Board.Puzzle;
            bool sideways = Mathf.Abs(Mathf.Sin(Yaw * Mathf.Deg2Rad)) > 0.5f;
            float w = (sideways ? puzzle.Grid.Height : puzzle.Grid.Width) * View.Scale;
            float h = (sideways ? puzzle.Grid.Width : puzzle.Grid.Height) * View.Scale;
            _decor = new Decor(_world, Theme.All[ThemeIndex], new Rect(-w / 2, GameZ - h / 2, w, h),
                new Rect(-w * MenuScale / 2, MenuZ - h * MenuScale / 2, w * MenuScale, h * MenuScale), puzzle.Seed);
            _decor.Root.localRotation = Quaternion.Euler(0, Yaw, 0);
        }

        /// <summary>Für den Selbsttest: Thema und Sitzplatz wählen; meldet, ob das Feld frei von Deko ist.</summary>
        public bool TestDecor(int theme, float yaw)
        {
            ThemeIndex = theme;
            Yaw = yaw;
            Build(View.Board.Puzzle);
            var turn = Quaternion.Euler(0, Yaw, 0);
            var grid = View.Board.Puzzle.Grid;
            // Lage im Spiel, unabhängig von der gerade laufenden Überblendung
            var field = new Bounds(turn * new Vector3(0, 0, GameZ), new Vector3(grid.Width, 1, grid.Height) * View.Scale);
            return _decor.Clear(field);
        }

        private const float GameZ = 0.8f, MenuZ = 4.1f, MenuScale = 0.64f;

        /// <summary>Im Menü rückt das Brett verkleinert nach hinten, damit man es neben dem Schild sieht.</summary>
        private void PlaceBoard(float dt)
        {
            if (View == null) return;
            var turn = Quaternion.Euler(0, Yaw, 0);
            bool menu = State == State.Menu || State == State.Help;
            var position = turn * new Vector3(0, menu ? 0.02f : 0.01f, menu ? MenuZ : State == State.Winning || State == State.Done ? 1.1f : GameZ);
            float scale = menu ? MenuScale : 1f;
            float t = 1f - Mathf.Exp(-6f * dt);
            View.Root.localPosition = Vector3.Lerp(View.Root.localPosition, position, t);
            View.Root.localScale = Vector3.Lerp(View.Root.localScale, Vector3.one * scale, t);
        }

        private void UpdateTexts() =>
            Screens.Show((int)Shape, Size, View.Board.Puzzle.Grid.Faces.Count, ThemeIndex, Sound.MusicVolume, Twin);

        // ---- Befehle der Schilder -------------------------------------------

        public void ChangeShape(int step)
        {
            Shape = (Shape)(((int)Shape + step + Shapes) % Shapes);
            if (!TestRun) PlayerPrefs.SetInt("feld", (int)Shape);
            NewPuzzle(Seed());
        }

        public void ChangeSize(int step)
        {
            Size = (Size + step + Grid.SizeCount) % Grid.SizeCount;
            if (!TestRun) PlayerPrefs.SetInt("groesse", Size);
            NewPuzzle(Seed());
        }

        public void ChangeVolume(int step)
        {
            Sound.MusicVolume += step * 0.1f;
            UpdateTexts();
        }

        public void ChangeLanguage(int step)
        {
            L.Step(step, !TestRun);
            // Alle Schilder neu beschriften: am einfachsten neu bauen.
            Screens.Root.gameObject.SetActive(false);
            Destroy(Screens.Root.gameObject);
            Screens = new Screens(_world, this);
            UpdateTexts();
            Show(State);
        }

        public void StartGame() => Show(State.Playing);
        public void OpenHelp() => Show(State.Help);
        public void CloseHelp() => Show(State.Menu);
        public void Resume() => Show(State.Playing);

        public void OpenPause()
        {
            if (State == State.Playing) Show(State.Paused);
        }

        public void Again()
        {
            Build(View.Board.Puzzle);
            Show(State.Playing);
        }

        public void NewOne()
        {
            NextTheme();
            NewPuzzle(Seed() + (TestRun ? 1 : 0));
            Show(State.Playing);
        }

        public void ToMenu()
        {
            NextTheme();
            NewPuzzle(Seed());
            Show(State.Menu);
        }

        private void NextTheme() => ThemeIndex = (ThemeIndex + 1 + (TestRun ? 0 : Random.Range(0, Theme.All.Length - 1))) % Theme.All.Length;

        public void Quit()
        {
            PlayerPrefs.Save();
            Application.Quit();
        }

        public void Undo() => History(View.Board.Undo(), "undo");
        public void Redo() => History(View.Board.Redo(), "redo");

        private void History(int[] edges, string sound)
        {
            if (State != State.Playing || edges == null) return;
            Sound.Play(sound, 0.8f);
            LetGo(edges);
            foreach (int edge in edges) View.Changed(edge, new Vector3(Random.Range(-1f, 1f), 0, 1f));
            CheckSolved();
        }

        public void ToggleSolution()
        {
            if (State == State.Playing) View.SolutionShown = !View.SolutionShown;
        }

        private void Show(State state)
        {
            State = state;
            Screens.Menu.Visible = state == State.Menu;
            Screens.Pult.Visible = state == State.Playing;
            Screens.Pause.Visible = state == State.Paused;
            Screens.End.Visible = state == State.Done;
            Screens.Help.Visible = state == State.Help;
            foreach (var p in Pointers)
            {
                if (p.Wall >= 0) View.Snap(p.Wall);
                p.Wall = -1;
                p.Over = null;
            }
            View.Release();
        }

        // ---- je Bild --------------------------------------------------------

        /// <summary>So lange bleibt ein Fehler unbemerkt, dann zischt es in diesem Abstand.</summary>
        public const float HissAfter = 120f, HissEvery = 30f;
        /// <summary>Spielzeit, seit ein Fehler auf dem Brett steht (Pausen zählen nicht).</summary>
        public float WrongFor;
        public int Hisses { get; private set; }
        private float _hissAt = HissAfter;

        private void Hint()
        {
            if (!View.Board.Wrong) { WrongFor = 0; _hissAt = HissAfter; return; }
            if (State != State.Playing || (WrongFor += Time.unscaledDeltaTime) < _hissAt) return;
            _hissAt += HissEvery;
            Hisses++;
            Sound.Play("zischen", 0.5f);
        }

        private void Update()
        {
            float dt = Mathf.Min(Time.deltaTime, 0.05f);
            _rig?.Place();
            Sit();
            Report();
            ReadWands();
            ReadMouse();
            for (int i = 0; i < Pointers.Length; i++)
                if (i < 3 || TestRun) Operate(Pointers[i], i, dt);
            if (State == State.Winning || State == State.Done) Celebrate(dt);
            PlaceBoard(dt);
            View.Update(dt);
            _decor.Update(dt);
            Screens.Update(dt);
            UpdatePanels(dt);
            Confetti(dt);
            Hint();
        }

        /// <summary>Schilder und Zahlen zu der Brettseite drehen, an der Spieler 1 sitzt.</summary>
        private void Sit()
        {
            // Spieler 1 bestimmt die Leserichtung; spielt nur die zweite Brille, dann sie.
            if (_rig == null) return;
            int seat = _rig.Connected(0) ? 0 : 1;
            if (!_rig.Connected(seat) || !_rig.TryEye(seat, out var eye)) return;
            var current = Quaternion.Euler(0, Yaw, 0) * Vector3.forward;
            var toCenter = new Vector2(-eye.x, -eye.z);
            if (toCenter.magnitude < 3f) return;
            var candidate = Mathf.Abs(toCenter.x) > Mathf.Abs(toCenter.y)
                ? new Vector3(Mathf.Sign(toCenter.x), 0, 0) : new Vector3(0, 0, Mathf.Sign(toCenter.y));
            var direction = new Vector2(candidate.x, candidate.z);
            // erst bei deutlichem Wechsel umschwenken
            if (Vector2.Dot(toCenter, direction) < Vector2.Dot(toCenter, new Vector2(current.x, current.z)) * 1.25f) return;
            float yaw = Mathf.Repeat(Mathf.Round(Mathf.Atan2(candidate.x, candidate.z) * Mathf.Rad2Deg), 360f);
            if (Mathf.Abs(Mathf.DeltaAngle(yaw, Yaw)) < 1f) return;
            Yaw = yaw;
            View.Face(Yaw);
            BuildDecor();
        }

        private float _reportIn;

        /// <summary>Alle paar Sekunden festhalten, was die Brillen sehen (Player.log).</summary>
        private void Report()
        {
            if (_rig == null || (_reportIn -= Time.unscaledDeltaTime) > 0) return;
            _reportIn = 4f;
            for (int i = 0; i < 2; i++)
                if (_rig.Connected(i)) Debug.Log($"SICHT {State}, Richtung {Yaw:F0}: {_rig.Describe(i)}");
        }

        private void UpdatePanels(float dt)
        {
            Screens.Root.localRotation = Quaternion.Euler(0, Yaw, 0);
            var grid = View.Board.Puzzle.Grid;
            bool sideways = Mathf.Abs(Mathf.Sin(Yaw * Mathf.Deg2Rad)) > 0.5f;
            float half = (sideways ? grid.Width : grid.Height) * View.Scale / 2;
            float near = Mathf.Max(6f, half - GameZ + 1.1f);
            Screens.Pult.Root.localPosition = new Vector3(0, 0.62f, -near);
            Screens.End.Root.localPosition = new Vector3(0, 1.3f, -near);
            var shown = new[] { Screens.Menu, Screens.Pult, Screens.Pause, Screens.End, Screens.Help };
            foreach (var panel in shown)
                if (panel.Visible) panel.Update(dt, Pointers[0].Over ?? Pointers[2].Over ?? Pointers[3].Over, Pointers[1].Over);
        }

        /// <summary>Selbsttest: Er führt die beiden Stäbe selbst.</summary>
        public bool FakeWands;

        private void ReadWands()
        {
            if (FakeWands) return;
            for (int i = 0; i < 2; i++)
            {
                var p = Pointers[i];
                var w = _rig != null ? _rig.Read(i) : default;
                p.Active = w.Connected && w.HasPose;
                // Die Tasten zählen auch, wenn die Brille den Stab gerade nicht sieht.
                p.Feed(w.Connected ? w.Trigger : 0, w.Connected ? w.Held : Buttons.None, w.Connected ? w.Stick : Vector2.zero);
                if (w.Tracked)
                {
                    p.Ray = new Ray(w.World, w.Rotation * Vector3.forward);
                    p.Grip = w.World;
                }
            }
        }

        private void ReadMouse()
        {
            var p = Pointers[2];
            if (TestRun) { p.Active = false; return; }
            var mouse = UnityEngine.Input.mousePosition;
            bool button = UnityEngine.Input.GetMouseButton(0);
            // Die Maus zählt erst, wenn sie benutzt wird; sonst stünde ihr Balken neben dem Stab.
            bool used = button || (mouse - _lastMouse).sqrMagnitude > 4f;
            if (used) p.Active = Application.isFocused;
            _mouseIdle = used ? 0 : _mouseIdle + Time.unscaledDeltaTime;
            // Liegt die Maus still und zeigt ein Stab, gehört ihm der Zeiger wieder.
            if (_mouseIdle > 2f && Pointers[0].Active && p.Wall < 0) { p.Active = false; p.Over = null; }
            _lastMouse = mouse;
            p.Ray = Screen.ScreenPointToRay(mouse);
            var held = Buttons.None;
            if (UnityEngine.Input.GetKey(KeyCode.Alpha1) || UnityEngine.Input.GetKey(KeyCode.Keypad1)) held |= Buttons.One;
            if (UnityEngine.Input.GetKey(KeyCode.Alpha2) || UnityEngine.Input.GetKey(KeyCode.Keypad2)) held |= Buttons.Two;
            if (UnityEngine.Input.GetKey(KeyCode.X)) held |= Buttons.X;
            if (UnityEngine.Input.GetKey(KeyCode.Escape)) held |= Buttons.Menu;
            if (UnityEngine.Input.GetKey(KeyCode.Return)) held |= Buttons.A;
            var stick = new Vector2(
                (UnityEngine.Input.GetKey(KeyCode.RightArrow) ? 1 : 0) - (UnityEngine.Input.GetKey(KeyCode.LeftArrow) ? 1 : 0),
                (UnityEngine.Input.GetKey(KeyCode.UpArrow) ? 1 : 0) - (UnityEngine.Input.GetKey(KeyCode.DownArrow) ? 1 : 0));
            p.Feed(button && Application.isFocused ? 1f : 0f, held, stick);
            Ray ray = p.Ray;
            if (new Plane(Vector3.up, new Vector3(0, BoardView.AimHeight, 0)).Raycast(ray, out float t)) p.Grip = ray.GetPoint(t);
        }

        private Panel Front() => State == State.Menu ? Screens.Menu : State == State.Playing ? Screens.Pult
            : State == State.Paused ? Screens.Pause : State == State.Done ? Screens.End : State == State.Help ? Screens.Help : null;

        private void Operate(Pointer p, int index, float dt)
        {
            if (p.Tapped(Buttons.Menu) || p.Tapped(Buttons.B))
            {
                if (State == State.Playing) { Sound.Play("ui_ok", 0.7f); OpenPause(); return; }
                if (State == State.Paused) { Sound.Play("ui_ok", 0.7f); Resume(); return; }
                if (State == State.Help) { Sound.Play("ui_ok", 0.7f); CloseHelp(); return; }
            }
            if (State == State.Playing)
            {
                if (p.Tapped(Buttons.X)) ToggleSolution();
                Repeating(p, dt);
                if (State != State.Playing) return;
            }

            var panel = Front();
            Vector3 point = default;
            Panel.Button button = null;
            bool onPanel = p.Active && panel != null && panel.Hit(p.Ray, out point, out button);
            int wall = -1;
            bool onBoard = false;
            if (p.Active && !onPanel && new Plane(Vector3.up, new Vector3(0, BoardView.AimHeight, 0)).Raycast(p.Ray, out float distance))
            {
                point = p.Ray.GetPoint(distance);
                onBoard = true;
                if (State == State.Playing) wall = View.Nearest(point);
            }

            // Stick beim Zeigen: Orientierungshilfe (in den Menüs blättert der Stick)
            bool trace = p.Wall < 0 && p.Stick.magnitude > 0.35f;
            // Stick nach vorn färbt den Wandzug weiter: ungefärbt, blau, bei den Zwillingen noch pink
            bool forward = trace && p.Stick.y > 0.6f && p.Stick.y > Mathf.Abs(p.Stick.x);
            if (forward && !p.Forward && wall >= 0 && !View.Board.Removed[wall]) Paint(wall);
            if (forward) p.Forward = true;
            if (State == State.Winning) return; // eben gelöst

            if (index < 2) View.Trace(index, trace ? wall : -1);
            else if (p.Active || index == 3) View.Trace(0, trace ? wall : -1);

            if (p.Wall >= 0) Dragging(p, index, onBoard, point);
            else
            {
                if (onPanel)
                {
                    if (button != p.Over && button != null) Sound.Play("ui_wahl", 0.5f);
                    p.Over = button;
                }
                // Stick: von Knopf zu Knopf; A drückt ihn
                if (panel != null && State != State.Playing && (p.StickX != 0 || p.StickY != 0)) Step(p, panel);
                if (p.Over != null && (panel == null || !panel.Buttons.Contains(p.Over))) p.Over = null;
                bool click = p.Pressed && onPanel && button != null || p.Tapped(Buttons.A) && p.Over != null && State != State.Playing;
                if (click)
                {
                    var target = button ?? p.Over;
                    Sound.Play("ui_ok", 0.7f);
                    target.Click();
                    return;
                }
                // Beim Loslassen zuckt der Abzug leicht nach und träfe sonst den Grundstein nebenan.
                if (wall != p.AimWall || (point - p.AimPoint).magnitude > RestoreDrift * View.K)
                {
                    p.AimWall = wall;
                    p.AimPoint = point;
                    p.AimSince = Time.unscaledTime;
                }
                // Einsetzen nur, wenn der Zeiger schon auf dem Block verharrt, nicht aus einer Rupfbewegung heraus.
                bool locked = wall >= 0 && View.Board.Removed[wall]
                    && (Time.unscaledTime < p.RestoreFrom || Time.unscaledTime - p.AimSince < RestoreDwell);
                if (p.Pressed && wall >= 0 && !locked && !Pointers.Any(o => o.Wall == wall)) Grab(p, wall, point);
                if (index < 2) View.Hover(index, p.Wall >= 0 ? p.Wall : wall);
                else if (index >= 2 && (p.Active || index == 3)) View.Hover(0, p.Wall >= 0 ? p.Wall : wall);
            }
            if (index < 2) Beam(p, index, onPanel || onBoard, point);
        }

        private void Step(Pointer p, Panel panel)
        {
            if (p.Over == null) { p.Over = panel.Buttons[0]; return; }
            var from = p.Over.Area.center;
            var direction = p.StickY != 0 ? new Vector2(0, p.StickY) : new Vector2(p.StickX, 0);
            var next = panel.Buttons
                .Select(b => (b, d: b.Area.center - from))
                .Where(e => Vector2.Dot(e.d, direction) > 0.2f)
                .OrderBy(e => Vector2.Dot(e.d, direction) + Mathf.Abs(e.d.x * direction.y - e.d.y * direction.x) * (p.StickY != 0 ? 0.3f : 3f))
                .Select(e => e.b).FirstOrDefault();
            if (next == null) return;
            p.Over = next;
            Sound.Play("ui_wahl", 0.5f);
        }

        private void Repeating(Pointer p, float dt)
        {
            var key = (p.Held & Buttons.One) != 0 ? Buttons.One : (p.Held & Buttons.Two) != 0 ? Buttons.Two : Buttons.None;
            if (key == Buttons.None || p.Wall >= 0) return;
            if (p.Tapped(key)) p.Repeat = 0.45f;
            else
            {
                if ((p.Repeat -= dt) > 0) return;
                p.Repeat = 0.11f;
            }
            if (key == Buttons.One) Undo();
            else Redo();
        }

        /// <summary>Die gezeigte Wand bestimmt die nächste Farbe für ihren ganzen Zug.</summary>
        private void Paint(int wall)
        {
            var path = View.Board.Path(wall);
            // Die Einzelschlange hat nur eine Farbe, als Merkhilfe.
            View.Board.Paint(path, (View.Board.Color[wall] + 1) % (View.Board.Puzzle.Twin ? 3 : 2));
            LetGo(path);
            foreach (int e in path) View.Changed(e, Vector3.zero);
            Sound.Play("ui_ok", 0.7f);
            CheckSolved();
        }

        private void LetGo(System.Collections.Generic.IEnumerable<int> walls)
        {
            foreach (var p in Pointers)
                if (p.Wall >= 0 && walls.Contains(p.Wall))
                {
                    View.Snap(p.Wall);
                    p.Wall = -1;
                }
        }

        private void Grab(Pointer p, int wall, Vector3 hit)
        {
            p.Wall = wall;
            p.StartHit = hit;
            p.StartGrip = p.Grip;
            p.Drag = default;
            p.Tension = 0;
            p.Creaked = false;
            Sound.Play("greifen", 0.8f);
        }

        /// <summary>Halten: ziehen über den Zielpunkt oder mit der Hand; Loslassen entscheidet.</summary>
        private void Dragging(Pointer p, int index, bool onBoard, Vector3 point)
        {
            int wall = p.Wall;
            bool ghost = View.Board.Removed[wall];
            if (onBoard)
            {
                var aimed = point - p.StartHit;
                var hand = p.Grip - p.StartGrip;
                p.Drag = aimed.sqrMagnitude > hand.sqrMagnitude ? aimed : hand;
                float tension = Mathf.Clamp01(Mathf.Max(aimed.magnitude, hand.magnitude) / Pull);
                if (tension >= 1f && p.Tension < 1f && index < 2) _rig?.Rumble(index, 0.5f, 0.08f);
                if (tension > 0.35f && !p.Creaked && !ghost) { p.Creaked = true; Sound.Play("dehnen", 0.7f); }
                p.Tension = tension;
            }
            // Wer vom Grundstein wegzieht, rupft: dann wird nichts eingesetzt.
            float strayed = ghost && onBoard ? (point - p.StartHit).magnitude / View.K : 0;
            if (ghost && (!onBoard || strayed > RestoreCancel))
            {
                Debug.Log($"EINSETZEN abgebrochen: Weg {strayed:F2}");
                p.Wall = -1;
                View.Release();
                return;
            }
            if (!ghost) View.Stretch(wall, p.Drag, p.Tension);
            if (!p.Released && p.Down) return;

            p.Wall = -1;
            View.Release();
            if (ghost)
            {
                Debug.Log($"EINSETZEN gesetzt: Weg {strayed:F2}");
                View.Board.Toggle(wall);
                View.Changed(wall, p.Drag);
                Sound.Play("zurueck", 0.85f);
            }
            else if (p.Tension >= 1f)
            {
                View.Board.Toggle(wall);
                View.Changed(wall, p.Drag);
                Sound.Play("rupf" + Random.Range(1, 4), 0.9f);
                p.RestoreFrom = Time.unscaledTime + RestoreLock;
                if (index < 2) _rig?.Rumble(index, 0.9f, 0.15f);
            }
            else View.Snap(wall);
            CheckSolved();
        }

        private void Beam(Pointer p, int i, bool hit, Vector3 point)
        {
            bool show = p.Active;
            _beams[i].gameObject.SetActive(show);
            _dots[i].gameObject.SetActive(show && hit);
            if (!show) return;
            float length = hit ? Vector3.Distance(p.Ray.origin, point) : 6f;
            _beams[i].SetPositionAndRotation(p.Ray.origin, Quaternion.LookRotation(p.Ray.direction));
            _beams[i].localScale = new Vector3(1, 1, length);
            if (hit) _dots[i].position = point + Vector3.up * 0.05f;
        }

        // ---- Schlangenfest ---------------------------------------------------

        private void CheckSolved()
        {
            if (State != State.Playing || !View.Board.Solved) return;
            Show(State.Winning);
            View.StartFinale();
            _party = 0;
            _closed = false;
            Sound.Play("sieg", 1f);
            Sound.After(2.2f, "schlange", 0.9f);
        }

        private void Celebrate(float dt)
        {
            _party += dt;
            if (_party < 1.4f) return;
            if (Snake == null)
            {
                var puzzle = View.Board.Puzzle;
                float radius = Mathf.Clamp(0.12f * View.Scale, 0.15f, 0.24f);
                var loop = puzzle.Loop.Select(v => View.Local(v)).ToList();
                Snake = puzzle.Twin
                    ? new Snake(View.Root, loop, radius, 0.3f * View.Scale, BoardView.SnakeColors[1], Art.Hex(0x9fd4ff))
                    : new Snake(View.Root, loop, radius, 0.3f * View.Scale);
                Snake.Root.localPosition = Vector3.up * 0.04f;
                if (puzzle.Twin)
                {
                    // Wo sie sich begegnen, kriecht die zweite oben drüber.
                    var shared = new System.Collections.Generic.HashSet<int>(puzzle.Loop);
                    var other = puzzle.Loop2.Select(v => View.Local(v) + Vector3.up * (shared.Contains(v) ? 2.2f * radius : 0)).ToList();
                    SecondSnake = new Snake(View.Root, other, radius, 0.3f * View.Scale, BoardView.SnakeColors[2], Art.Hex(0xffc2e0));
                    SecondSnake.Root.localPosition = Vector3.up * 0.04f;
                }
            }
            foreach (var snake in new[] { Snake, SecondSnake })
            {
                if (snake == null) continue;
                bool full = snake.Head >= snake.Total;
                snake.Head += dt * snake.Total / (full ? 14f : 6f);
                snake.Length = Mathf.MoveTowards(snake.Length, Mathf.Min(snake.Head, snake.Total * (full ? 0.975f : 0.94f)), dt * snake.Total);
                snake.Update(dt);
            }
            bool closed = Snake.Head >= Snake.Total;
            if (closed && !_closed)
            {
                _closed = true;
                Sound.Play("mampf", 1f);
                Burst(70);
            }
            if (State == State.Winning && _party > 8.2f) Show(State.Done);
        }

        private void Burst(int count)
        {
            for (int i = 0; i < count; i++)
            {
                var from = View.Root.position + new Vector3(Random.Range(-4f, 4f), 0.5f, Random.Range(-3f, 3f));
                var node = Art.Part("Konfetti", _world, _confettiMeshes[i % _confettiMeshes.Length], from);
                _confetti.Add((node, new Vector3(Random.Range(-1.5f, 1.5f), Random.Range(3f, 6f), Random.Range(-1.5f, 1.5f)), Random.Range(-500f, 500f), 0));
            }
        }

        private void Confetti(float dt)
        {
            for (int i = _confetti.Count - 1; i >= 0; i--)
            {
                var (node, velocity, spin, age) = _confetti[i];
                velocity += Vector3.down * 5f * dt;
                velocity.y = Mathf.Max(velocity.y, -1.2f);
                node.position += velocity * dt;
                node.Rotate(spin * dt, spin * 0.6f * dt, 0);
                _confetti[i] = (node, velocity, spin, age + dt);
                if (age < 3.5f && node.position.y > 0.05f) continue;
                Destroy(node.gameObject);
                _confetti.RemoveAt(i);
            }
        }

        private void ClearConfetti()
        {
            foreach (var c in _confetti) Destroy(c.node.gameObject);
            _confetti.Clear();
        }
    }
}
