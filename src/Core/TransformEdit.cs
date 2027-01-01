using System;
using System.Globalization;

namespace RancherKit.Core
{
    // Commands are immutable. Preview transforms never enter the undo stack.
    public static class TransformEdit
    {
        public static float Value(Placement p, int axis)
        {
            switch (axis)
            {
                case 0: return p.X;
                case 1: return p.Y;
                case 2: return p.Z;
                case 3: return p.Angle;
                default: throw new ArgumentOutOfRangeException(nameof(axis));
            }
        }

        public static bool TryNumber(string input, out float value)
        {
            const NumberStyles style = NumberStyles.AllowDecimalPoint | NumberStyles.AllowLeadingSign;
            return float.TryParse((input ?? "").Trim().Replace(',', '.'), style,
                CultureInfo.InvariantCulture, out value) && Math.Abs(value) <= 100000;
        }

        public static Placement Set(Placement p, int axis, float value)
        {
            if (axis < 0 || axis > 3) throw new ArgumentOutOfRangeException(nameof(axis));
            return new Placement(p.Key, axis == 0 ? value : p.X, axis == 1 ? value : p.Y,
                axis == 2 ? value : p.Z, axis == 3 ? (value % 360 + 360) % 360 : p.Angle);
        }

        public static float Delta(float distance, float step)
        {
            if (step <= 0) return distance;
            return (float)Math.Round(distance / step, MidpointRounding.AwayFromZero) * step;
        }
    }
}
