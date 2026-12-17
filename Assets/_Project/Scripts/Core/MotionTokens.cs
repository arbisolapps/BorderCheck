using UnityEngine;

namespace BorderCheck.Core
{
    /// <summary>
    /// The one place for motion timing: UI transitions and the officer's camera movement both read from here.
    /// Entering motion eases out; leaving is about a third shorter and eases in.
    /// </summary>
    public static class MotionTokens
    {
        /// <summary>Press, hover, toggle; also the camera following a finger drag.</summary>
        public const float Fast = 0.1f;

        /// <summary>Appear, expand, state change.</summary>
        public const float Normal = 0.2f;

        /// <summary>Screen-level moves; also the camera turning to a walk point's view on arrival.</summary>
        public const float Slow = 0.3f;

        public const float FastExit = 0.07f;
        public const float NormalExit = 0.14f;
        public const float SlowExit = 0.2f;

        /// <summary>Officer walking pace in metres per second (full joystick deflection).</summary>
        public const float WalkSpeed = 2.4f;

        /// <summary>Seconds the walk takes to build to full pace, and (shorter) to settle to a stop.</summary>
        public const float WalkEaseIn = 0.28f;
        public const float WalkEaseOut = 0.2f;

        /// <summary>Stamp slam: the stamp drops onto the paper, then the panel holds a beat so the mark is seen.</summary>
        public const float StampDrop = 0.12f;
        public const float StampHold = 0.35f;

        /// <summary>Camera moving into or out of a close-up: cubic ease in-out, start to finish.</summary>
        public const float CameraBlend = 0.38f;

        /// <summary>Driver's window winding down when the car stops at the booth.</summary>
        public const float WindowRoll = 0.8f;

        /// <summary>Driver turning their head toward the officer at the window, and back.</summary>
        public const float DriverGlance = 0.5f;

        /// <summary>Paper stamp punch: overshoot then settle, and the ink tilt it lands at (degrees).</summary>
        public const float StampTilt = -6f;

        /// <summary>Cubic ease in-out, for moves between two fixed poses.</summary>
        public static float EaseInOutCubic(float t) => t < 0.5f ? 4f * t * t * t : 1f - Mathf.Pow(-2f * t + 2f, 3f) / 2f;

        /// <summary>Head-bob: one step per this many metres, with this vertical and sideways amplitude.</summary>
        public const float StepLength = 0.75f;
        public const float BobHeight = 0.025f;
        public const float BobSway = 0.012f;

        /// <summary>
        /// Frame-rate independent smoothing factor that covers about 95% of the way to a target in
        /// <paramref name="duration"/> seconds (exponential ease-out).
        /// </summary>
        public static float Damp(float duration, float deltaTime) => 1f - Mathf.Exp(-3f * deltaTime / duration);
    }
}
