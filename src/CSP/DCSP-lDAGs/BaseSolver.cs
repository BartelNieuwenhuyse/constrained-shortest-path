using System.Numerics;
using DataStructures;

namespace DelayConstrainedShortestPath;

/// <summary>
/// Base class for solvers of the Delay Constrained Shortest Path problem
/// </summary>
public abstract class BaseSolver
{
    #region data

    /// <summary>
    /// Problem data:
    /// min weight[i,j] * x[i,j]
    /// s.t. delay[i,j] * x[i,j] &lt; max_delay
    /// </summary>
    protected Graph graph;
    protected int[][] weight;
    protected int[][] delay;
    protected long max_delay;

    /// <summary>
    /// Solution
    /// </summary>
    protected Feasibility _feasibility;

    // primal solution
    protected long _upper_bound_weight = Inf.PosInf;
    protected long _upper_bound_delay;
    protected Edge[] _upper_bound_path = Array.Empty<Edge>();

    protected void set_primal_solution(long path_weight, long path_delay, Edge[] path)
    {
        set_primal_solution(path_weight, path_delay);
        this._upper_bound_path = path;
    }
    protected void set_primal_solution(long path_weight, long path_delay)
    {
#if PRINT_PROGRESS
        PrintIteration(path_weight, path_delay, Feasibility.feasible);
#endif
        this._upper_bound_weight = path_weight;
        this._upper_bound_delay = path_delay;
    }

#if TEST
    /// <summary>
    /// debugging by automatic checks and printing the problem
    /// </summary>
    protected bool verbose;
    protected bool check;
#endif
    /// <summary>
    /// Instrumentation counters
    /// </summary>
    protected BigInteger _iteration;
#if INSTRUMENTATION
    protected InstrumentationCounters counters = new InstrumentationCounters();
#endif
    #endregion

    /// <summary>
    /// Constructor
    /// </summary>
    /// <param name="input">The problem input data for the solver</param>
    /// <param name="verbose">Whether to enable verbose output.</param>
    /// <param name="check">Whether to perform checks.</param>
    public BaseSolver(Input input
#if TEST
        , bool verbose
        , bool check
#endif
        )
    {
        this.graph = input.graph;
        this.weight = input.weight;
        this.delay = input.delay;
        this.max_delay = input.max_delay;
#if TEST
        this.verbose = verbose;
        this.check = check;

        if (verbose) { PrintProblem(); }
#endif
    }

    #region algorithmic helpers
    
    /// <summary>
    /// Helper classes to reuse memory across multiple calls
    /// to the same procedure
    /// </summary>
    protected class PathWorkSpace<T>(int capacity)
    {
        public readonly T[] array_top = new T[capacity];
        public readonly T[] array_bottom = new T[capacity];
    }
    
    /// <summary>
    /// Shortest distances from each node to the terminal
    /// for distance metric cost (weight + lambda * delay)
    /// </summary>
    /// <param name="lambda">the Lagrangian multiplier for the delay constraint</param>
    /// <param name="smallest_cost_per_node">stores the shortest distance (cost) to the terminal for each node</param>
    /// <param name="predecessor_per_node">stores the predecessor edge for each node along the shortest cost path</param>
    /// <returns>shortest source to terminal cost, weight along the shortest cost path, delay along the shortest cost path</returns>
    protected (long,long) smallest_cost_from_terminal(Lambda lambda, Distances[] smallest_cost_per_node, Edge[] predecessor_per_node)
    {
        // initialize shortest path distance of terminal node to 0
        smallest_cost_per_node[graph.terminal.index_in_graph] = new Distances() { weight = 0, delay = 0 };

        for (int l = graph.number_of_layers - 2, n, e; l >= 0; --l)
        {
            Layer layer_top = graph.layers[l];

            // iterate over each edge from layer l to layer l - 1
            for (n = 0; n < layer_top.number_of_nodes; ++n)
            {
                Node node_top = layer_top.nodes[n];

                for (e = 0; e < node_top.number_of_edges_out; ++e)
                {
                    Edge edge = node_top.edges_out[e];
                    Node node_bottom = edge.node_out(graph);

                    // calculate the shortest path
                    long new_weight = smallest_cost_per_node[node_bottom.index_in_graph].weight + weight[node_top.index_in_graph][edge.index_in_node_in];
                    long new_delay = smallest_cost_per_node[node_bottom.index_in_graph].delay + delay[node_top.index_in_graph][edge.index_in_node_in];
                    if (e == 0 || (BigInteger)lambda.denominator * new_weight + (BigInteger)lambda.numerator * new_delay
                                  < (BigInteger)lambda.denominator * smallest_cost_per_node[node_top.index_in_graph].weight 
                                    + (BigInteger)lambda.numerator * smallest_cost_per_node[node_top.index_in_graph].delay)
                    {
                        // shorter path found
                        smallest_cost_per_node[node_top.index_in_graph] = new Distances() { weight = new_weight, delay = new_delay };

                        // store the predecessor of the node on the shortest path and the delay and weight along the shortest cost path
                        predecessor_per_node[node_top.index_in_graph] = edge;
                    }
                }
            }
#if TEST
            if (verbose)
            {
                Console.Write($"Cost distances layer {l}:");
                for (n = 0; n < layer_top.number_of_nodes; ++n) Console.Write($" {smallest_cost_per_node[layer_top.nodes[n].index_in_graph]}");
                Console.Write(Environment.NewLine);
            }
#endif
        }

        return (smallest_cost_per_node[graph.source.index_in_graph].weight, smallest_cost_per_node[graph.source.index_in_graph].delay);
    }

    /// <summary>
    /// Shortest distances from each node to the terminal
    /// for distance metric weight
    /// </summary>
    /// <param name="shortest_weight_per_node">stores the shortest distance (weight) to the terminal for each node</param>
    /// <param name="predecessor_per_node">stores the predecessor of each node on the shortest path</param>
    /// <param name="workspace">workspace initialized outside this function to at least graph.max_width size</param>
    /// <returns>shortest source to terminal weight and the delay along the shortest weight path</returns>
    protected (long, long) shortest_weight_from_terminal(long[] shortest_weight_per_node, Edge[] predecessor_per_node, PathWorkSpace<long> workspace)
    {
        // keep two distance arrays (least delay)
        long[] delay_top = workspace.array_top;           // least delay distance to nodes in layer l + 1 
        long[] delay_bottom = workspace.array_bottom;     // least delay distance to nodes in layer l
        delay_bottom[graph.terminal.index_in_layer] = 0; // initialize least delay distance of terminal node to 0

        // initialize shortest path distance of terminal node to 0
        Node terminal = graph.terminal;
        shortest_weight_per_node[terminal.index_in_graph] = 0;

        for (int l = graph.number_of_layers - 2, n, e; l >= 0; --l)
        {
            Layer layer_top = graph.layers[l];

            // iterate over each edge from layer l to layer l - 1
            for (n = 0; n < layer_top.number_of_nodes; ++n)
            {
                Node node_top = layer_top.nodes[n];

                for (e = 0; e < node_top.number_of_edges_out; ++e)
                {
                    Edge edge = node_top.edges_out[e];
                    Node node_bottom = edge.node_out(graph);

                    // calculate the shortest path
                    long new_weight = shortest_weight_per_node[node_bottom.index_in_graph] + weight[node_top.index_in_graph][edge.index_in_node_in];
                    if (e == 0 || new_weight < shortest_weight_per_node[node_top.index_in_graph])
                    {
                        // shorter path found
                        shortest_weight_per_node[node_top.index_in_graph] = new_weight;

                        // store the predecessor of the node on the shortest path and the delay along the shortest weight path
                        predecessor_per_node[node_top.index_in_graph] = edge;
                        delay_top[node_top.index_in_layer] = delay_bottom[node_bottom.index_in_layer] + delay[node_top.index_in_graph][edge.index_in_node_in];
                    }
                }
            }
#if TEST
            if (verbose)
            {
                Console.Write($"Weight distances layer {l}:");
                for (n = 0; n < layer_top.number_of_nodes; ++n) Console.Write($" {shortest_weight_per_node[layer_top.nodes[n].index_in_graph]}");
                Console.Write(Environment.NewLine);
            }
#endif
            // make top bottom for next iteration
            (delay_bottom, delay_top) = (delay_top, delay_bottom);
        }

        return (shortest_weight_per_node[graph.source.index_in_graph], delay_bottom[graph.source.index_in_layer]);
    }

