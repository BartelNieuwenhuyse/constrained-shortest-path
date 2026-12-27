using System.Numerics;

namespace InputGenerator.DCSP;

using Graph;
using DelayConstrainedShortestPath;

public struct GeneratorData
{
    public int weight_delay_correlation;
    public int pow_edge_weight;
    public int pow_edge_delay;
}

public class GeneratorParameters : Graph.GeneratorParameters
{
    public int MaxEdgeWeight { get; set; } = 5000;
    public int MaxEdgeDelay { get; set; } = 5000;
    public int MaxPowEdgeWeight { get; set; } = 4;
    public int MaxPowEdgeDelay { get; set; } = 4;
}

public class Generator(int? seed
#if TEST
    , bool check
#endif
)
{
    private readonly Random rand = seed.HasValue ? new Random(seed.Value) : new Random();
    
    /// <summary>
    /// Generate a random instance of a delay constrained shortest path problem
    /// It generates a layered acyclic multi digraph
    /// with weights and delays assigned to each edge
    /// a max_delay constraint limit is derived in range [least_delay - 1, delay_along_shortest_weight] 
    /// </summary>
    /// <param name="parameters">parameters that regulate how data is generated</param>
    /// <returns>Randomly generated input data for a Delay Constrained Shortest Path problem</returns>
    public (InputData, GeneratorData) GenerateInstance(GeneratorParameters parameters)
    {
        InputData input = new InputData(
#if TEST
            check
#endif
            );
        
        // Generate a random layered DAG
        InputGenerator.Graph.Generator generator = new InputGenerator.Graph.Generator(rand);
        GraphData graphData = generator.GenerateLayeredDAG(parameters);
        input.graph_data = graphData;
        
        // Draw the powers for skewing non-linearly
        int pow_edge_weight = rand.Next(1, parameters.MaxPowEdgeWeight + 1);
        int pow_edge_delay = rand.Next(1, parameters.MaxPowEdgeDelay + 1);

        // now derive the maximum edge weight\delay to fit in int
        // and for the longest paths to fit in long
        int max_edge_weight = Math.Min(parameters.MaxEdgeWeight, MaxBaseFor(pow_edge_weight, graphData.number_of_layers - 1));
        int max_edge_delay = Math.Min(parameters.MaxEdgeDelay, MaxBaseFor(pow_edge_delay, graphData.number_of_layers - 1));

        // Generate random weights and delays for the edges of the DAG
        int weight_delay_correlation = rand.Next(0, 100);
        (input.weight, input.delay) = GenerateCosts(graphData,
            max_edge_weight: rand.Next(1, Math.Min(max_edge_weight, input.number_of_edges)),
            max_edge_delay: rand.Next(1, Math.Min(max_edge_delay, input.number_of_edges)),
            correlation: weight_delay_correlation / 100.0,
            pow_edge_weight, pow_edge_delay
        );
        
        // Calculate a delay threshold such that in most cases at least the shortest weight path is infeasible and at least one path is feasible.
        // This ensures that the problem is non-trivial and requires the algorithm to find a solution within the given constraint.
        // But also make it possible that the shortest weight path is feasible or that no path is feasible, to test the algorithm's ability to handle edge cases.
        input.max_delay = rand.NextInt64(input.least_delay - 1, input.delay_along_shortest_weight + 1);
        
        return (input, new GeneratorData()
        {
            weight_delay_correlation = weight_delay_correlation,
            pow_edge_weight = pow_edge_weight,
            pow_edge_delay = pow_edge_delay
        });
    }
    
    /// <summary>
    /// Generate random weight and delay values
    /// For each edge of the graph
    /// </summary>
    /// <param name="graphData">graph topology</param>
    /// <param name="max_edge_weight">Maximum weight of any edge</param>
    /// <param name="max_edge_delay">Maximum delay of any edge</param>
    /// <param name="correlation">Correlation between weight and delay:
    /// if 0, weight and delay are uniformly random distributed (have no relation)
    /// if 100, delay is the reverse of weight: high weight coincide with low delay and vice versa</param>
    /// <param name="pow_edge_weight">weight are raised to a power to create non-linear data (a lot of small weights with few big weights)</param>
    /// <param name="pow_edge_delay">weight are raised to a power to create non-linear data (a lot of small weights with few big weights)</param>
    /// <returns>weights and delays for each edge of the graph data</returns>
    private (int[][], int[][]) GenerateCosts(GraphData graphData, int max_edge_weight, int max_edge_delay, double correlation, 
        int pow_edge_weight, int pow_edge_delay)
    {
        int number_of_nodes = graphData.number_of_nodes;
        
        // assign random weights on edges
        int[][] weight = new int[number_of_nodes][];
        for (int i = 0; i < number_of_nodes; i++)
        {
            int[] edges = graphData.edges[i];
            weight[i] = new int[edges.Length];
            for (int j = 0; j < edges.Length; ++j)
            {
                weight[i][j] = rand.Next(0, max_edge_weight + 1);
            }
        }

        // assign random delays on edges
        int[][] delay = new int[number_of_nodes][];
        for (int i = 0; i < number_of_nodes; i++)
        {
            int[] edges = graphData.edges[i];
            delay[i] = new int[edges.Length];
            for (int j = 0; j < edges.Length; ++j)
            {
                delay[i][j] = (int)(correlation * max_edge_delay * (max_edge_weight - weight[i][j]) / max_edge_weight 
                                    + (1 - correlation) * rand.Next(0, max_edge_delay + 1));
            }
        }

        // skew data non-linearly
        for (int i = 0, k, j, w; i < weight.Length; ++i)
            for (j = 0; j < weight[i].Length; ++j)
                for (k = 1, w = weight[i][j]; k < pow_edge_weight; k++)
                    weight[i][j] *= w;

        for (int i = 0, j, k, d; i < delay.Length; ++i)
            for (j = 0; j < delay[i].Length; ++j)
                for (k = 1, d = delay[i][j]; k < pow_edge_delay; k++)
                    delay[i][j] *= d;

        return (weight, delay);
    }
    
    /// <summary>
    /// Calculate the largest integer x that will fit
    /// in an int if it is raised by pow: x ^ pow &lt;= int.MaxValue (edge weight and delay are int)
    /// in a long if maxEdgesPerPath * x ^ pow &lt;= Inf.PosInf (path metric are long)
    /// </summary>
    /// <param name="pow">power used</param>
    /// <param name="maxEdgesPerPath">length of paths</param>
    /// <returns>largest integer that will fit</returns>
    private static int MaxBaseFor(int pow, int maxEdgesPerPath)
    {
        double byInt  = Math.Pow(int.MaxValue, 1.0 / pow);
        double byPath = Math.Pow((double)Inf.PosInf / maxEdgesPerPath, 1.0 / pow);

        double limit = Math.Min(byInt, byPath);
        int cap = limit >= int.MaxValue ? int.MaxValue : (int)Math.Floor(limit);

        // exact guard against floating-point rounding up
        while (cap > 0 && BigInteger.Pow(cap, pow) * maxEdgesPerPath > Inf.PosInf)
            cap--;

        return cap;
    }
}
