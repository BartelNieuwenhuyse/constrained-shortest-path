using System.Numerics;
using DataStructures;

namespace DelayConstrainedShortestPath;

/// <summary>
/// Problem data:
/// min weight[i,j] * x[i,j]
/// s.t. delay[i,j] * x[i,j] < max_delay
/// </summary>
public class Input
{
    public required Graph graph;
    public required int[][] weight;
    public required int[][] delay;
    public required long max_delay;
}

public enum Feasibility
{
    infeasible = -1,
    undetermined = 0,
    feasible = 1
}

/// <summary>
/// Lambda as a pair of ints
/// To avoid floating point imprecision
/// </summary>
public struct Lambda(long num = 0, long den = 1)
{
    // normalize such that denominator is always >= 0
    public long numerator = den < 0 ? -num : num;
    public long denominator = den < 0 ? -den : den;

    public double as_double => (double)numerator / denominator;

    public static bool operator <=(Lambda a, Lambda b) => Compare(a, b) <= 0;
    public static bool operator >=(Lambda a, Lambda b) => Compare(a, b) >= 0;
    public static bool operator < (Lambda a, Lambda b) => Compare(a, b) <  0;
    public static bool operator > (Lambda a, Lambda b) => Compare(a, b) >  0;

    private static int Compare(Lambda a, Lambda b)
    {
        // a < b  ⇔  a.num * b.den < b.num * a.den   (both denominators positive)
        BigInteger left  = (BigInteger)a.numerator * b.denominator;
        BigInteger right = (BigInteger)b.numerator * a.denominator;
        return left.CompareTo(right);
    }
}

/// <summary>
/// Representation of infinity
/// </summary>
public static class Inf
{
    public const long PosInf = long.MaxValue;
    public const long NegInf = long.MinValue;
}

/// <summary>
/// Solution
/// </summary>
public sealed record DualSolution(long weight, long delay, Lambda lambda)
{
    public double lower_bound(long max_delay) => weight + lambda.as_double * (delay - max_delay);
}

public sealed record PrimalSolution(long weight, long delay, Edge[] path);
#if INSTRUMENTATION
public sealed record InstrumentationCounters
{
    public BigInteger iterations = 0;
    public BigInteger number_of_paths = 0;
    public BigInteger number_of_labels = 0;
    public BigInteger number_of_ops = 0;
}
#endif
public sealed record Solution(
    Feasibility feasibility
    , DualSolution? dual
    , PrimalSolution? primal
#if INSTRUMENTATION
    , InstrumentationCounters counters
#endif
)
{
    public bool HasDual => dual is not null;
    public bool HasPrimal => primal is not null;
}