    /// <summary>
    /// Shortest distances from each node to the terminal
    /// for distance metric weight
    /// </summary>
    /// <param name="shortest_weight_per_node">stores the shortest distance (weight) to the terminal for each node</param>
    /// <param name="predecessor_per_node">stores the predecessor of each node on the shortest path</param>
    /// <returns>shortest source to terminal weight and the delay along the shortest weight path</returns>
    protected (long, long) shortest_weight_from_terminal(long[] shortest_weight_per_node, Edge[] predecessor_per_node)
    {
        return shortest_weight_from_terminal(shortest_weight_per_node, predecessor_per_node, new PathWorkSpace<long>(graph.max_width));
    }

    /// <summary>
    /// Shortest distances from each node to the terminal
    /// for distance metric delay
    /// </summary>
    /// <param name="least_delay_per_node">stores the shortest distances (delay) to the terminal for each node</param>
    /// <param name="predecessor_per_node">stores the predecessor of each node on the shortest path</param>
    /// <param name="workspace">workspace initialized outside this function to at least graph.max_width size</param>
    /// <returns>shortest source to terminal distance and shortest weight along the least delay path</returns>
    protected (long, long) least_delay_from_terminal(long[] least_delay_per_node, Edge[] predecessor_per_node, PathWorkSpace<long> workspace)
    {
        // keep two distance arrays (shortest weight)
        long[] weight_top = workspace.array_top;           // shortest weight distance to nodes in layer l + 1 
        long[] weight_bottom = workspace.array_bottom;     // shortest weight distance to nodes in layer l
        weight_bottom[graph.terminal.index_in_layer] = 0; // initialize shortest weight distance of terminal node to 0

        // initialize shortest path distance of terminal node to 0
        Node terminal = graph.terminal;
        least_delay_per_node[terminal.index_in_graph] = 0;

        for (int l = graph.number_of_layers - 2, n, e; l >= 0; --l)
        {
            Layer layer_top = graph.layers[l];

            // iterate over each edge from layer l to layer l - 1
            for (n = 0; n < layer_top.number_of_nodes; ++n)
            {
                Node node_top = layer_top.nodes[n];

                for (e = 0; e < node_top.number_of_edges_out; ++e)
                {
                    Edge edge = node_top.edges_out[e];
                    Node node_bottom = edge.node_out(graph);

                    // calculate the shortest path
                    long new_delay = least_delay_per_node[node_bottom.index_in_graph] + delay[node_top.index_in_graph][edge.index_in_node_in];
                    if (e == 0 || new_delay < least_delay_per_node[node_top.index_in_graph])
                    {
                        // shorter path found
                        least_delay_per_node[node_top.index_in_graph] = new_delay;

                        // store the predecessor of the node on the shortest path and the weight along the least delay path
                        predecessor_per_node[node_top.index_in_graph] = edge;
                        weight_top[node_top.index_in_layer] = weight_bottom[node_bottom.index_in_layer] + weight[node_top.index_in_graph][edge.index_in_node_in];
                    }
                }
            }
#if TEST
            if (verbose)
            {
                Console.Write($"Delay distances layer {l}:");
                for (n = 0; n < layer_top.number_of_nodes; ++n) Console.Write($" {least_delay_per_node[layer_top.nodes[n].index_in_graph]}");
                Console.Write(Environment.NewLine);
            }
#endif
            // make top bottom for next iteration
            (weight_top, weight_bottom) = (weight_bottom, weight_top);
        }

        return (least_delay_per_node[graph.source.index_in_graph], weight_bottom[graph.source.index_in_layer]);
    }

    /// <summary>
    /// Shortest distances from each node to the terminal
    /// for distance metric delay
    /// </summary>
    /// <param name="least_delay_per_node">stores the shortest distances (delay) to the terminal for each node</param>
    /// <param name="predecessor_per_node">stores the predecessor of each node on the shortest path</param>
    /// <returns>shortest source to terminal distance and shortest weight along the least delay path</returns>
    protected (long, long) least_delay_from_terminal(long[] least_delay_per_node, Edge[] predecessor_per_node)
    {
        return least_delay_from_terminal(least_delay_per_node, predecessor_per_node, new PathWorkSpace<long>(graph.max_width));
    }

    /// <summary>
    /// Used to reconstruct the source to terminal path
    /// From the predecessor structure created from the shortest_[*]_from_terminal functions
    /// </summary>
    /// <param name="predecessor_per_node">Array of predecessor edges for each node</param>
    /// <param name="path">Preassigned array of edges to represent the path from source to terminal</param>
    protected void path_from_source(Edge[] predecessor_per_node, Edge[] path)
    {
        Node node = graph.source;
        for (int l = 1; l < graph.number_of_layers; ++l)
        {
            Edge edge = predecessor_per_node[node.index_in_graph];
            path[l] = edge;
            node = edge.node_out(graph);
        }
    }
    
    /// <summary>
    /// Used to reconstruct the source to terminal path
    /// From the predecessor structure created from the shortest_[*]_from_terminal functions
    /// </summary>
    /// <param name="predecessor_per_node">Array of predecessor edges for each node</param>
    /// <returns>Array of edges representing the path from source to terminal</returns>
    protected Edge[] get_path_from_source(Edge[] predecessor_per_node)
    {
        Edge[] result = new Edge[graph.number_of_layers];
        path_from_source(predecessor_per_node, result);
        return result;
    }

    /// <summary>
    /// Resize the array to have at least K capacity, but not more than 2 * K capacity
    /// </summary>
    /// <param name="arr">Array to be resized</param>
    /// <param name="min_cap">Minimum required capacity</param>
    public void ensure<T>(ref T[] arr, int min_cap)
    {
#if _TEST // enable during testing to catch bugs with array resizing, forcing IndexOutOfRangeException when the array is indexed outside of its size but within its capacity
        T[] new_arr = new T[min_cap];
        if (arr != null)
        {
            Array.Copy(arr, new_arr, arr.Length > min_cap ? min_cap : arr.Length);
            Array.Fill(arr, default(T));
        }
        arr = new_arr;
#else
        arr ??= new T[min_cap > 4 ? min_cap : 4];

        if (arr.Length >= min_cap && arr.Length < 2 * min_cap) return; // already have enough capacity and not too much extra capacity

        // calculate new capacity: double in size if not enough, halve in size if too much
        int capacity = arr.Length < min_cap ? arr.Length * 2 : arr.Length / 2;
        if (capacity < min_cap) { capacity = min_cap; }
        if (capacity < 4) { capacity = 4; }
        
        // resize keeps the data of the original array
        Array.Resize(ref arr, capacity);
#endif
    }

