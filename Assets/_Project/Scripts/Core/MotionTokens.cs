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

        /// <summary>Officer walking pace in metres per second.</summary>
        public const float WalkSpeed = 2.2f;

        /// <summary>How quickly the walk starts and stops, in metres per second squared.</summary>
        public const float WalkAcceleration = 6f;

        /// <summary>Faster, bob-free glide back to the walk point after a close-up inspection.</summary>
        public const float GlideSpeed = 4f;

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
