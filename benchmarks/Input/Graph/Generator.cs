namespace InputGenerator.Graph;

public class GeneratorParameters
{
    /// <summary>
    /// min number of layers in the generated graph
    /// </summary>
    public int VarsMin { get; set; } =
#if TEST
        5;
#else
        50;
#endif
    /// <summary>
    /// max number of layers in the generated graph
    /// </summary>
    public int VarsMax { get; set; } =
#if TEST
        10;
#else
        500;
#endif
    /// <summary>
    /// maximum number of nodes on a single layer
    /// defaulted relative to the height (number of layers) if null
    /// </summary>
    public int? MaxWidth { get; set; } = null;
    
    /// <summary>
    /// max number of outgoing edges per node (min = 1)
    /// </summary>
    public int OutDegreeMax { get; set; } = 5;
}

public class Generator(Random rand)
{
    public GraphData GenerateLayeredDAG(GeneratorParameters parameters)
    {
        // Graph size
        int vars = rand.Next(parameters.VarsMin, parameters.VarsMax + 1);  // number of layers - 1
        int max_width = parameters.MaxWidth ?? rand.Next(3, 2 * vars + 1); // maximum number of nodes on a single layer
        int out_degree_max = parameters.OutDegreeMax;                      // maximum edges out of any node

        // create a DAG
        int[] buckets = new int[max_width];
        List<List<int>> arcs = new List<List<int>>();
        int[][] layers = new int[vars + 1][];
        int number_of_nodes = 0;

        // start with a single source node
        layers[0] = new int[1];
        layers[0][0] = number_of_nodes++;
        arcs.Add(new List<int>());

        // iterate over the layers and create edges to the next layer
        // making nodes on the next layer as edges come in
        for (int l = 1, n, k; l < vars; ++l)
        {
            for (n = 0; n < max_width; ++n) buckets[n] = -1;

            int number_of_nodes_layer = 0;
            for (n = 0; n < layers[l - 1].Length; ++n)
            {
                int out_degree = rand.Next(1, out_degree_max + 1);
                for (k = 0; k < out_degree; ++k)
                {
                    int dest = rand.Next(0, max_width);
                    if (buckets[dest] < 0)
                    {
                        buckets[dest] = number_of_nodes + number_of_nodes_layer++;
                        arcs.Add(new List<int>());
                    }
                    arcs[layers[l - 1][n]].Add(buckets[dest]);
                }
            }

            layers[l] = new int[number_of_nodes_layer];
            for (n = 0; n < number_of_nodes_layer; ++n)
            {
                layers[l][n] = number_of_nodes++;
            }
        }

        // connect everything to the terminal
        for (int n = 0; n < layers[vars - 1].Length; ++n)
        {
            arcs[layers[vars - 1][n]].Add(number_of_nodes);
        }
        layers[vars] = new int[1];
        layers[vars][0] = number_of_nodes++;
        arcs.Add(new List<int>());

        // convert arcs list to edges
        int[][] edges = new int[number_of_nodes][];
        for (int n = 0, k; n < number_of_nodes; ++n)
        {
            edges[n] = new int[arcs[n].Count];
            for (k = 0; k < arcs[n].Count; ++k)
            {
                edges[n][k] = arcs[n][k];
            }
        }

        return new GraphData(edges, layers);
    }
}