    /// <summary>
    /// Calculate the weight of a path given its edges
    /// </summary>
    /// <param name="path">Array of edges representing the path where the array has size equal to the number of layers in the graph and edges are stored in order from source to terminal from index 1 to number of layers - 1</param>
    /// <returns>The total weight of the path</returns>
    protected long get_path_weight(Edge[] path)
    {
        long path_weight = 0;
        for (int l = 1; l < graph.number_of_layers; ++l)
        {
            Edge edge = path[l];
            path_weight += weight[edge.index_in_graph_of_node_in][edge.index_in_node_in];
        }
        return path_weight;
    }

    /// <summary>
    /// Calculate the delay of a path given its edges
    /// </summary>
    /// <param name="path">Array of edges representing the path where the array has size equal to the number of layers in the graph and edges are stored in order from source to terminal from index 1 to number of layers - 1</param>
    /// <returns>The total delay of the path</returns>
    protected long get_path_delay(Edge[] path)
    {
        long path_delay = 0;
        for (int l = 1; l < graph.number_of_layers; ++l)
        {
            Edge edge = path[l];
            path_delay += delay[edge.index_in_graph_of_node_in][edge.index_in_node_in];
        }
        return path_delay;
    }
#endregion

    #region precision
    /// <summary>
    /// Double precision, consider two doubles equal when they are within precision of one another
    /// </summary>
    protected readonly DoubleComparer comparer = new DoubleComparer();
    protected bool IsEqual(double a, double b)
    {
        return comparer.Compare(a, b) == 0;
    }
    protected bool IsEqualSmaller(double a, double b)
    {
        return comparer.Compare(a, b) <= 0;
    }
    protected bool IsEqualBigger(double a, double b)
    {
        return comparer.Compare(a, b) >= 0;
    }
    protected bool IsBigger(double a, double b)
    {
        return comparer.Compare(a, b) > 0;
    }
    protected bool IsSmaller(double a, double b)
    {
        return comparer.Compare(a, b) < 0;
    }
    #endregion

    #region print
    public void PrintProblem()
    {
        for (int l = 0; l < graph.number_of_layers; ++l)
        {
            Console.WriteLine($"Layer {l}");
            Layer layer = graph.layers[l];
            for (int n = 0; n < layer.number_of_nodes; ++n)
            {
                Node node = layer.nodes[n];
                Console.WriteLine($"Node {node.index_in_graph}");
                for (int e = 0; e < node.number_of_edges_in; ++e)
                {
                    Edge edge = node.edges_in[e];
                    Console.WriteLine($"Edge from {edge.index_in_graph_of_node_in} to {edge.index_in_graph_of_node_out} with weight {weight[edge.index_in_graph_of_node_in][edge.index_in_node_in]} and delay {delay[edge.index_in_graph_of_node_in][edge.index_in_node_in]}");
                }
            }
        }
    }

    public void PrintInput()
    {
        Console.WriteLine($"int[][] layer = new int[{graph.number_of_layers}][];");
        for (int l = 0; l < graph.number_of_layers; ++l)
        {
            Console.Write($"layer[{l}] = new int[] {{ ");

            Layer layer = graph.layers[l];
            for (int n = 0; n < layer.number_of_nodes; ++n)
            {
                if (n > 0) Console.Write(", ");
                Console.Write($"{layer.nodes[n].index_in_graph}");
            }
            Console.Write(" };" + Environment.NewLine);
        }

        Console.WriteLine($"int[][] graph = new int[{graph.number_of_nodes}][];");
        for (int l = 1; l < graph.number_of_layers; ++l)
        {
            Layer layer_top = graph.layers[l - 1];
            for (int n = 0; n < layer_top.number_of_nodes; ++n)
            {
                Node node_top = layer_top.nodes[n];
                Console.Write($"graph[{node_top.index_in_graph}] = new int[] {{ ");
                for (int e = 0; e < node_top.number_of_edges_out; ++e)
                {
                    if (e > 0) Console.Write(", ");
                    Console.Write(node_top.edges_out[e].index_in_graph_of_node_out);
                }
                Console.Write(" };" + Environment.NewLine);
            }
        }
        Console.WriteLine($"graph[{graph.number_of_nodes - 1}] = new int[] {{ }};");

        Console.WriteLine($"int[][] weight = new int[{graph.number_of_nodes}][];");
        for (int n = 0; n < weight.Length; ++n)
        {
            Console.Write($"weight[{n}] = new int[] {{ ");
            for (int e = 0; e < weight[n].Length; ++e)
            {
                if (e > 0) Console.Write(", ");
                Console.Write($"{weight[n][e]}");
            }
            Console.Write(" };" + Environment.NewLine);
        }

        Console.WriteLine($"int[][] delay = new int[{graph.number_of_nodes}][];");
        for (int n = 0; n < delay.Length; ++n)
        {
            Console.Write($"delay[{n}] = new int[] {{ ");
            for (int e = 0; e < delay[n].Length; ++e)
            {
                if (e > 0) Console.Write(", ");
                Console.Write($"{delay[n][e]}");
            }
            Console.Write(" };" + Environment.NewLine);
        }
        Console.WriteLine($"int max_delay = {max_delay};");
    }
#if TEST
    protected void PrintFailedCheck(string message)
    {
        PrintInput();
        Console.WriteLine(message);
        Console.ReadLine();
    }
#endif
#if PRINT_PROGRESS
    protected virtual void PrintStart()
    {
#if TEST
        if (verbose) return;
#endif
        Console.WriteLine("     | weight        | delay         ");
        Console.WriteLine("-------------------------------------");
    }

    protected void PrintIteration(long? path_weight, long? path_delay, Feasibility feasibility)
    {
#if TEST
        if (verbose) return;
#endif
        string path_weight_ = path_weight != null ? $"{path_weight}" : "-";
        string path_delay_ = path_delay != null ? $"{path_delay} <= {max_delay}" : "-";
        Console.WriteLine($"{_iteration.ToString().PadRight(5, ' ')}| {path_weight_.PadRight(14, ' ')}| {path_delay_.PadRight(14, ' ')}");
    }
#endif
    #endregion
}

/// <summary>
/// Base class for dual solvers of the Delay Constrained Shortest Path problem
/// </summary>
public abstract class BaseDualSolver : BaseSolver
{
    // dual solution
    protected long _dual_path_weight;
    protected long _dual_path_delay;
    protected Lambda _dual_lambda;

    protected void set_dual_solution(long path_weight, long path_delay, Lambda lambda)
    {
        this._dual_path_weight = path_weight;
        this._dual_path_delay = path_delay;
        this._dual_lambda = lambda;
#if PRINT_PROGRESS
        PrintIteration(lambda.as_double, path_weight, path_delay, Feasibility.feasible);
#endif
        // if it is better than the best primal solution so far
        if (_upper_bound_weight > path_weight)
        {
            // update the best primal solution found so far
            this._upper_bound_weight = path_weight;
            this._upper_bound_delay = path_delay;
        }
    }
    
    /// <summary>
    /// Constructor
    /// </summary>
    /// <param name="input">The problem input data for the solver</param>
    /// <param name="verbose">Whether to enable verbose output.</param>
    /// <param name="check">Whether to perform checks.</param>
    public BaseDualSolver(Input input
#if TEST
        , bool verbose = false, bool check = false
#endif
        ) : base(input
#if TEST
            , verbose, check
#endif
            )
    {
    }

