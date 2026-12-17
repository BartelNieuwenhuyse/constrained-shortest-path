using InputGenerator.DCSP;
using OutputWriter;
using OutputWriter.DCSP;
using DelayConstrainedShortestPath;
using Ref = DelayConstrainedShortestPath.RefAlgorithms;
using Runner;

namespace CSP.DCSP_lDAGs.Dual;

public class BenchmarkParameters : RunParameters 
{
    public string[] Solvers { get; set; } = [
#if TEST
        "larac", "larac_tie"
#endif
    ];
    public GeneratorParameters Generator  { get; set; } = new GeneratorParameters();
    public int MaxRuns { get; set; } = int.MaxValue;
    public TimerParameters TimedRunner { get; set; } =  new TimerParameters();
}

internal class Benchmark : IBenchmarkRunner<BenchmarkParameters>
{
    private const string InstancesFile = "Instances.csv"; 
    private const string RunFile = "DCSP-lDAGs-Dual.csv";

    /// <summary>
    /// Runs the benchmark for the Delay Constrained Shortest Path (DCSP) on layered acyclic digraph (lDAG) (DCSPonlDAGs) problem.
    /// The program generates random lDAGs and measures the performance of various DCSP algorithms
    /// </summary>
    /// <param name="parameters">The run parameters.</param>
    /// <param name="measure">Whether to measure the performance of the algorithms.</param>
    /// <param name="writeOutput">Whether to write the output to a CSV file.</param>
#if TEST
    /// <param name="verbose">Whether to enable verbose output.</param>
    /// <param name="check">Whether to perform checks.</param>
#endif
    public void Run(BenchmarkParameters parameters, bool writeOutput = false, bool measure = false
#if TEST
        , bool verbose = false, bool check = true
#endif
        )
    {
        var generator = new Generator(parameters.Seed
#if TEST
        , check
#endif
        );
        CsvWriter<InstanceData> instance_csv_writer = new CsvWriter<InstanceData>(Path.Join(parameters.OutputPath, InstancesFile));
        CsvWriter<RunData> run_csv_writer = new CsvWriter<RunData>(Path.Join(parameters.OutputPath, RunFile));
        
        TimedRunner runner = new TimedRunner(parameters.TimedRunner);
        BaseSolver? base_solver = null;
        
        void PrintFailedCheck(string message)
        {
            base_solver?.PrintInput();
            Console.WriteLine(message);
            Console.ReadLine();
        }
        bool IsEqual(double a, double b)
        {
            return new DoubleComparer().Compare(a, b) == 0;
        }
        bool IsSmaller(double a, double b)
        {
            return new DoubleComparer().Compare(a, b) < 0;
        }

        int graph_id = 0;
        while (graph_id++ < parameters.MaxRuns)
        {
            try
            {
                // Generate a random layered DAG
                (InputData instance, GeneratorData generator_data) = generator.GenerateInstance(parameters.Generator);
                
                Console.WriteLine($"Running graph with {instance.number_of_layers} layers and max width {instance.max_width}: {instance.number_of_nodes} nodes");

                if (writeOutput)
                {
                    // write the problem instance to csv output
                    instance_csv_writer.WriteRecord(new InstanceData()
                    {
                        graph_id = graph_id,
                        // graph topology
                        nodes = instance.number_of_nodes,
                        edges = instance.number_of_edges,
                        width = instance.max_width,
                        height = instance.number_of_layers,
                        // problem difficulty: weight - delay
                        weight_delay_correlation = generator_data.weight_delay_correlation,
                        pow_edge_delay = generator_data.pow_edge_delay,
                        pow_edge_weight = generator_data.pow_edge_weight,
                        delay_constraint_limit = instance.max_delay,
                        least_delay = instance.least_delay,
                        delay_along_least_weight_path = instance.delay_along_shortest_weight,
                        // solution quality: optimality and duality gap
                        unconstrained_least_weight = instance.shortest_weight
                    });
                }

                // solve the dual problem
                int? f = null;
                double? lower_bound = null;
                foreach (string solver in parameters.Solvers)
                {
                    Console.WriteLine($"Delay constrained least cost dual using {solver}");

                    // run timed measurements of each configured solver
                    TimedMeasurement measurement;
                    Solution? solution;
                    switch (solver)
                    {
                        case "larac":
                        {
                                var task = new DCSPTimedTask<Ref.DualCuttingPlaneSolver>(
                                    () =>
                                    {
                                        var csp = new Ref.DualCuttingPlaneSolver(instance.CreateInput()
#if TEST
                                            , verbose: verbose, check: check
#endif
                                        );
                                        base_solver = csp;
                                        return csp;
                                    },
                                    (s, t) => s.run_larac(t)
                                );
                                measurement = runner.Run(task, measure);
                                solution = task.solution;
                                break;
                            }
                        case "larac_tie":
                            {
                                var task = new DCSPTimedTask<Ref.DualCuttingPlaneSolver>(
                                    () =>
                                    {
                                        var csp = new Ref.DualCuttingPlaneSolver(instance.CreateInput()
#if TEST
                                            , verbose: verbose, check: check
#endif
                                        );
                                        base_solver = csp;
                                        return csp;
                                    },
                                    (s, t) => s.run_larac_tie(t)
                                );
                                measurement = runner.Run(task, measure);
                                solution = task.solution;
                                break;
                            }
                        default:
                            throw new ArgumentException($"Unkown solver {solver}");
                    }
                    
                    Lambda lambda = solution?.dual?.lambda ?? new Lambda();
                    int incumbent = solution?.primal?.weight ?? 0;
                    double dual_opt = solution?.dual?.lower_bound(instance.max_delay) ?? 0.0;

                    Console.WriteLine($"Solved to lambda {lambda.as_double}, lower bound {dual_opt} and upper bound {incumbent} in {measurement.mean / 1000}"
#if INSTRUMENTATION
                                      + " using:"
                                      + ((solution?.counters.iterations ?? 0) != 0
                                          ? $" {solution?.counters.iterations} iterations"
                                          : "")
                                      + ((solution?.counters.number_of_paths ?? 0) != 0
                                          ? $" {solution?.counters.number_of_paths} paths"
                                          : "")
                                      + ((solution?.counters.number_of_labels ?? 0) != 0
                                          ? $" {solution?.counters.number_of_labels} labels"
                                          : "")
                                      + ((solution?.counters.number_of_ops ?? 0) != 0
                                          ? $" {solution?.counters.number_of_ops} ops"
                                          : "")
#endif
                    );

                    // validate that all solvers return the same solution
                    if (!f.HasValue && !measurement.is_cancelled)
                    {
                        f = (int?)solution?.feasibility ?? (int)Feasibility.undetermined;
                        lower_bound = solution?.dual?.lower_bound(instance.max_delay);
                    }
                    else if (!measurement.is_cancelled)
                    {
                        if (f != ((int?)solution?.feasibility ?? (int)Feasibility.undetermined))
                        {
                            PrintFailedCheck("One solver found solution while the other did not?!");
                        }

                        if (f == (int)Feasibility.feasible)
                        {
                            if (!lower_bound.HasValue || !IsEqual(lower_bound.Value, dual_opt)) { PrintFailedCheck($"Two solvers return different solution: {lower_bound} != {dual_opt}"); }
                            if (!lower_bound.HasValue || IsSmaller(incumbent, lower_bound.Value)) { PrintFailedCheck($"Upper bound {incumbent} smaller than lower bound {lower_bound}"); }
                        }
                    }
                    
                    if (writeOutput)
                    {
                        // record the run for this solver
                        run_csv_writer.WriteRecord(new RunData()
                            {
                                graph_id = graph_id
                                , solver = solver
                                // performance
                                , mean = measurement.mean
                                , standard_deviation = measurement.standard_deviation
                                , time = measurement.total
                                , runs = measurement.count
                                , timed_out = measurement.is_cancelled
                                // solution
                                , incumbent = incumbent
                                , lower_bound = dual_opt
#if INSTRUMENTATION
                                // counters
                                , iterations = solution?.counters.iterations
                                , number_of_labels = solution?.counters.number_of_labels
                                , number_of_paths = solution?.counters.number_of_paths
                                , number_of_ops = solution?.counters.number_of_ops
#endif
                            }
                        );
                    }
                }
            }
            catch (OverflowException ex)
            {
                Console.WriteLine($"Overflow exception caught: {ex}");
            }
        }
    }
    
    private class DCSPTimedTask<TSolver>(Func<TSolver> factory, Func<TSolver, CancellationToken, Solution> method) : ITimedTask
        where TSolver : BaseSolver
    {
        private TSolver? _solver;
        public BaseSolver? solver => _solver;
        public Solution? solution;

        public void Prepare()
        {
            _solver = factory();
        }

        public void Run(CancellationToken token)
        {
            solution = method(_solver!, token);
        }
    }
}