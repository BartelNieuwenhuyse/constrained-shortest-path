using InputGenerator.Graph;
using DelayConstrainedShortestPath;

namespace InputGenerator.DCSP;

public class InputData
{
    public InputData(
#if TEST
        bool check
#endif
    )
    {
#if TEST
        this.check = check;
#endif
    }
#if TEST
    /// <summary>
    /// debuging by automatic checks
    /// </summary>
    private bool check;
#endif
    /// <summary>
    /// GraphData to build the graph
    /// </summary>
    private GraphData _graph_data;
    public GraphData graph_data { set { _graph_data = value; invalidate_cache(); } }

    /// <summary>
    /// Problem data:
    /// min weight[i,j] * x[i,j]
    /// s.t. delay[i,j] * x[i,j] < max_delay
    /// </summary>
    private int[][] _weight = null!;
    public int[][] weight { set  { _weight = value; invalidate_cache(); } }

    private int[][] _delay = null!;
    public int[][] delay { set  { _delay = value; invalidate_cache(); } }

    private long _max_delay;
    public long max_delay { get => _max_delay; set { _max_delay = value; invalidate_cache(); } }

    public Input CreateInput()
    {
        return new Input()
        {
            graph = GraphBuilder.Build(_graph_data),
            delay = Copy(_delay),
            weight = Copy(_weight),
            max_delay = _max_delay
        };
    }

    /// <summary>
    /// Graph size
    /// </summary>
    public int number_of_layers => _graph_data.number_of_layers;
    public int number_of_nodes => _graph_data.number_of_nodes;
    public int number_of_edges => _graph_data.number_of_edges;
    public int max_width => _graph_data.max_width;
    
    /// <summary>
    /// Weight/Delay Paths
    /// </summary>
    private long? _least_delay;
    public long least_delay
    {
        get
        {
            if (!_least_delay.HasValue) _least_delay = ShortestPath(_delay);
            return _least_delay.Value;
        }
    }

    private long? _shortest_weight;
    public long shortest_weight
    {
        get
        {
            if (!_shortest_weight.HasValue)  _shortest_weight = ShortestPath(_weight);
            return _shortest_weight.Value;
        }
    }
    
    private long? _delay_along_shortest_weight;
    public long delay_along_shortest_weight
    {
        get
        {
            if (!_delay_along_shortest_weight.HasValue) _delay_along_shortest_weight = DelayAlongShortestWeight();
            return  _delay_along_shortest_weight.Value;
        }
    }

    /// <summary>
    /// Invalidate the cached entries:
    /// Whenever the data changes, derived metrics should be recomputed
    /// </summary>
    private void invalidate_cache()
    {
        _least_delay = null;
        _delay_along_shortest_weight = null;
        _shortest_weight = null;
    }
    
    /// <summary>
    /// Internal helper to copy a jagged array
    /// </summary>
    private static T[][] Copy<T>(T[][] source)
    {
        var copy = new T[source.Length][];
        for (int n = 0; n < source.Length; ++n)
        {
            copy[n] = new T[source[n].Length];
            Array.Copy(source[n], copy[n], source[n].Length);
        }
        return copy;
    }

    
    /// <summary>
    /// calculate the path with least cost
    /// i.e. the shortest path for cost
    /// </summary>
    /// <returns>the cost of the least cost path</returns>
    private long ShortestPath(int[][] cost)
    {
        // keep two distance arrays (least cost)
        long[] cost_top = new long[max_width];     // least cost distance to nodes in layer l + 1 
        long[] cost_bottom = new long[max_width];  // least cost distance to nodes in layer l
        cost_top[0] = 0;                           // initialize least cost distance of source node to 0            

        for (int l = 0, n, e; l < number_of_layers - 1; ++l)
        {
            int[] layer_top = _graph_data.layers[l];
            int[] layer_bottom = _graph_data.layers[l + 1];

            // initialize distance layer l + 1 to large
            for (n = 0; n < layer_bottom.Length; ++n) cost_bottom[n] = Inf.PosInf;

            // iterate over each edge from layer l to layer l + 1
            for (n = 0; n < layer_top.Length; ++n)
            {
                int node_top = layer_top[n];
                for (e = 0; e < _graph_data.edges[node_top].Length; ++e)
                {
                    int node_bottom = _graph_data.edges[node_top][e];
                    int index_in_layer_bottom = node_bottom - layer_bottom[0];
#if TEST
                    if (check && layer_bottom[index_in_layer_bottom] != node_bottom) PrintFailedCheck($"Layers expected to have consecutive node indices"); 
#endif
                    // calculate the least cost path
                    long new_cost = cost_top[n] + cost[node_top][e];
                    if (new_cost < cost_bottom[index_in_layer_bottom])
                    {
                        // shorter cost path found
                        cost_bottom[index_in_layer_bottom] = new_cost;
                    }
                }
            }

            // make top bottom for next iteration
            (cost_bottom, cost_top) = (cost_top, cost_bottom);
        }

        // least cost of terminal node
        return cost_top[0]; // due to the swap above, the least cost of the terminal node is now in cost_top[0]
    }

    /// <summary>
    /// calculate the path with shortest weight
    /// i.e. the shortest path for cost (weight)
    /// </summary>
    /// <returns>the delay of the shortest weight path</returns>
    private long DelayAlongShortestWeight()
    {
        // keep two distance arrays (shortest weight)
        long[] weight_top = new long[max_width];     // shortest weight distance to nodes in layer l + 1 
        long[] weight_bottom = new long[max_width];  // shortest weight distance to nodes in layer l
        weight_top[0] = 0;                           // initialize shortest weight distance of source node to 0

        long[] delay_top = new long[max_width];      // delay along shortest weight distance to nodes in layer l + 1 
        long[] delay_bottom = new long[max_width];   // delay along shortest weight distance to nodes in layer l
        delay_top[0] = 0;                            // initialize delay distance of source node to 0

        for (int l = 0, n, e; l < number_of_layers - 1; ++l)
        {
            int[] layer_top = _graph_data.layers[l];
            int[] layer_bottom = _graph_data.layers[l + 1];

            // initialize distance layer l + 1 to large
            for (n = 0; n < layer_bottom.Length; ++n) weight_bottom[n] = Inf.PosInf;

            // iterate over each edge from layer l to layer l + 1
            for (n = 0; n < layer_top.Length; ++n)
            {
                int node_top = layer_top[n];
                for (e = 0; e < _graph_data.edges[node_top].Length; ++e)
                {
                    int node_bottom = _graph_data.edges[node_top][e];
                    int index_in_layer_bottom = node_bottom - layer_bottom[0];
#if TEST
                    if (check && layer_bottom[index_in_layer_bottom] != node_bottom) PrintFailedCheck($"Layers expected to have consecutive node indices"); 
#endif
                    // calculate the shortest weight path
                    long new_weight = weight_top[n] + _weight[node_top][e];
                    if (new_weight < weight_bottom[index_in_layer_bottom])
                    {
                        // shorter delay path found
                        weight_bottom[index_in_layer_bottom] = new_weight;

                        // update the delay along the shortest weight path
                        delay_bottom[index_in_layer_bottom] = delay_top[n] + _delay[node_top][e];
                    }
                }
            }

            // make top bottom for next iteration
            (weight_bottom, weight_top) = (weight_top, weight_bottom);
            (delay_bottom, delay_top) = (delay_top, delay_bottom);
        }

        // delay along the shortest weight path
        return delay_top[0];
    }
#if TEST
    private void PrintFailedCheck(string message)
    {
        Console.WriteLine(message);
        Console.ReadLine();
    }
#endif
}