    #region algorithmic helpers
    
    /// <summary>
    /// Helper classes to reuse memory across multiple calls
    /// to the same procedure
    /// </summary>
    protected class PathCostWorkSpace(int capacity)
    {
        public readonly long[] delay_top = new long[capacity];
        public readonly long[] delay_bottom = new long[capacity];
        public readonly long[] weight_top = new long[capacity];
        public readonly long[] weight_bottom = new long[capacity];
    }
    
    /// <summary>
    /// calculate the shortest path for aggregated cost (weight + lambda * delay)
    /// </summary>
    /// <param name="lambda">factor in aggregated cost (weight + lambda * delay)</param>
    /// <param name="workspace">workspace initialized outside this function to at least graph.max_width size</param>
    /// <returns>(weight, delay) pair of smallest cost path</returns>
    protected (long, long) smallest_cost(Lambda lambda, PathCostWorkSpace workspace)
    {
        // keep four distance arrays (shortest distance for aggregated cost (weight + lambda * delay))
        long[] delay_top = workspace.delay_top;          // shortest path distance (delay) to nodes in layer l 
        long[] delay_bottom = workspace.delay_bottom;    // shortest path distance (delay) to nodes in layer l + 1
        long[] weight_top = workspace.weight_top;        // shortest path distance (weight) to nodes in layer l 
        long[] weight_bottom = workspace.weight_bottom;  // shortest path distance (weight) to nodes in layer l + 1
        
        // initialize shortest path distances of source node to 0
        delay_top[graph.source.index_in_layer] = 0;
        weight_top[graph.source.index_in_layer] = 0;
        
        for (int l = 1, n, e; l < graph.number_of_layers; ++l)
        {
            Layer layer_bottom = graph.layers[l];

            // iterate over each edge from layer l to layer l + 1
            for (n = 0; n < layer_bottom.number_of_nodes; ++n)
            {
                Node node_bottom = layer_bottom.nodes[n];
                for (e = 0; e < node_bottom.number_of_edges_in; ++e)
                {
                    Edge edge = node_bottom.edges_in[e];
                    Node node_top = edge.node_in(graph);

                    // calculate the shortest path for cost (weight + lambda * delay)
                    long new_weight = weight_top[node_top.index_in_layer] + weight[node_top.index_in_graph][edge.index_in_node_in];
                    long new_delay = delay_top[node_top.index_in_layer] + delay[node_top.index_in_graph][edge.index_in_node_in];
                    if (e == 0 || (BigInteger)lambda.denominator * new_weight + (BigInteger)lambda.numerator * new_delay 
                                  < (BigInteger)lambda.denominator * weight_bottom[n] + (BigInteger)lambda.numerator * delay_bottom[n])
                    {
                        // shorter path for cost (weight + lambda * delay) found
                        weight_bottom[n] = new_weight;
                        delay_bottom[n] = new_delay;

                        // make this edge part of the shortest path
                        node_bottom.edges_in[e] = node_bottom.edges_in[0];
                        node_bottom.edges_in[0] = edge;
                    }
                }
            }
#if TEST
            if (verbose)
            {
                Console.Write($"Aggregated cost distances layer {l}:");
                for (n = 0; n < layer_bottom.number_of_nodes; ++n) Console.Write($" {weight_bottom[n] + lambda.as_double * delay_bottom[n]}");
                Console.Write(Environment.NewLine);
            }
#endif
            // make top bottom for next iteration
            (weight_bottom, weight_top) = (weight_top, weight_bottom);
            (delay_bottom, delay_top) = (delay_top, delay_bottom);
        }
#if TEST
        if (check)
        {
            if (path_weight_from_first_edge() != weight_top[graph.terminal.index_in_layer]) { PrintFailedCheck($"Path weight reconstruction {path_weight_from_first_edge()} gives a different path {weight_top[graph.terminal.index_in_layer]} after shortest path calculation"); }
            if (path_delay_from_first_edge() != delay_top[graph.terminal.index_in_layer]) { PrintFailedCheck($"Path delay reconstruction {path_delay_from_first_edge()} gives a different path {delay_top[graph.terminal.index_in_layer]} after shortest path calculation"); }
        }
#endif
        return (weight_top[graph.terminal.index_in_layer], delay_top[graph.terminal.index_in_layer]);
    }

    /// <summary>
    /// calculate the shortest path for aggregated cost (weight + lambda * delay)
    /// </summary>
    /// <param name="lambda">factor in aggregated cost (weight + lambda * delay)</param>
    /// <returns>(weight, delay) pair of smallest cost path</returns>
    protected (long, long) smallest_cost(Lambda lambda)
    {
        return smallest_cost(lambda, new PathCostWorkSpace(graph.max_width));
    }

    /// <summary>
    /// calculate the shortest path for cost (weight)
    /// </summary>
    /// <param name="workspace">workspace initialized outside this function to at least graph.max_width size</param>
    /// <returns>cost (weight) of shortest path</returns>
    protected long shortest_weight(PathWorkSpace<long> workspace)
    {
        // keep two distance arrays (shortest distance for cost (weight))
        long[] weight_top = workspace.array_top;        // shortest path distance to nodes in layer l 
        long[] weight_bottom = workspace.array_bottom;  // shortest path distance to nodes in layer l + 1
        weight_top[0] = 0;                             // initialize shortest path distance of source node to 0

        for (int l = 1, n, e; l < graph.number_of_layers; ++l)
        {
            Layer layer_bottom = graph.layers[l];

            // iterate over each edge from layer l to layer l + 1
            for (n = 0; n < layer_bottom.number_of_nodes; ++n)
            {
                Node node_bottom = layer_bottom.nodes[n];
                for (e = 0; e < node_bottom.number_of_edges_in; ++e)
                {
                    Edge edge = node_bottom.edges_in[e];
                    Node node_top = edge.node_in(graph);

                    // calculate the shortest path for cost (weight)
                    long new_weight =  weight_top[node_top.index_in_layer] + weight[node_top.index_in_graph][edge.index_in_node_in];
                    if (e == 0 || new_weight < weight_bottom[n])
                    {
                        // shorter path for cost (weight) found
                        weight_bottom[n] = new_weight;

                        // make this edge part of the shortest path
                        node_bottom.edges_in[e] = node_bottom.edges_in[0];
                        node_bottom.edges_in[0] = edge;
                    }
                }
            }
#if TEST
            if (verbose)
            {
                Console.Write($"Weight distances layer {l}:");
                for (n = 0; n < layer_bottom.number_of_nodes; ++n) Console.Write($" {weight_bottom[n]}");
                Console.Write(Environment.NewLine);
            }
#endif
            // make top bottom for next iteration
            (weight_bottom, weight_top) = (weight_top, weight_bottom);
        }
#if TEST
        if (check && path_weight_from_first_edge() != weight_top[graph.terminal.index_in_layer]) { PrintFailedCheck($"Path reconstruction {path_weight_from_first_edge()} gives a different path {weight_top[graph.terminal.index_in_layer]} after shortest weight calculation"); }
#endif
        // after the last swap, dist_top contains the shortest distances to the terminal for cost (weight)
        return weight_top[graph.terminal.index_in_layer];
    }
    /// <summary>
    /// calculate the shortest path for cost (weight)
    /// </summary>
    /// <returns>cost (weight) of shortest path</returns>
    protected long shortest_weight()
    {
        return shortest_weight(new PathWorkSpace<long>(graph.max_width));
    }

