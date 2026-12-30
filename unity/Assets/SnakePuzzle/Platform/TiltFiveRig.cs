using System;
using SnakePuzzle.View;
using TiltFive;
using UnityEngine;
using T5Input = TiltFive.Input;

namespace SnakePuzzle.Platform
{
    /// <summary>
    /// Bis zu zwei Brillen samt Stäben über <see cref="TiltFiveManager2"/>. Beide sehen dieselbe Welt auf
    /// demselben Brett: das Rätsel liegt auf der Mitte der Brettfläche.
    /// Übernommen aus KnuffiSports (Verfahren aus Errlings).
    /// </summary>
    public sealed class TiltFiveRig
    {
        /// <summary>Spieleinheiten je Meter auf dem XE-Brett; auf dem quadratischen LE-Brett wird verkleinert.</summary>
        private const float UnitsXe = 20f, UnitsLe = 28f;

        private readonly TiltFiveManager2 _manager;
        private readonly GameBoard[] _boards = new GameBoard[2];
        private readonly Camera[] _heads = new Camera[2];
        private readonly StickCalibrator[] _sticks = { new StickCalibrator(), new StickCalibrator() };
        private readonly WandState[] _last = new WandState[2];

        public static PlayerIndex Index(int player) => player == 0 ? PlayerIndex.One : PlayerIndex.Two;

        public TiltFiveRig(Camera spectator)
        {
            var go = new GameObject("TiltFive");
            go.SetActive(false); // erst einrichten, dann starten
            UnityEngine.Object.DontDestroyOnLoad(go);
            _manager = go.AddComponent<TiltFiveManager2>();
            _manager.supportedPlayerCount = 2;
            if (_manager.spectatorSettings == null) _manager.spectatorSettings = new SpectatorSettings();
            if (_manager.graphicsSettings == null) _manager.graphicsSettings = new GraphicsSettings();
            if (_manager.logSettings == null) _manager.logSettings = new TiltFive.Logging.LogSettings();
            _manager.spectatorSettings.spectatorCamera = spectator;
            _manager.spectatorSettings.spectatedPlayer = PlayerIndex.One;
            _manager.spectatorSettings.cullingMask = Seats.ScreenMask;
            _manager.spectatorSettings.nearClipPlane = 0.3f;
            _manager.spectatorSettings.farClipPlane = 500f;

            for (int i = 0; i < 2; i++)
            {
                var settings = i == 0 ? _manager.playerOneSettings : _manager.playerTwoSettings;
                _boards[i] = new GameObject("Brett " + (i + 1)).AddComponent<GameBoard>();
                _boards[i].transform.SetParent(go.transform, false);
                _boards[i].transform.localScale = Vector3.one * UnitsXe;
                _heads[i] = new GameObject("Kopf " + (i + 1)).AddComponent<Camera>();
                _heads[i].transform.SetParent(go.transform, false);
                _heads[i].clearFlags = CameraClearFlags.SolidColor;
                _heads[i].backgroundColor = Color.black;
                _heads[i].targetDisplay = 7; // nie auf den Bildschirm
                _heads[i].allowHDR = false;
                _heads[i].allowMSAA = true;

                // Den Zeiger des anderen sieht man nur blass.
                int mask = Seats.Mask(i);
                _heads[i].cullingMask = mask;
                settings.glassesSettings.headPoseCamera = _heads[i];
                settings.glassesSettings.cullingMask = mask;
                settings.glassesSettings.usePreviewPose = false;
                settings.glassesSettings.nearClipPlane = 0.3f;
                settings.glassesSettings.farClipPlane = 500f;
                settings.gameboardSettings.currentGameBoard = _boards[i];
                settings.gameboardSettings.copyPlayerOneGameboard = false;
                settings.scaleSettings.contentScaleUnit = LengthUnit.Meters;
                settings.scaleSettings.contentScaleRatio = 1f;
            }
            go.SetActive(true);
        }

        public bool Connected(int player)
        {
            try { return Player.IsConnected(Index(player)); }
            catch (Exception) { return false; }
        }

        public bool TryEye(int player, out Vector3 eye)
        {
            bool ok = Glasses.TryGetPose(Index(player), out var pose) && pose.position != Vector3.zero;
            eye = pose.position;
            return ok;
        }

