using System;

namespace Atom.UIElements
{
    // 只负责数值计算，位移单位由宿主提供，不依赖 Unity。
    public static class NumberScrub
    {
        public static double Apply(double value, double min, double max, int? precision = null)
        {
            if (double.IsNaN(min) || double.IsNaN(max) || min > max) throw new ArgumentException("数值范围无效。");
            if (precision.HasValue) value = Math.Round(value, precision.Value);
            return Math.Max(min, Math.Min(max, value));
        }

        public static double Drag(double origin, double distance, double step, double min, double max, int precision)
        {
            if (!(step > 0) || double.IsInfinity(step)) throw new ArgumentOutOfRangeException(nameof(step));
            return Apply(origin + distance * step, min, max, precision);
        }
    }
}