    /// <summary>
    /// calculate the path with least delay
    /// i.e. the shortest path for cost (delay)
    /// </summary>
    /// <param name="workspace">workspace initialized outside this function to at least graph.max_width size</param>
    /// <returns>the delay of the least delay path</returns>
    protected long least_delay(PathWorkSpace<long> workspace)
    {
        // keep two distance arrays (least delay)
        long[] delay_top = workspace.array_top;        // least delay distance to nodes in layer l + 1 
        long[] delay_bottom = workspace.array_bottom;  // least delay distance to nodes in layer l
        delay_top[0] = 0;                             // initialize least delay distance of source node to 0            

        for (int l = 1, n, e; l < graph.number_of_layers; ++l)
        {
            Layer layer_bottom = graph.layers[l];

            // iterate over each edge from layer l to layer l + 1
            for (n = 0; n < layer_bottom.number_of_nodes; ++n)
            {
                Node node_bottom = layer_bottom.nodes[n];
                for (e = 0; e < node_bottom.number_of_edges_in; ++e)
                {
                    Edge edge = node_bottom.edges_in[e];
                    Node node_top = edge.node_in(graph);

                    // calculate the least delay path
                    long new_delay = delay_top[node_top.index_in_layer] + delay[node_top.index_in_graph][edge.index_in_node_in];
                    if (e == 0 || new_delay < delay_bottom[n])
                    {
                        // shorter delay path found
                        delay_bottom[n] = new_delay;

                        // make this edge part of the shortest path
                        node_bottom.edges_in[e] = node_bottom.edges_in[0];
                        node_bottom.edges_in[0] = edge;
                    }
                }
            }
#if TEST
            if (verbose)
            {
                Console.Write($"Delay distances layer {l}:");
                for (n = 0; n < layer_bottom.number_of_nodes; ++n) Console.Write($" {delay_bottom[n]}");
                Console.Write(Environment.NewLine);
            }
#endif
            // make top bottom for next iteration
            (delay_bottom, delay_top) = (delay_top, delay_bottom);
        }
#if TEST
        if (check && path_delay_from_first_edge() != delay_top[graph.terminal.index_in_layer]) { PrintFailedCheck($"Path reconstruction {path_delay_from_first_edge()} gives a different path {delay_top[graph.terminal.index_in_layer]} after least delay calculation"); }
#endif
        // least delay of terminal node
        return delay_top[graph.terminal.index_in_layer];
    }

    /// <summary>
    /// calculate the path with least delay
    /// i.e. the shortest path for cost (delay)
    /// </summary>
    /// <returns>the delay of the least delay path</returns>
    protected long least_delay()
    {
        return least_delay(new PathWorkSpace<long>(graph.max_width));
    }
    
    /// <summary>
    /// calculate the equality graph,
    /// i.e. the set of edges whose slack (weight + (dual_node_out - dual_node_in)) is zero
    /// the duals are calculated as the shortest path for aggregated cost (weight + lambda * delay) to each node
    /// therefore the slack is zero if the edge is part of a shortest distance to any node
    /// </summary>
    /// <param name="lambda">factor in aggregated cost (weight + lambda * delay)</param>
    /// <param name="equality_graph">for each node, number of edges in the equality graph
    /// the first equality_graph[i] edges of node i are part of the equality graph</param>
    /// <param name="workspace">workspace initialized outside this function to at least graph.max_width size</param>
    /// <returns>(weight, delay) pair of a path with shortest cost</returns>
    protected (long, long) equality_graph(Lambda lambda, int[] equality_graph, PathCostWorkSpace workspace)
    {
        // keep four distance arrays (shortest distance for aggregated cost (weight + lambda * delay))
        long[] delay_top = workspace.delay_top;          // shortest path distance (delay) to nodes in layer l 
        long[] delay_bottom = workspace.delay_bottom;    // shortest path distance (delay) to nodes in layer l + 1
        long[] weight_top = workspace.weight_top;        // shortest path distance (weight) to nodes in layer l 
        long[] weight_bottom = workspace.weight_bottom;  // shortest path distance (weight) to nodes in layer l + 1
        
        // initialize shortest path distances of source node to 0
        delay_top[graph.source.index_in_layer] = 0;
        weight_top[graph.source.index_in_layer] = 0;
        equality_graph[graph.source.index_in_graph] = 0;     // source node does not have edges_in in equality graph

        for (int l = 1, n, e; l < graph.number_of_layers; ++l)
        {
            Layer layer_bottom = graph.layers[l];

            // iterate over each edge from layer l to layer l + 1
            for (n = 0; n < layer_bottom.number_of_nodes; ++n)
            {
                Node node_bottom = layer_bottom.nodes[n];

                // initialize: zero edges to node_bottom are part of equality graph
                equality_graph[node_bottom.index_in_graph] = 0;

                for (e = 0; e < node_bottom.number_of_edges_in; ++e)
                {
                    Edge edge = node_bottom.edges_in[e];
                    Node node_top = edge.node_in(graph);

                    // calculate the shortest path for cost (weight + lambda * delay)
                    long new_weight = weight_top[node_top.index_in_layer] + weight[node_top.index_in_graph][edge.index_in_node_in];
                    long new_delay = delay_top[node_top.index_in_layer] + delay[node_top.index_in_graph][edge.index_in_node_in];
                    if (e == 0 || (BigInteger)lambda.denominator * new_weight + (BigInteger)lambda.numerator * new_delay 
                                  < (BigInteger)lambda.denominator * weight_bottom[n] + (BigInteger)lambda.numerator * delay_bottom[n])
                    {
                        // shorter path for cost (weight + lambda * delay) found
                        delay_bottom[node_bottom.index_in_layer] = new_delay;
                        weight_bottom[node_bottom.index_in_layer] = new_weight;

                        // empty the equality graph and add this edge as the first edge of the equality graph
                        equality_graph[node_bottom.index_in_graph] = 0;
                        node_bottom.edges_in[e] = node_bottom.edges_in[equality_graph[node_bottom.index_in_graph]];
                        node_bottom.edges_in[equality_graph[node_bottom.index_in_graph]++] = edge;
                    }
                    else if ((BigInteger)lambda.denominator * new_weight + (BigInteger)lambda.numerator * new_delay 
                             == (BigInteger)lambda.denominator * weight_bottom[n] + (BigInteger)lambda.numerator * delay_bottom[n])
                    {
                        // add this edge to the equality graph                            
                        node_bottom.edges_in[e] = node_bottom.edges_in[equality_graph[node_bottom.index_in_graph]];
                        node_bottom.edges_in[equality_graph[node_bottom.index_in_graph]++] = edge;
                    }
                }
            }
#if TEST
            if (verbose)
            {
                Console.Write($"Aggregated cost distances layer {l}:");
                for (n = 0; n < layer_bottom.number_of_nodes; ++n) Console.Write($" {weight_bottom[n] + lambda.as_double * delay_bottom[n]}");
                Console.Write(Environment.NewLine);
            }
#endif
            // make top bottom for next iteration
            (weight_bottom, weight_top) = (weight_top, weight_bottom);
            (delay_bottom, delay_top) = (delay_top, delay_bottom);
        }
#if TEST
        if (check)
        {
            if (path_weight_from_first_edge() != weight_top[graph.terminal.index_in_layer]) { PrintFailedCheck($"Path weight reconstruction {path_weight_from_first_edge()} gives a different path {weight_top[graph.terminal.index_in_layer]} after equality graph calculation"); }
            if (path_delay_from_first_edge() != delay_top[graph.terminal.index_in_layer]) { PrintFailedCheck($"Path delay reconstruction {path_delay_from_first_edge()} gives a different path {delay_top[graph.terminal.index_in_layer]} after equality graph calculation"); }
        }
#endif
        return (weight_top[graph.terminal.index_in_layer], delay_top[graph.terminal.index_in_layer]);
    }