        /// <summary>Brett so legen, dass die Spielwelt mittig auf der Fläche liegt. Jedes Bild aufrufen.</summary>
        public void Place()
        {
            for (int i = 0; i < 2; i++)
            {
                if (!Connected(i)) continue;
                if (!TiltFive.GameBoard.TryGetGameboardType(Index(i), out var type) || type == GameboardType.GameboardType_None
                    || !TiltFive.GameBoard.TryGetGameboardExtents(type, out var extents)) continue;
                var board = _boards[i].transform;
                float wanted = type == GameboardType.GameboardType_LE ? UnitsLe : UnitsXe;
                float current = UnitsPerMeter(i);
                if (current < 0.0001f) continue;
                if (Mathf.Abs(current - wanted) >= wanted * 0.001f)
                {
                    float before = board.localScale.x;
                    board.localScale = Vector3.one * (before * 2f);
                    bool proportional = UnitsPerMeter(i) > current;
                    board.localScale = Vector3.one * (proportional ? before * wanted / current : before * current / wanted);
                }
                var center = extents.GetPhysicalCenterPositionInGameboardSpace();
                center.y = 0;
                board.position = -center * UnitsPerMeter(i);
            }
        }

        /// <summary>Für das Protokoll: was diese Brille über Brett und eigenen Ort meldet.</summary>
        public string Describe(int player)
        {
            TiltFive.GameBoard.TryGetGameboardType(Index(player), out var type);
            var size = "?";
            if (TiltFive.GameBoard.TryGetGameboardExtents(type, out var x))
                size = x.GetPhysicalCenterPositionInGameboardSpace().ToString("F3");
            var eye = TryEye(player, out var at) ? at.ToString("F1") : "-";
            return $"Brille {player + 1}: Brett {type}, Mitte {size}, {UnitsPerMeter(player):F2} Einheiten/m, "
                + $"verschoben {_boards[player].transform.position.ToString("F2")}, Auge {eye}";
        }

        private float UnitsPerMeter(int player)
        {
            var board = _boards[player];
            return board.TransformPoint(Vector3.right, Index(player), out var world)
                ? (world - board.transform.position).magnitude : 0f;
        }


        /// <summary>
        /// Viele Abzüge gehen auf den letzten 5–10 % so schwer, dass man sich schon am Anschlag glaubt. Bis drei
        /// Viertel Weg gilt er unverändert, danach steigt er steiler: voll bei 90 %.
        /// </summary>
        private static float Reach(float pull) => pull <= 0.75f ? pull : Mathf.Min(1f, 0.75f + (pull - 0.75f) * (0.25f / 0.15f));

        public WandState Read(int player)
        {
            var index = Index(player);
            var s = new WandState { Rotation = Quaternion.identity };
            if (!Connected(player) || !T5Input.TryGetStickTilt(out var tilt, ControllerIndex.Right, index)) return s;
            s.Connected = true;
            s.Stick = _sticks[player].Apply(tilt, Time.unscaledDeltaTime);
            s.Trigger = Reach(T5Input.GetTrigger(ControllerIndex.Right, index));
            if (Held(T5Input.WandButton.A, index)) s.Held |= Buttons.A;
            if (Held(T5Input.WandButton.B, index)) s.Held |= Buttons.B;
            if (Held(T5Input.WandButton.X, index)) s.Held |= Buttons.X;
            if (Held(T5Input.WandButton.Y, index)) s.Held |= Buttons.Y;
            if (Held(T5Input.WandButton.One, index)) s.Held |= Buttons.One;
            if (Held(T5Input.WandButton.Two, index)) s.Held |= Buttons.Two;
            if (Held(T5Input.WandButton.T5, index)) s.Held |= Buttons.Menu;

            var board = _boards[player].transform;
            float upm = UnitsPerMeter(player);
            // Sieht die Brille den Stab nicht, liefert das SDK eine leere Lage (0,0,0,0 oder die Nulldrehung).
            // Nichts davon darf als Haltung gelten.
            if (Wand.IsTracked(ControllerIndex.Right, index) && upm > 0.0001f)
            {
                var rotation = Wand.GetRotation(ControllerIndex.Right, index);
                var position = Wand.GetPosition(ControllerIndex.Right, ControllerPosition.Grip, index);
                if (position != Vector3.zero && Measured(rotation))
                {
                    s.Tracked = s.HasPose = s.GripValid = true;
                    s.Grip = (position - board.position) / upm;
                    s.World = position;
                    s.Rotation = rotation;
                }
            }
            if (!s.Tracked && _last[player].HasPose)
            {
                s.HasPose = true;
                s.Rotation = _last[player].Rotation;
                s.Grip = _last[player].Grip;
                s.World = _last[player].World;
            }
            _last[player] = s;
            return s;
        }

        private static bool Measured(Quaternion q) =>
            q.x * q.x + q.y * q.y + q.z * q.z + q.w * q.w > 0.5f && q != Quaternion.identity;

        private static bool Held(T5Input.WandButton b, PlayerIndex p) => T5Input.GetButton(b, ControllerIndex.Right, p);

        public void Rumble(int player, float amplitude, float seconds)
        {
            if (Connected(player)) Wand.TrySendImpulse(amplitude, seconds, Index(player), ControllerIndex.Right);
        }
    }
}
