namespace Graduation_Project.LiveChecks
{
    /// <summary>Descriptive statistics reported without rounding away the variation.</summary>
    public sealed record Stats(int N, double Mean, double Median, double Min, double Max, double StdDev)
    {
        public double Range => Max - Min;

        /// <summary>
        /// Sample standard deviation (n-1 denominator). With n=5 per project the sample
        /// form is the honest choice; the population form would understate the spread.
        /// Returns 0 when n &lt; 2.
        /// </summary>
        public static Stats From(IReadOnlyCollection<double> values)
        {
            if (values.Count == 0)
                return new Stats(0, 0, 0, 0, 0, 0);

            var sorted = values.OrderBy(v => v).ToArray();
            var mean = sorted.Average();

            var median = sorted.Length % 2 == 1
                ? sorted[sorted.Length / 2]
                : (sorted[sorted.Length / 2 - 1] + sorted[sorted.Length / 2]) / 2.0;

            var stdDev = sorted.Length < 2
                ? 0
                : Math.Sqrt(sorted.Sum(v => (v - mean) * (v - mean)) / (sorted.Length - 1));

            return new Stats(sorted.Length, mean, median, sorted[0], sorted[^1], stdDev);
        }

        public string Format(string unit = "", int decimals = 2)
        {
            string F(double v) => v.ToString($"F{decimals}") + unit;
            return $"n={N}, mean={F(Mean)}, median={F(Median)}, min={F(Min)}, max={F(Max)}, sd={F(StdDev)}";
        }
    }

    public static class SetSimilarity
    {
        /// <summary>
        /// Jaccard index |A n B| / |A u B|. Two empty sets are defined as identical (1.0),
        /// which is the right convention here: the model consistently returning nothing is
        /// perfect agreement, not undefined.
        /// </summary>
        public static double Jaccard(IReadOnlySet<string> a, IReadOnlySet<string> b)
        {
            if (a.Count == 0 && b.Count == 0) return 1.0;

            var intersection = a.Intersect(b).Count();
            var union = a.Union(b).Count();

            return union == 0 ? 1.0 : (double)intersection / union;
        }
    }
}
