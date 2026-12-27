using System.Numerics;

namespace DelayConstrainedShortestPath.RefAlgorithms;

/// <summary>
/// Reference dual solvers using cutting planes
/// Implements LARAC
/// </summary>
public sealed class DualCuttingPlaneSolver : BaseDualSolver
{
    /// <summary>
    /// Constructor
    /// </summary>
    /// <param name="input">The problem input data for the solver</param>
    /// <param name="verbose">Whether to enable verbose output.</param>
    /// <param name="check">Whether to perform checks.</param>
    public DualCuttingPlaneSolver(Input input
#if TEST
        , bool verbose
        , bool check
#endif
        ) : base(input
#if TEST
            , verbose: verbose
            , check: check
#endif
            )
    {
    }

    #region optimal solvers

    /// <summary>
    /// solve the restricted shortest path dual problem by kelley's cutting plane method
    /// this is the original LARAC solver, which uses an arbitrary shortest aggregated cost path
    /// in case multiple equally short paths are present
    /// </summary>
    public Solution run_larac(CancellationToken token)
    {
#if PRINT_PROGRESS
        PrintStart();
#endif
        _iteration = 1;

        // Initialize workspaces
        PathWorkSpace<long> path_workspace = new PathWorkSpace<long>(graph.max_width);
        PathCostWorkSpace path_cost_workspace = new PathCostWorkSpace(graph.max_width);
            
        // start with the shortest weight path
        long weight_path_weight = shortest_weight(path_workspace);
        long weight_path_delay = path_delay_from_first_edge();
#if INSTRUMENTATION
		++counters.number_of_paths; // shortest weight path
#endif
        if (weight_path_delay <= max_delay)
        {
            // shortest weight path is feasible: we are done
            _feasibility = Feasibility.feasible;
            set_dual_solution(weight_path_weight, weight_path_delay, new Lambda(0));
#if TEST
            if (check)
            {
                if (_upper_bound_weight != get_path_weight(get_path_from_first_edge())) { PrintFailedCheck($"Upper bound weight {_upper_bound_weight} does not match path weight {get_path_weight(get_path_from_first_edge())}"); }
                if (_upper_bound_delay != get_path_delay(get_path_from_first_edge())) { PrintFailedCheck($"Upper bound delay {_upper_bound_delay} does not match path delay {get_path_delay(get_path_from_first_edge())}"); }
            }
#endif
            return new Solution(_feasibility,
                new DualSolution(_dual_path_weight, _dual_path_delay, _dual_lambda),
                new PrimalSolution(_upper_bound_weight, _upper_bound_delay, get_path_from_first_edge())
#if INSTRUMENTATION
                , counters with { iterations = _iteration }
#endif
                );
        }
#if PRINT_PROGRESS
        PrintIteration(0, weight_path_weight, weight_path_delay, Feasibility.infeasible);
#endif
        // calculate the least delay path
        _iteration++;
        long delay_path_delay = least_delay(path_workspace);
#if INSTRUMENTATION
		++counters.number_of_paths; // least delay path
#endif
        if (delay_path_delay > max_delay)
        {
            // least delay path is infeasible: we are done
            _feasibility = Feasibility.infeasible;
#if PRINT_PROGRESS
            PrintIteration(null, null, delay_path_delay, Feasibility.infeasible);
#endif
            return new Solution(_feasibility, null, null
#if INSTRUMENTATION
                , counters with { iterations = _iteration }
#endif
                );
        }
        _feasibility = Feasibility.feasible;
        _upper_bound_path = get_path_from_first_edge();

        long delay_path_weight = path_weight_from_first_edge();
#if PRINT_PROGRESS
        PrintIteration(null, delay_path_weight, delay_path_delay, Feasibility.feasible);
#endif
        Lambda lambda_lower = new Lambda(0);
        Lambda? lambda_upper = null;
#if TEST
        BigInteger lower_bound_lower_num = weight_path_weight;
        long lower_bound_lower_den = 1;
        BigInteger? lower_bound_upper_num = null;
        long lower_bound_upper_den = 1;
#endif
        long cost_path_delay;
        do
        {
            token.ThrowIfCancellationRequested();

            _iteration++;

            // update lambda (keep as numerator / denominator pair to reduce floating point imprecision
            Lambda lambda = new Lambda(weight_path_weight - delay_path_weight
                                      ,delay_path_delay - weight_path_delay);
#if TEST
            if (verbose) { Console.WriteLine(); Console.WriteLine($"lambda: {lambda.as_double}"); }
#endif
            // calculate smallest aggregated cost path with new lambda
            (long cost_path_weight, cost_path_delay) = smallest_cost(lambda, path_cost_workspace);
#if INSTRUMENTATION
            ++counters.number_of_paths; // path for new lambda estimate
#endif
#if TEST
            if (verbose) { Console.WriteLine($"lower bound: {cost_path_weight + lambda.as_double * (cost_path_delay - max_delay)} from cost path ({cost_path_weight},{cost_path_delay})"); }
#endif
            if ((BigInteger)lambda.denominator * cost_path_weight + (BigInteger)lambda.numerator * cost_path_delay 
                == (BigInteger)lambda.denominator * weight_path_weight + (BigInteger)lambda.numerator * weight_path_delay)
            {
                // optimum reached
                set_dual_solution(delay_path_weight, delay_path_delay, lambda);
                break;
            }
#if TEST
            if (verbose) { Console.WriteLine($"feasibility: {cost_path_delay} <= {max_delay}"); }
            if (check)
            {
                // lambda_lower < lambda < lambda_upper
                if (lambda <= lambda_lower || (lambda_upper.HasValue && lambda >= lambda_upper.Value)) { PrintFailedCheck($"Lambda {lambda.as_double} should be between {lambda_lower.as_double} and {lambda_upper?.as_double}"); }
            }
#endif
            // check if path is feasible or infeasible
            if (cost_path_delay > max_delay)
            {
                // new path is infeasible, update weight path
                weight_path_delay = cost_path_delay;
                weight_path_weight = cost_path_weight;
#if TEST
                if (check)
                {
                    BigInteger lower_bound_num = (BigInteger)lambda.denominator * cost_path_weight + (BigInteger)lambda.numerator * (cost_path_delay - max_delay);
                    if (lower_bound_num * lower_bound_lower_den <= lower_bound_lower_num * lambda.denominator) { PrintFailedCheck($"Lower bound {(double)lower_bound_lower_num/lower_bound_lower_den} did not increase {cost_path_weight + lambda.as_double * (cost_path_delay - max_delay)}"); }
                    lower_bound_lower_num = lower_bound_num;
                    lower_bound_lower_den = lambda.denominator;
                }
#endif
#if PRINT_PROGRESS
                PrintIteration(lambda.as_double, weight_path_weight, weight_path_delay, Feasibility.infeasible);
#endif
                lambda_lower = lambda;
            }
            else
            {
                // new path is feasible, update delay path
                delay_path_delay = cost_path_delay;
                delay_path_weight = cost_path_weight;

                // and store the actual path
                path_from_first_edge(_upper_bound_path);
#if TEST
                if (verbose) { Console.WriteLine($"upper bound: {delay_path_weight}"); }
#endif
                if (cost_path_delay == max_delay)
                {
                    // upper bound = lower bound, we are done
                    set_dual_solution(delay_path_weight, delay_path_delay, lambda);
                    break;
                }
#if TEST
                if (check)
                {
                    BigInteger lower_bound_num = (BigInteger)lambda.denominator * cost_path_weight + (BigInteger)lambda.numerator * (cost_path_delay - max_delay);
                    if (lower_bound_upper_num.HasValue && lower_bound_num * lower_bound_upper_den <= lower_bound_upper_num.Value * lambda.denominator) { PrintFailedCheck($"Lower bound {(double)lower_bound_upper_num.Value/lower_bound_upper_den} did not increase {cost_path_weight + lambda.as_double * (cost_path_delay - max_delay)}"); }
                    lower_bound_upper_num = lower_bound_num;
                    lower_bound_upper_den = lambda.denominator;
                }
#endif
#if PRINT_PROGRESS
                PrintIteration(lambda.as_double, delay_path_weight, delay_path_delay, Feasibility.feasible);
#endif
                lambda_upper = lambda;
            }
        }
        while (cost_path_delay != max_delay);
#if TEST
        if (check)
        {
            if (_upper_bound_weight != get_path_weight(_upper_bound_path)) { PrintFailedCheck($"Upper bound weight {_upper_bound_weight} does not match path weight {get_path_weight(_upper_bound_path)}"); }
            if (_upper_bound_delay != get_path_delay(_upper_bound_path)) { PrintFailedCheck($"Upper bound delay {_upper_bound_delay} does not match path delay {get_path_delay(_upper_bound_path)}"); }
        }
#endif
        return new Solution(_feasibility,
                            new DualSolution(_dual_path_weight, _dual_path_delay, _dual_lambda),
                            new PrimalSolution(_upper_bound_weight, _upper_bound_delay, _upper_bound_path)
#if INSTRUMENTATION
                            , counters with { iterations = _iteration }
#endif
                            );
    }

