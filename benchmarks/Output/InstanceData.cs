namespace OutputWriter;

public struct InstanceData : ICsvRecord
{
    // instance identifier
    public int graph_id { get; set; }

    // graph topology
    public int nodes { get; set; }
    public int edges { get; set; }
    public int width { get; set; }
    public int height { get; set; }

    // problem difficulty: weight - delay correlation, delay tightness
    public double weight_delay_correlation { get; set; }
    public double pow_edge_delay { get; set; }
    public double pow_edge_weight { get; set; }
    public double delay_constraint_limit { get; set; }
    public double least_delay { get; set; }
    public double delay_along_least_weight_path { get; set; }

    // solution quality: optimality and duality gap
    public int unconstrained_least_weight { get; set; }
    
    public static string Header =>
        // instance identifier
        "graph id"
        // graph topology
        + ";nodes;edges;width;height"
        // problem difficulty: weight - delay correlation, delay tightness
        + ";weight delay correlation;pow delay;pow weight;delay constraint limit;least delay;delay least weight path"
        // solution quality: optimality and duality gap
        + ";unconstrained least weight";

    public string ToCsvRow() =>
        $"{graph_id}"
        + $";{nodes};{edges};{width};{height}"
        + $";{weight_delay_correlation};{pow_edge_delay};{pow_edge_weight};{delay_constraint_limit};{least_delay};{delay_along_least_weight_path}"
        + $";{unconstrained_least_weight}";
}