// What newer versions of .NET bring along and the .NET Framework of EFT does not.
namespace System.Runtime.CompilerServices {
    internal static class IsExternalInit { }
}

namespace System.Diagnostics.CodeAnalysis {
    [AttributeUsage(AttributeTargets.Parameter)]
    internal sealed class NotNullWhenAttribute(bool returnValue) : Attribute {
        public bool ReturnValue => returnValue;
    }
}

namespace System {
    internal readonly struct Index {
        private readonly int _value;
        private readonly bool _fromEnd;

        public Index(int value, bool fromEnd = false) {
            _value = value;
            _fromEnd = fromEnd;
        }

        public int GetOffset(int length) => _fromEnd ? length - _value : _value;
    }

    internal static class MathF {
        public const float PI = (float)Math.PI;
        public static float Abs(float value) => Math.Abs(value);
        public static float Ceiling(float value) => (float)Math.Ceiling(value);
        public static float Round(float value) => (float)Math.Round(value);
        public static float Sin(float value) => (float)Math.Sin(value);
        public static float Cos(float value) => (float)Math.Cos(value);
        public static float Sqrt(float value) => (float)Math.Sqrt(value);
    }
}

namespace RandomEncounters.Framework {
    internal static class NetFramework {
        public static float NextSingle(this System.Random random) => (float)random.NextDouble();

        public static bool Remove<TKey, TValue>(this Dictionary<TKey, TValue> items, TKey key, out TValue value) =>
            items.TryGetValue(key, out value) && items.Remove(key);

        public static T MinBy<T>(this List<T> items, Func<T, float> value) {
            var (best, lowest) = (items[0], value(items[0]));
            foreach (var item in items) {
                var candidate = value(item);
                if (candidate < lowest) (best, lowest) = (item, candidate);
            }
            return best;
        }
    }
}