    /// <summary>
    /// calculate the equality graph,
    /// i.e. the set of edges whose slack (weight + (dual_node_out - dual_node_in)) is zero
    /// the duals are calculated as the shortest path for aggregated cost (weight + lambda * delay) to each node
    /// therefore the slack is zero if the edge is part of a shortest distance to any node
    /// </summary>
    /// <param name="lambda">factor in aggregated cost (weight + lambda * delay)</param>
    /// <param name="equality_graph">for each node, number of edges in the equality graph
    /// the first equality_graph[i] edges of node i are part of the equality graph</param>
    /// <returns>(weight, delay) pair of a path with shortest cost</returns>
    protected (long, long) equality_graph(Lambda lambda, int[] equality_graph)
    {
        return this.equality_graph(lambda, equality_graph, new PathCostWorkSpace(graph.max_width));
    }

    /// <summary>
    /// calculate the equality graph,
    /// i.e. the set of edges whose slack (weight + (dual_node_out - dual_node_in)) is zero
    /// the duals are calculated as the shortest path for cost (weight) to each node
    /// therefore the slack is zero if the edge is part of a shortest distance to any node
    /// </summary>
    /// <param name="equality_graph">for each node, number of edges in the equality graph
    /// the first equality_graph[i] edges of node i are part of the equality graph</param>
    /// <param name="workspace">workspace initialized outside this function to at least graph.max_width size</param>
    /// <returns>cost of least weight path</returns>
    protected long equality_weight_graph(int[] equality_graph, PathWorkSpace<long> workspace)
    {
        // keep two distance arrays (shortest distance for cost (weight))
        long[] weight_top = workspace.array_top;        // shortest path distance to nodes in layer l + 1 
        long[] weight_bottom = workspace.array_bottom;  // shortest path distance to nodes in layer l
        weight_top[0] = 0;                             // initialize shortest path distance of source node to 0                        
        equality_graph[graph.source.index_in_graph] = 0;     // source node does not have edges_in in equality graph

        for (int l = 1, n, e; l < graph.number_of_layers; ++l)
        {
            Layer layer_bottom = graph.layers[l];

            // iterate over each edge from layer l to layer l + 1
            for (n = 0; n < layer_bottom.number_of_nodes; ++n)
            {
                Node node_bottom = layer_bottom.nodes[n];

                // initialize: zero edges to node_bottom are part of equality graph
                equality_graph[node_bottom.index_in_graph] = 0;

                for (e = 0; e < node_bottom.number_of_edges_in; ++e)
                {
                    Edge edge = node_bottom.edges_in[e];
                    Node node_top = edge.node_in(graph);

                    // calculate the shortest path for cost (weight)
                    long new_weight = weight_top[node_top.index_in_layer] + weight[node_top.index_in_graph][edge.index_in_node_in];
                    if (e == 0 || new_weight < weight_bottom[node_bottom.index_in_layer])
                    {
                        // shorter path for cost (weight) found
                        weight_bottom[node_bottom.index_in_layer] = new_weight;

                        // empty the equality graph and add this edge as the first edge of the equality graph
                        equality_graph[node_bottom.index_in_graph] = 0;
                        node_bottom.edges_in[e] = node_bottom.edges_in[equality_graph[node_bottom.index_in_graph]];
                        node_bottom.edges_in[equality_graph[node_bottom.index_in_graph]++] = edge;
                    }
                    else if (new_weight == weight_bottom[node_bottom.index_in_layer])
                    {
                        // add this edge to the equality graph                            
                        node_bottom.edges_in[e] = node_bottom.edges_in[equality_graph[node_bottom.index_in_graph]];
                        node_bottom.edges_in[equality_graph[node_bottom.index_in_graph]++] = edge;
                    }
                }
            }
#if TEST
            if (verbose)
            {
                Console.Write($"Weight cost distances layer {l}:");
                for (n = 0; n < layer_bottom.number_of_nodes; ++n) Console.Write($" {weight_bottom[n]}");
                Console.Write(Environment.NewLine);
            }
#endif
            // make top bottom for next iteration
            (weight_bottom, weight_top) = (weight_top, weight_bottom);
        }
#if TEST
        if (check && path_weight_from_first_edge() != weight_top[graph.terminal.index_in_layer]) { PrintFailedCheck($"Path reconstruction {path_weight_from_first_edge()} gives a different path {weight_top[graph.terminal.index_in_layer]} after equality weight graph calculation"); }
#endif
        // after the last swap, weight_top contains the shortest distances to the terminal for cost (weight)
        return weight_top[graph.terminal.index_in_layer];
    }
    
    /// <summary>
    /// calculate the equality graph,
    /// i.e. the set of edges whose slack (weight + (dual_node_out - dual_node_in)) is zero
    /// the duals are calculated as the shortest path for cost (weight) to each node
    /// therefore the slack is zero if the edge is part of a shortest distance to any node
    /// </summary>
    /// <param name="equality_graph">for each node, number of edges in the equality graph
    /// the first equality_graph[i] edges of node i are part of the equality graph</param>
    /// <returns>cost of least weight path</returns>
    protected long equality_weight_graph(int[] equality_graph)
    {
        return equality_weight_graph(equality_graph, new PathWorkSpace<long>(graph.max_width));
    }

