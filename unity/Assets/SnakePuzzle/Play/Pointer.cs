using SnakePuzzle.Platform;
using SnakePuzzle.View;
using UnityEngine;

namespace SnakePuzzle.Play
{
    /// <summary>Ein Zeiger: Stab 1, Stab 2, die Maus oder (im Selbsttest) eine gedachte Hand.</summary>
    public sealed class Pointer
    {
        public bool Active;
        public Ray Ray;
        public Vector3 Grip;
        public float Trigger;
        public Vector2 Stick;
        public Buttons Held, Before;
        public bool Down, Pressed, Released;
        public int StickX, StickY;
        /// <summary>Stick ist schon nach vorn gedrückt; erst nach der Mitte zählt er wieder.</summary>
        public bool Forward;
        /// <summary>Ab wann dieser Zeiger wieder eine Wand einsetzen darf.</summary>
        public float RestoreFrom;

        /// <summary>Worauf der Zeiger gerade ruht und seit wann.</summary>
        public int AimWall = -1;
        public Vector3 AimPoint;
        public float AimSince;

        // Gepackte Wand
        public int Wall = -1;
        public Vector3 StartHit, StartGrip, Drag;
        public float Tension;
        public bool Creaked;

        public Panel.Button Over;
        public float Repeat, RepeatX, RepeatY;

        public bool Tapped(Buttons b) => (Held & b) != 0 && (Before & b) == 0;

        public void Feed(float trigger, Buttons held, Vector2 stick)
        {
            Before = Held;
            Held = held;
            Trigger = trigger;
            Stick = stick;
            Pressed = !Down && trigger > 0.6f;
            Released = Down && trigger < 0.35f;
            if (Pressed) Down = true;
            if (Released) Down = false;
            if (stick.magnitude < 0.35f) Forward = false;
            StickX = Step(stick.x, ref RepeatX);
            StickY = Step(stick.y, ref RepeatY);
        }

        private static int Step(float value, ref float wait)
        {
            if (Mathf.Abs(value) < 0.55f) { wait = 0; return 0; }
            if ((wait -= Time.unscaledDeltaTime) > 0) return 0;
            wait = 0.28f;
            return value > 0 ? 1 : -1;
        }
    }
}
