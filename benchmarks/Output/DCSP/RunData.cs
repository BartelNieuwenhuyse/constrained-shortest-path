using System.Numerics;

namespace OutputWriter.DCSP;

public class RunData : ICsvRecord
{
    // instance and solver identifiers
    public int graph_id { get; set; }
    public string solver { get; set; } = "";

    // performance
    public double mean { get; set; }
    public double? standard_deviation { get; set; }
    public long time { get; set; }
    public int runs { get; set; }
    public bool timed_out { get; set; }
    
    // solution
    public int? incumbent { get; set; }
    public double? lower_bound { get; set; }

#if INSTRUMENTATION
    // instrumentation: kept as strings so empty and missing values survive the round trip
    public BigInteger? iterations { get; set; }
    public BigInteger? number_of_labels { get; set; }
    public BigInteger? number_of_paths { get; set; }
    public BigInteger? number_of_ops { get; set; }
#endif

    public static string Header
    {
        get
        {
            // instance and solver identifiers
            string header = "graph id;solver";
            // performance
            header += ";mean;standard deviation;time;runs;timed out";
            // solution
            header += ";solution;lower bound";
#if INSTRUMENTATION
            // instrumentation: number of labels and number of operations
            header += ";iterations;number of labels;number of paths;number of ops";
#endif
            return header;
        }
    }

    public string ToCsvRow()
    {
        string row = $"{graph_id};{solver}"
                     // performance
                     + $";{mean};{standard_deviation?.ToString() ?? ""};{time};{runs};{(timed_out ? 1 : 0)}"
                     // solution
                     + $";{incumbent?.ToString() ?? ""};{lower_bound?.ToString() ?? ""}";
#if INSTRUMENTATION
        // instrumentation: number of labels and number of operations
        row += $";{iterations?.ToString() ?? ""};{number_of_labels?.ToString() ?? ""};{number_of_paths?.ToString() ?? ""};{number_of_ops?.ToString() ?? ""}";
#endif
        return row;
    }
}
