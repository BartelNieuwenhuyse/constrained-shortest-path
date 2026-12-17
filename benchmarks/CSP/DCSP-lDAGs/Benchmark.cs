using InputGenerator.DCSP;
using OutputWriter;
using OutputWriter.DCSP;
using DelayConstrainedShortestPath;
using DelayConstrainedShortestPath.Algorithms;
using Ref = DelayConstrainedShortestPath.RefAlgorithms;
using Runner;

namespace CSP.DCSP_lDAGs;

public class BenchmarkParameters : RunParameters 
{
    public string[] Solvers { get; set; } = [
#if TEST
        "dfs_dual", "dfs_dom", "dfs_back_dom", "dfs_eq", "dfs_eq_weight"
#endif
    ];
    public string DualSolver { get; set; } = "larac_tie";

    public GeneratorParameters Generator { get; set; } = new GeneratorParameters();
    public int MaxRuns { get; set; } = int.MaxValue;
    public TimerParameters TimedRunner { get; set; } =  new TimerParameters();
}

internal class Benchmark : IBenchmarkRunner<BenchmarkParameters>
{
    private const string InstancesFile = "Instances.csv"; 
    private const string RunFile = "DCSP-lDAGs.csv";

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

                // solve the dual problem as input for solvers that use the optimal dual multiplier
                // and close the duality gap as phase two rather than working directly on weight
                Lambda lambda;
                int incumbent = int.MaxValue;
                {
                    string dual_solver = parameters.DualSolver;
                    Console.WriteLine($"Run {dual_solver} to determine optimal lambda for duality gap closing.");

                    // run timed measurements of each configured solver
                    TimedMeasurement measurement;
                    Solution? solution;
                    switch (dual_solver)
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
                        {
                            throw new ArgumentException($"Unknown dual solver {dual_solver}");
                        }
                    }
                    
                    lambda = solution?.dual?.lambda ?? new Lambda();
                    incumbent = solution?.primal?.weight ?? incumbent;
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

                    if (writeOutput)
                    {
                        // record the dual results for this instance
                        run_csv_writer.WriteRecord(new RunData()
                        {
                            graph_id = graph_id
                            , solver = dual_solver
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
                            // instrumentation: number of labels and number of operations
                            , iterations = solution?.counters.iterations
                            , number_of_labels = solution?.counters.number_of_labels
                            , number_of_paths = solution?.counters.number_of_paths
                            , number_of_ops = solution?.counters.number_of_ops
#endif
                        });
                    }
                }

                // solve the primal problem
                int? f = null;
                int? opt_weight = null;
                foreach (string solver in parameters.Solvers)
                {
                    Console.WriteLine($"Delay constrained least cost using {solver}");

                    // run timed measurements of each configured solver
                    TimedMeasurement measurement;
                    Solution? solution;
                    switch (solver)
                    {
                        case "dfs_dual":
                            {
                                var task = new DCSPTimedTask<Ref.LabelingDFSSolver>(
                                    () =>
                                    {
                                        var csp = new Ref.LabelingDFSSolver(instance.CreateInput()
#if TEST
                                            , verbose: verbose, check: check
#endif
                                        );
                                        base_solver = csp;
                                        return csp;
                                    },
                                    (s, t) => s.run_dfs_dual(lambda, incumbent, t)
                                );
                                measurement = runner.Run(task, measure);
                                solution = task.solution;
                                break;
                            }
                        case "dfs_dom":
                            {
                                var task = new DCSPTimedTask<Ref.LabelingDFSSolver>(
                                    () =>
                                    {
                                        var csp = new Ref.LabelingDFSSolver(instance.CreateInput()
#if TEST
                                            , verbose: verbose, check: check
#endif
                                        );
                                        base_solver = csp;
                                        return csp;
                                    },
                                    (s, t) => s.run_dfs_dominance(t)
                                );
                                measurement = runner.Run(task, measure);
                                solution = task.solution;
                                break;
                            }
                        case "dfs_back_dom":
                            {
                                var task = new DCSPTimedTask<LabelingDFSSolver>(
                                    () =>
                                    {
                                        var csp = new LabelingDFSSolver(instance.CreateInput()
#if TEST
                                            , verbose: verbose, check: check
#endif
                                        );
                                        base_solver = csp;
                                        return csp;
                                    },
                                    (s, t) => s.run_dfs_back_dominance(t)
                                );
                                measurement = runner.Run(task, measure);
                                solution = task.solution;
                                break;
                            }
                        case "dfs_eq":
                            {
                                var task = new DCSPTimedTask<LabelingDFSSolver>(
                                    () =>
                                    {
                                        var csp = new LabelingDFSSolver(instance.CreateInput()
#if TEST
                                            , verbose: verbose, check: check
#endif
                                        );
                                        base_solver = csp;
                                        return csp;
                                    },
                                    (s, t) => s.run_dfs_delay_completion_equivalence(t)
                                );
                                measurement = runner.Run(task, measure);
                                solution = task.solution;
                                break;
                            }
                        case "dfs_eq_weight":
                            {
                                var task = new DCSPTimedTask<LabelingDFSSolver>(
                                    () =>
                                    {
                                        var csp = new LabelingDFSSolver(instance.CreateInput()
#if TEST
                                            , verbose: verbose, check: check
#endif
                                        );
                                        base_solver = csp;
                                        return csp;
                                    },
                                    (s, t) => s.run_dfs_weight_completion_equivalence(t)
                                );
                                measurement = runner.Run(task, measure);
                                solution = task.solution;
                                break;
                            }
                        default:
                            {
                                throw new ArgumentException($"Unknown solver {solver}");
                            }
                    }
                            
                    Console.WriteLine($"{solver} found optimal path with weight {solution?.primal?.weight ?? 0} and delay no greater than {instance.max_delay} in {measurement.mean / 1000}"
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
                        opt_weight = solution?.primal?.weight;
                    }
                    else if (!measurement.is_cancelled)
                    {
                        if (f != ((int?)solution?.feasibility ?? (int)Feasibility.undetermined))
                        {
                            PrintFailedCheck("One solver found solution while the other did not?!");
                        }

                        if (f == (int)Feasibility.feasible)
                        {
                            if (opt_weight != (solution?.primal?.weight ?? 0))
                            {
                                PrintFailedCheck($"Two solvers return different solution: {opt_weight} != {solution?.primal?.weight ?? 0}");
                            }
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
                                , incumbent = solution?.primal?.weight ?? 0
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