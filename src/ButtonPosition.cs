using System;

namespace CivicPressure
{
    // Positions use the available UI span, rather than physical pixels.
    internal static class ButtonPosition
    {
        internal static float Clamp(float position, float screen, float size)
        {
            return Math.Max(0, Math.Min(position, Math.Max(0, screen - size)));
        }
        internal static float Resolve(float saved, float fallback, float screen, float size)
        {
            return Clamp(saved < 0 || float.IsNaN(saved) || float.IsInfinity(saved)
                ? fallback : saved * Math.Max(0, screen - size), screen, size);
        }
        internal static float Normalize(float position, float screen, float size)
        {
            return screen <= size ? 0 : Clamp(position, screen, size) / (screen - size);
        }
    }
}