    /// <summary>
    /// solve the restricted shortest path dual problem by kelley's cutting plane method
    /// this is an adaptation of the original LARAC solver, which uses the least complementary slack violating path
    /// in case of multiple equally short paths for the aggregated cost
    /// </summary>
    public Solution run_larac_tie(CancellationToken token)
    {
#if PRINT_PROGRESS
        PrintStart();
#endif
        _iteration = 1;

        // data structures 
        int[] equality_subgraph = new int[graph.number_of_nodes]; // for the equality graph (first n edges of node are in equality graph)
        PathWorkSpace<long> path_workspace = new PathWorkSpace<long>(graph.max_width);
        PathCostWorkSpace path_cost_workspace = new PathCostWorkSpace(graph.max_width);

        // start with the shortest weight path
        long weight_path_weight = equality_weight_graph(equality_subgraph, path_workspace);
        long weight_path_delay = least_delay_on_equality_graph(equality_subgraph, path_workspace);
#if INSTRUMENTATION
        counters.number_of_paths += 2; // shortest weight path
#endif
        if (weight_path_delay <= max_delay)
        {
            // shortest weight path is feasible: we are done
            _feasibility = Feasibility.feasible;
            set_dual_solution(weight_path_weight, weight_path_delay, new Lambda(0));
#if TEST
            if (check)
            {
                if (_upper_bound_weight != get_path_weight(get_path_from_first_edge())) { PrintFailedCheck($"Upper bound weight {_upper_bound_weight} does not match path weight {get_path_weight(get_path_from_first_edge())}"); }
                if (_upper_bound_delay != get_path_delay(get_path_from_first_edge())) { PrintFailedCheck($"Upper bound delay {_upper_bound_delay} does not match path delay {get_path_delay(get_path_from_first_edge())}"); }
            }
#endif
            return new Solution(_feasibility,
                new DualSolution(_dual_path_weight, _dual_path_delay, _dual_lambda),
                new PrimalSolution(_upper_bound_weight, _upper_bound_delay, get_path_from_first_edge())
#if INSTRUMENTATION
                , counters with { iterations = _iteration }
#endif
                );
        }
#if PRINT_PROGRESS
        PrintIteration(0.0, weight_path_weight, weight_path_delay, Feasibility.infeasible);
#endif
        // calculate the least delay path
        _iteration++;
        long delay_path_delay = equality_delay_graph(equality_subgraph, path_workspace);
#if INSTRUMENTATION
        ++counters.number_of_paths; // least delay path
#endif
        if (delay_path_delay > max_delay)
        {
            // least delay path is infeasible: we are done
            _feasibility = Feasibility.infeasible;
#if PRINT_PROGRESS
            PrintIteration(null, null, delay_path_delay, Feasibility.infeasible);
#endif
            return new Solution(_feasibility, null, null
#if INSTRUMENTATION
                                , counters with { iterations = _iteration }
#endif
                                );
        }
        _feasibility = Feasibility.feasible;
        long delay_path_weight = shortest_weight_on_equality_graph(equality_subgraph, path_workspace);
#if INSTRUMENTATION
        ++counters.number_of_paths; // shortest weight path on equality graph
#endif
#if PRINT_PROGRESS
        PrintIteration(null, delay_path_weight, delay_path_delay, Feasibility.feasible);
#endif
        Lambda lambda_lower = new Lambda(0);
        Lambda? lambda_upper = null;
#if TEST
        BigInteger lower_bound_lower_num = weight_path_weight;
        long lower_bound_lower_den = 1;
        BigInteger? lower_bound_upper_num = null;
        long lower_bound_upper_den = 1;
#endif
        long cost_path_delay;
        do
        {
            token.ThrowIfCancellationRequested();

            _iteration++;

            // update lambda
            Lambda lambda = new Lambda(weight_path_weight - delay_path_weight, delay_path_delay - weight_path_delay);
#if TEST
            if (verbose) { Console.WriteLine(); Console.WriteLine($"lambda: {lambda.as_double}"); }
            if (check)
            {
                if ((lambda <= lambda_lower) || (lambda_upper.HasValue && lambda >= lambda_upper.Value)) { PrintFailedCheck($"Lambda {lambda.as_double} should be between {lambda_lower.as_double} and {lambda_upper?.as_double}"); }
            }
#endif
            // calculate shortest aggregated cost path with new lambda
            (long cost_path_weight, cost_path_delay) = equality_graph(lambda, equality_subgraph, path_cost_workspace);
#if INSTRUMENTATION
            ++counters.number_of_paths; // path for new lambda estimate
#endif
#if TEST
            if (verbose) { Console.WriteLine($"lower bound: {cost_path_weight + lambda.as_double * (cost_path_delay - max_delay)} from cost path ({cost_path_weight},{cost_path_delay})"); }
#endif
            if ((BigInteger)lambda.denominator * cost_path_weight + (BigInteger)lambda.numerator * cost_path_delay 
                == (BigInteger)lambda.denominator * weight_path_weight + (BigInteger)lambda.numerator * weight_path_delay)
            {
                // optimum reached
                if (cost_path_delay > max_delay)
                { 
                    cost_path_delay = least_delay_on_equality_graph(equality_subgraph, path_workspace); // get (back to) the feasible solution on the equality graph
                    cost_path_weight = path_weight_from_first_edge();
#if INSTRUMENTATION
                    ++counters.number_of_paths; // path on equality graph
#endif
#if TEST
                    if (check && cost_path_delay > max_delay) { PrintFailedCheck($"Delay of least delay on equality graph at optimum still infeasible: {cost_path_delay} <= {max_delay}"); }
#endif
                }
                set_dual_solution(cost_path_weight, cost_path_delay, lambda);
                break;
            }

            // check if path is feasible or infeasible
            if (cost_path_delay > max_delay)
            {
                // new path is infeasible
                // get the least infeasible path on the equality graph
                cost_path_delay = least_delay_on_equality_graph(equality_subgraph, path_workspace);
                cost_path_weight = path_weight_from_first_edge();
#if INSTRUMENTATION
                ++counters.number_of_paths; // path on equality graph
#endif
#if TEST
                if (verbose) { Console.WriteLine($"feasibility: {cost_path_delay} <= {max_delay}"); }
#endif
                if (cost_path_delay <= max_delay)
                {
                    // there is a infeasible and feasible path on the equality graph: optimum reached
                    set_dual_solution(cost_path_weight, cost_path_delay, lambda);
                    break;
                }

                // update weight path
                weight_path_delay = cost_path_delay;
                weight_path_weight = cost_path_weight;
#if TEST
                if (check)
                {
                    BigInteger lower_bound_num = (BigInteger)lambda.denominator * cost_path_weight + (BigInteger)lambda.numerator * (cost_path_delay - max_delay);
                    if (lower_bound_num * lower_bound_lower_den <= lower_bound_lower_num * lambda.denominator) { PrintFailedCheck($"Lower bound {(double)lower_bound_lower_num/lower_bound_lower_den} did not increase {cost_path_weight + lambda.as_double * (cost_path_delay - max_delay)}"); }
                    lower_bound_lower_num = lower_bound_num;
                    lower_bound_lower_den = lambda.denominator;
                }
#endif
#if PRINT_PROGRESS
                PrintIteration(lambda.as_double, weight_path_weight, weight_path_delay, Feasibility.infeasible);
#endif
                lambda_lower = lambda;
            }
            else
            {
                // new path is feasible
                // get the lowest cost path on the equality graph
                cost_path_weight = shortest_weight_on_equality_graph(equality_subgraph, path_workspace);
                cost_path_delay = path_delay_from_first_edge();
#if INSTRUMENTATION
                ++counters.number_of_paths; // path on equality graph
#endif
#if TEST
                if (verbose) { Console.WriteLine($"feasibility: {cost_path_delay} <= {max_delay}"); }
#endif
                if (cost_path_delay >= max_delay)
                {
                    // there is a infeasible and feasible path on the equality graph: optimum reached
                    if (cost_path_delay > max_delay)
                    {
                        // get (back to) the feasible solution on the equality graph
                        cost_path_delay = least_delay_on_equality_graph(equality_subgraph, path_workspace);
                        cost_path_weight = path_weight_from_first_edge();
#if INSTRUMENTATION
                        ++counters.number_of_paths; // path on equality graph
#endif
#if TEST
                        if (check && cost_path_delay > max_delay) { PrintFailedCheck($"Delay of least delay on equality graph at optimum still infeasible: {cost_path_delay} <= {max_delay}"); }
#endif
                    }
                    set_dual_solution(cost_path_weight, cost_path_delay, lambda);
                    break;
                }

                // update delay path
                delay_path_delay = cost_path_delay;
                delay_path_weight = cost_path_weight;
#if TEST
                if (verbose) { Console.WriteLine($"upper bound: {delay_path_weight}"); }
                if (check)
                {
                    BigInteger lower_bound_num = (BigInteger)lambda.denominator * cost_path_weight + (BigInteger)lambda.numerator * (cost_path_delay - max_delay);
                    if (lower_bound_upper_num.HasValue && lower_bound_num * lower_bound_upper_den <= lower_bound_upper_num.Value * lambda.denominator) { PrintFailedCheck($"Lower bound {(double)lower_bound_upper_num.Value/lower_bound_upper_den} did not increase {cost_path_weight + lambda.as_double * (cost_path_delay - max_delay)}"); }
                    lower_bound_upper_num = lower_bound_num;
                    lower_bound_upper_den = lambda.denominator;
                }
#endif
#if PRINT_PROGRESS
                PrintIteration(lambda.as_double, delay_path_weight, delay_path_delay, Feasibility.feasible);
#endif
                lambda_upper = lambda;
            }
        }
        while (cost_path_delay != max_delay);
#if TEST
        if (check)
        {
            if (_upper_bound_weight != get_path_weight(get_path_from_first_edge())) { PrintFailedCheck($"Upper bound weight {_upper_bound_weight} does not match path weight {get_path_weight(get_path_from_first_edge())}"); }
            if (_upper_bound_delay != get_path_delay(get_path_from_first_edge())) { PrintFailedCheck($"Upper bound delay {_upper_bound_delay} does not match path delay {get_path_delay(get_path_from_first_edge())}"); }
        }
#endif
        return new Solution(_feasibility,
                            new DualSolution(_dual_path_weight, _dual_path_delay, _dual_lambda),
                            new PrimalSolution(_upper_bound_weight, _upper_bound_delay, get_path_from_first_edge())
#if INSTRUMENTATION
                            , counters with { iterations = _iteration }
#endif
                            );
    }

#endregion
}
