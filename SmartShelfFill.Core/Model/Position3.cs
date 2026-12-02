using System;

namespace SmartShelfFill.Core
{
    /// <summary>
    /// A point in world space (metres). Used instead of UnityEngine.Vector3 so the logic can be tested without Unity.
    /// </summary>
    public readonly struct Position3
    {
        public readonly float X;
        public readonly float Y;
        public readonly float Z;

        public Position3(float x, float y, float z)
        {
            X = x;
            Y = y;
            Z = z;
        }

        public static float Distance(Position3 a, Position3 b)
        {
            float dx = a.X - b.X;
            float dy = a.Y - b.Y;
            float dz = a.Z - b.Z;
            return (float)Math.Sqrt(dx * dx + dy * dy + dz * dz);
        }

        public override string ToString() => $"({X:0.0}; {Y:0.0}; {Z:0.0})";
    }
}