    /// <summary>
    /// calculate the equality graph,
    /// i.e. the set of edges whose slack (delay + (dual_node_out - dual_node_in)) is zero
    /// the duals are calculated as the shortest path for delay cost (delay) to each node
    /// therefore the slack is zero if the edge is part of a shortest distance to any node
    /// </summary>
    /// <param name="equality_graph">for each node, number of edges in the equality graph
    /// the first equality_graph[i] edges of node i are part of the equality graph</param>
    /// <param name="workspace">workspace initialized outside this function to at least graph.max_width size</param>
    /// <returns>aggregated cost of least delay path</returns>
    protected long equality_delay_graph(int[] equality_graph, PathWorkSpace<long> workspace)
    {
        // keep two distance arrays (shortest distance for cost (delay))
        long[] delay_top = workspace.array_top;        // shortest path distance to nodes in layer l + 1 
        long[] delay_bottom = workspace.array_bottom;  // shortest path distance to nodes in layer l
        
        delay_top[0] = 0;                                    // initialize shortest path distance of source node to 0                        
        equality_graph[graph.source.index_in_graph] = 0;     // source node does not have edges_in in equality graph

        for (int l = 1, n, e; l < graph.number_of_layers; ++l)
        {
            Layer layer_bottom = graph.layers[l];

            // iterate over each edge from layer l to layer l + 1
            for (n = 0; n < layer_bottom.number_of_nodes; ++n)
            {
                Node node_bottom = layer_bottom.nodes[n];

                // initialize: zero edges to node_bottom are part of equality graph
                equality_graph[node_bottom.index_in_graph] = 0;

                for (e = 0; e < node_bottom.number_of_edges_in; ++e)
                {
                    Edge edge = node_bottom.edges_in[e];
                    Node node_top = edge.node_in(graph);

                    // calculate the shortest path for cost (weight + lambda * delay)
                    long new_delay = delay_top[node_top.index_in_layer] + delay[node_top.index_in_graph][edge.index_in_node_in];
                    if (e == 0 || new_delay < delay_bottom[node_bottom.index_in_layer])
                    {
                        // shorter path for cost (delay) found
                        delay_bottom[node_bottom.index_in_layer] = new_delay;

                        // empty the equality graph and add this edge as the first edge of the equality graph
                        equality_graph[node_bottom.index_in_graph] = 0;
                        node_bottom.edges_in[e] = node_bottom.edges_in[equality_graph[node_bottom.index_in_graph]];
                        node_bottom.edges_in[equality_graph[node_bottom.index_in_graph]++] = edge;
                    }
                    else if (new_delay == delay_bottom[node_bottom.index_in_layer])
                    {
                        // add this edge to the equality graph                            
                        node_bottom.edges_in[e] = node_bottom.edges_in[equality_graph[node_bottom.index_in_graph]];
                        node_bottom.edges_in[equality_graph[node_bottom.index_in_graph]++] = edge;
                    }
                }
            }
#if TEST
            if (verbose)
            {
                Console.Write($"Delay cost distances layer {l}:");
                for (n = 0; n < layer_bottom.number_of_nodes; ++n) Console.Write($" {delay_bottom[n]}");
                Console.Write(Environment.NewLine);
            }
#endif
            // make top bottom for next iteration
            (delay_bottom, delay_top) = (delay_top, delay_bottom);
        }
#if TEST
        if (check && path_delay_from_first_edge() != delay_top[graph.terminal.index_in_layer]) { PrintFailedCheck($"Path reconstruction {path_delay_from_first_edge()} gives a different path {delay_top[graph.terminal.index_in_layer]} after equality delay graph calculation"); }
#endif
        return delay_top[graph.terminal.index_in_layer];
    }
    
    /// <summary>
    /// calculate the equality graph,
    /// i.e. the set of edges whose slack (delay + (dual_node_out - dual_node_in)) is zero
    /// the duals are calculated as the shortest path for delay cost (delay) to each node
    /// therefore the slack is zero if the edge is part of a shortest delay distance to any node
    /// </summary>
    /// <param name="equality_graph">for each node, number of edges in the equality graph
    /// the first equality_graph[i] edges of node i are part of the equality graph</param>
    /// <returns>aggregated cost of least delay path</returns>
    protected long equality_delay_graph(int[] equality_graph)
    {
        return equality_delay_graph(equality_graph, new PathWorkSpace<long>(graph.max_width));
    }

    /// <summary>
    /// calculate the path with shortest weight
    /// i.e. the shortest path for cost (weight)
    /// on the subset of edges part of the equality graph
    /// </summary>
    /// <param name="equality_graph">encodes the subset of edges to use: the equality_graph[i] first edges of node i are used</param>
    /// <param name="workspace">workspace initialized outside this function to at least graph.max_width size</param>
    /// <returns>the weight of the shortest weight path</returns>
    protected long shortest_weight_on_equality_graph(int[] equality_graph, PathWorkSpace<long> workspace)
    {
        // keep two distance arrays (shortest distance for cost (weight))
        long[] weight_top = workspace.array_top;        // shortest path distance to nodes in layer l + 1 
        long[] weight_bottom = workspace.array_bottom;  // shortest path distance to nodes in layer l
        weight_top[0] = 0;                             // initialize shortest path distance of source node to 0                        

        for (int l = 1, n, e; l < graph.number_of_layers; ++l)
        {
            Layer layer_bottom = graph.layers[l];

            // iterate over each edge from layer l to layer l + 1
            for (n = 0; n < layer_bottom.number_of_nodes; ++n)
            {
                Node node_bottom = layer_bottom.nodes[n];
                for (e = 0; e < equality_graph[node_bottom.index_in_graph]; ++e)
                {
                    Edge edge = node_bottom.edges_in[e];
                    Node node_top = edge.node_in(graph);

                    // calculate the shortest weight path
                    long new_weight = weight_top[node_top.index_in_layer] + weight[node_top.index_in_graph][edge.index_in_node_in];
                    if (e == 0 || new_weight < weight_bottom[n])
                    {
                        // shorter path for cost (weight) found
                        weight_bottom[n] = new_weight;

                        // make this edge part of the shortest path
                        node_bottom.edges_in[e] = node_bottom.edges_in[0];
                        node_bottom.edges_in[0] = edge;
                    }
                }
            }
#if TEST
            if (verbose)
            {
                Console.Write($"Weight distances layer {l}:");
                for (n = 0; n < layer_bottom.number_of_nodes; ++n) Console.Write($" {weight_bottom[n]}");
                Console.Write(Environment.NewLine);
            }
#endif
            // make top bottom for next iteration
            (weight_bottom, weight_top) = (weight_top, weight_bottom);
        }
#if TEST
        if (check && path_weight_from_first_edge() != weight_top[graph.terminal.index_in_layer]) { PrintFailedCheck($"Path reconstruction {path_weight_from_first_edge()} gives a different path {weight_top[graph.terminal.index_in_layer]} after shortest weight calculation"); }
#endif
        return weight_top[graph.terminal.index_in_layer];
    }
    
    /// <summary>
    /// calculate the path with shortest weight
    /// i.e. the shortest path for cost (weight)
    /// on the subset of edges part of the equality graph
    /// </summary>
    /// <param name="equality_graph">encodes the subset of edges to use: the equality_graph[i] first edges of node i are used</param>
    /// <returns>the weight of the shortest weight path</returns>
    protected long shortest_weight_on_equality_graph(int[] equality_graph)
    {
        return shortest_weight_on_equality_graph(equality_graph, new PathWorkSpace<long>(graph.max_width));
    }

    /// <summary>
    /// calculate the path with least delay
    /// i.e. the shortest path for cost (delay)
    /// on the subset of edges part of the equality graph
    /// </summary>
    /// <param name="equality_graph">encodes the subset of edges to use: the equality_graph[i] first edges of node i are used</param>
    /// <param name="workspace">workspace initialized outside this function to at least graph.max_width size</param>
    /// <returns>the delay of the least delay path</returns>
    protected long least_delay_on_equality_graph(int[] equality_graph, PathWorkSpace<long> workspace)
    {
        // keep two distance arrays (least delay)
        long[] delay_top = workspace.array_top;        // least delay distance to nodes in layer l + 1 
        long[] delay_bottom = workspace.array_bottom;  // least delay distance to nodes in layer l
        delay_top[0] = 0;                             // initialize least delay distance of source node to 0            

        for (int l = 1, n, e; l < graph.number_of_layers; ++l)
        {
            Layer layer_bottom = graph.layers[l];

            // iterate over each edge from layer l to layer l + 1
            for (n = 0; n < layer_bottom.number_of_nodes; ++n)
            {
                Node node_bottom = layer_bottom.nodes[n];
                for (e = 0; e < equality_graph[node_bottom.index_in_graph]; ++e)
                {
                    Edge edge = node_bottom.edges_in[e];
                    Node node_top = edge.node_in(graph);

                    // calculate the least delay path
                    long new_delay = delay_top[node_top.index_in_layer] + delay[node_top.index_in_graph][edge.index_in_node_in];
                    if (e == 0 || new_delay < delay_bottom[n])
                    {
                        // shorter delay path found
                        delay_bottom[n] = new_delay;

                        // make this edge part of the shortest path
                        node_bottom.edges_in[e] = node_bottom.edges_in[0];
                        node_bottom.edges_in[0] = edge;
                    }
                }
            }
#if TEST
            if (verbose)
            {
                Console.Write($"Delay distances layer {l}:");
                for (n = 0; n < layer_bottom.number_of_nodes; ++n) Console.Write($" {delay_bottom[n]}");
                Console.Write(Environment.NewLine);
            }
#endif
            // make top bottom for next iteration
            (delay_bottom, delay_top) = (delay_top, delay_bottom);
        }
#if TEST
        if (check && path_delay_from_first_edge() != delay_top[graph.terminal.index_in_layer]) { PrintFailedCheck($"Path reconstruction {path_delay_from_first_edge()} gives a different path {delay_top[graph.terminal.index_in_layer]} after least delay calculation"); }
#endif
        // least delay of terminal node
        return delay_top[graph.terminal.index_in_layer];
    }
    
