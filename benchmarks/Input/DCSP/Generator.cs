namespace InputGenerator.DCSP;

using InputGenerator.Graph;

public struct GeneratorData
{
    public int weight_delay_correlation;
    public int pow_edge_weight;
    public int pow_edge_delay;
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
    /// It generates a layered acyclic digraph
    /// with weights and delays assigned to each edge
    /// a max_delay constraint limit is derived in range [least_delay - 1, delay_along_shortest_weight] 
    /// </summary>
    /// <param name="vars_max">max number of layers in the generated graph</param>
    /// <param name="vars_min">min number of layers in the generated graph</param>
    /// <param name="out_degree_max">max number of outgoing edges per node (min = 1)</param>
    /// <returns>Randomly generated input data for a Delay Constrained Shortest Path problem</returns>
    public (InputData, GeneratorData) GenerateInstance(int vars_max = 15, int vars_min = 5, int out_degree_max = 5)
    {
        InputData input = new InputData(
#if TEST
            check
#endif
            );
        
        // Graph size
        int vars = rand.Next(vars_min, vars_max + 1);
        int max_width = rand.Next(3, 2 * vars + 1);
        
        // Generate a random layered DAG
        InputGenerator.Graph.Generator generator = new InputGenerator.Graph.Generator(rand);
        GraphData graphData = generator.GenerateLayeredDAG(vars + 1, vars, max_width, out_degree_max);
        input.graph_data = graphData;
        
        // Generate random weights and delays for the edges of the DAG
        int weight_delay_correlation = rand.Next(0, 100);
        (input.weight, input.delay) = GenerateCosts(graphData,
            max_edge_weight: rand.Next(1, Math.Min(5000, input.number_of_edges)),
            max_edge_delay: rand.Next(1, Math.Min(5000, input.number_of_edges)),
            correlation: weight_delay_correlation / 100.0,
            out int pow_edge_weight, out int pow_edge_delay
        );
        
        // Calculate a delay threshold such that in most cases at least the shortest weight path is infeasible and at least one path is feasible.
        // This ensures that the problem is non-trivial and requires the algorithm to find a solution within the given constraint.
        // But also make it possible that the shortest weight path is feasible or that no path is feasible, to test the algorithm's ability to handle edge cases.
        input.max_delay = rand.Next(input.least_delay - 1, input.delay_along_shortest_weight + 1);
        
        return (input, new GeneratorData()
        {
            weight_delay_correlation = weight_delay_correlation,
            pow_edge_weight = pow_edge_weight,
            pow_edge_delay = pow_edge_delay
        });
    }
    
    private (int[][], int[][]) GenerateCosts(GraphData graphData, int max_edge_weight, int max_edge_delay, double correlation, out int pow_edge_weight, out int pow_edge_delay)
    {
        int number_of_nodes = graphData.edges.Length;
        
        // assign random weights on edges
        int[][] weight = new int[number_of_nodes][];
        for (int i = 0, j; i < number_of_nodes; i++)
        {
            int[] edges = graphData.edges[i];
            weight[i] = new int[edges.Length];
            for (j = 0; j < edges.Length; ++j)
            {
                weight[i][j] = rand.Next(0, max_edge_weight);
            }
        }

        // assign random delays on edges
        int[][] delay = new int[number_of_nodes][];
        for (int i = 0, j; i < number_of_nodes; i++)
        {
            int[] edges = graphData.edges[i];
            delay[i] = new int[edges.Length];
            for (j = 0; j < edges.Length; ++j)
            {
                delay[i][j] = (int)(correlation * (max_edge_weight - weight[i][j]) + (1 - correlation) * rand.Next(0, max_edge_delay));
            }
        }

        pow_edge_weight = rand.Next(1, 3);
        for (int k = 1, i, j; k < pow_edge_weight; k++)
            for (i = 0; i < weight.Length; ++i)
                for (j = 0; j < weight[i].Length; ++j)
                    weight[i][j] *= weight[i][j];

        pow_edge_delay = rand.Next(1, 3);
        for (int k = 1, i, j; k < pow_edge_delay; k++)
            for (i = 0; i < delay.Length; ++i)
                for (j = 0; j < delay[i].Length; ++j)
                    delay[i][j] *= delay[i][j];

        return (weight, delay);
    }
}
