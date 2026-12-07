namespace InputGenerator.Graph;

public record struct GraphData
{
    public GraphData(int[][] edges, int[][] layers)
    {
        _edges = edges;
        _layers = layers;
    }
        
    private int[][] _edges;
    public int[][] edges { get => _edges; set { _edges = value; invalidate_cache(); } }
    
    private int[][] _layers;
    public int[][] layers { get => _layers; set { _layers = value; invalidate_cache(); } }
    
    /// <summary>
    /// Graph metrics
    /// </summary>
    public int number_of_layers => _layers.Length;
    public int number_of_nodes => _edges.Length;
    public int number_of_edges
    {
        get
        {
            if (_number_of_edges.HasValue) return _number_of_edges.Value;
            _number_of_edges = 0;
            for (int n = 0; n < number_of_nodes; ++n)
            {
                _number_of_edges += _edges[n].Length;
            }
            return _number_of_edges.Value;
        }
    }
    private int? _number_of_edges;

    public int max_width
    {
        get
        {
            if  (_max_width.HasValue) return _max_width.Value;
            _max_width = 0;
            for (int l = 0; l < number_of_layers; ++l)
            {
                if (_layers[l].Length > _max_width)
                    _max_width = _layers[l].Length;
            }
            return _max_width.Value;
        }
    }
    private int? _max_width;
    
    
    /// <summary>
    /// Invalidate the cached entries:
    /// Whenever the data changes, derived metrics should be recomputed
    /// </summary>
    private void invalidate_cache()
    {
        _max_width = null;
        _number_of_edges = null;
    }
}