    /// <summary>
    /// calculate the path with least delay
    /// i.e. the shortest path for cost (delay)
    /// on the subset of edges part of the equality graph
    /// </summary>
    /// <param name="equality_graph">encodes the subset of edges to use: the equality_graph[i] first edges of node i are used</param>
    /// <returns>the delay of the least delay path</returns>
    protected long least_delay_on_equality_graph(int[] equality_graph)
    {
        return least_delay_on_equality_graph(equality_graph, new PathWorkSpace<long>(graph.max_width));
    }
    
    /// <summary>
    /// returns the weight of the last calculated path
    /// presuming the path is encoded in the incoming edges 
    /// (first incoming edge of each node is edge on path to that node) 
    /// </summary>
    /// <returns>weight of path</returns>
    protected long path_weight_from_first_edge()
    {
        // initialize the path weight
        long path_weight = 0;

        // get the terminal node
        Node node = graph.terminal;

        for (int l = graph.number_of_layers - 2; l >= 0; l--)
        {
            // backtrack the path by each time taking the first edge of the node
            Edge edge = node.edges_in[0];
            node = edge.node_in(graph);
            path_weight += weight[node.index_in_graph][edge.index_in_node_in];
        }

        return path_weight;
    }

    /// <summary>
    /// returns the delay of the last calculated path
    /// presuming the path is encoded in the incoming edges 
    /// (first incoming edge of each node is edge on path to that node) 
    /// </summary>
    /// <returns>delay of path</returns>
    protected long path_delay_from_first_edge()
    {
        // initialize the path delay
        long path_delay = 0;

        // get the terminal node
        Node node = graph.terminal;

        for (int l = graph.number_of_layers - 2; l >= 0; l--)
        {
            // backtrack the path by each time taking the first edge of the node
            Edge edge = node.edges_in[0];
            node = edge.node_in(graph);
            path_delay += delay[node.index_in_graph][edge.index_in_node_in];
        }
        return path_delay;
    }

    /// <summary>
    /// returns the path of the last calculated path
    /// presuming the path is encoded in the incoming edges 
    /// (first incoming edge of each node is edge on path to that node) 
    /// </summary>
    /// <param name="path">Edges representing the path</param>
    protected void path_from_first_edge(Edge[] path)
    {
        // get the terminal node
        Node node = graph.terminal;

        for (int l = graph.number_of_layers - 1; l > 0; l--)
        {
            // backtrack the path by each time taking the first edge of the node
            Edge edge = node.edges_in[0];
            node = edge.node_in(graph);
            path[l] = edge;
        }
    }
    protected Edge[] get_path_from_first_edge()
    {
        Edge[] path = new Edge[graph.number_of_layers];
        path_from_first_edge(path);
        return path;
    }

    #endregion

    #region print
#if PRINT_PROGRESS
    protected override void PrintStart()
    {
#if TEST
        if (verbose) return;
#endif
        Console.WriteLine("     | upper bound   | lower bound   | lambda        | weight        | delay         ");
        Console.WriteLine("---------------------------------------------------------------------------------------------------------------------");
    }

    protected void PrintIteration(double? lambda, long? path_weight, long? path_delay, Feasibility feasibility)
    {
#if TEST
        if (verbose)
        {
            Console.WriteLine($"iteration {_iteration}: yields {(feasibility == Feasibility.feasible ? "feasible" : "infeasible")} path for lambda {lambda?.ToString() ?? "-"} with weight {path_weight?.ToString() ?? "-"}, delay {path_delay?.ToString() ?? "-"}");
            return;
        }
#endif
        string upper_bound = feasibility == Feasibility.feasible && path_weight != null ? $"{path_weight}" : "-";
        string lower_bound = lambda != null && path_weight != null && path_delay != null ? $"{path_weight + lambda * (path_delay - max_delay)}" :
                             "-";
        lower_bound = lower_bound.Length > 14 ? lower_bound.Substring(0, 14) : lower_bound.PadRight(14, ' ');
        string lambda_ = lambda != null ? $"{lambda}" : "-";
        lambda_ = lambda_.Length > 14 ? (lambda_.IndexOf('E') >= 0 ? lambda_.Substring(0, 14 - lambda_.Length + lambda_.IndexOf('E')) + lambda_.Substring(lambda_.IndexOf('E')) : lambda_.Substring(0, 14)) : lambda_.PadRight(14, ' ');
        string path_weight_ = path_weight != null ? $"{path_weight}" : "-";
        string path_delay_ = path_delay != null ? $"{path_delay} <= {max_delay}" : "-";
        Console.WriteLine($"{_iteration.ToString().PadRight(5, ' ')}| {upper_bound.PadRight(14, ' ')}| {lower_bound}| {lambda_}| {path_weight_.PadRight(14, ' ')}| {path_delay_.PadRight(14, ' ')}");
    }
#endif
    #endregion
}

#region helper structs

/// <summary>
/// Predecessor: back pointers to reconstruct the path
/// </summary>
public struct Predecessor
{
    /// <summary>
    /// The edge along which the predecessor reached an edge.node_out
    /// contains the index of the edge in node_out.edges_in[this.index_of_edge]
    /// </summary>
    public int index_of_edge;

    /// <summary>
    /// a pointer to which path of edge.node_in is this path's predecessor
    /// </summary>
    public int k_pred;
}

/// <summary>
/// A label holding a partial path from source
/// </summary>
public struct Label<T>
{
    /// <summary>
    /// predecessor (back pointer) of partial path
    /// </summary>
    public Predecessor pred;

    /// <summary>
    /// The distance in some metric of the partial path
    /// </summary>
    public T dist;
}

/// <summary>
/// Distance struct for Restricted shortest path:
/// keep track of the weight and delay
/// </summary>
public struct Distances
{
    public long weight;
    public long delay;
#if PRINT_PROGRESS || TEST
    public double cost(Lambda lambda) => weight + lambda.as_double * delay;
#endif
}

/// <summary>
/// Use this comparer to control the precision with which doubles are compared
/// </summary>
public readonly struct DoubleComparer : IComparer<double>
{
    private const double PRECISION = 1e-7;

    public int Compare(double x, double y)
    {
        double diff = x - y;
        if (diff < -PRECISION) return -1;
        if (diff > PRECISION) return 1;
        return 0;
    }
}

#endregion