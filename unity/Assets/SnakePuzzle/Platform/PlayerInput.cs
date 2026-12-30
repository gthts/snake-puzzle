using UnityEngine;

namespace SnakePuzzle.Platform
{
    [System.Flags]
    public enum Buttons { None = 0, A = 1, B = 2, X = 4, Y = 8, One = 16, Two = 32, Menu = 64 }

    /// <summary>Momentaufnahme eines Stabs. Lage in Brett-Metern (x quer, y hoch, z längs).</summary>
    public struct WandState
    {
        public bool Connected;
        /// <summary>Lage wurde schon einmal gemessen; Drehung und Ort sind die letzten echten Werte.</summary>
        public bool HasPose;
        /// <summary>Die Brille sieht den Stab in diesem Bild: Nur dann sind die Werte neu.</summary>
        public bool Tracked;
        public bool GripValid;
        public Vector3 Grip;
        /// <summary>Griffpunkt in Weltkoordinaten, für die Anzeige.</summary>
        public Vector3 World;
        public Quaternion Rotation;
        public float Trigger;
        public Vector2 Stick;
        public Buttons Held;
    }

    /// <summary>
    /// Hält die Ruhelage des Sticks sauber: kleine, ruhige Ausschläge gelten als neue Mitte,
    /// darüber liegt eine Totzone.
    /// </summary>
    public sealed class StickCalibrator
    {
        private const float RestRadius = 0.25f, DeadZone = 0.2f;
        private Vector2 _center, _last;
        private float _still;

        public Vector2 Apply(Vector2 raw, float dt)
        {
            _still = (raw - _last).sqrMagnitude < 0.0004f && raw.magnitude < RestRadius ? _still + dt : 0;
            _last = raw;
            if (_still > 0.5f) _center = Vector2.Lerp(_center, raw, dt * 2f);
            var v = raw - _center;
            float m = v.magnitude;
            return m < DeadZone ? Vector2.zero : v / m * Mathf.Clamp01((m - DeadZone) / (1f - DeadZone));
        }
    }
}
