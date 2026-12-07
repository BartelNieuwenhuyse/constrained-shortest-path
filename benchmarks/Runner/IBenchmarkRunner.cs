namespace Runner;

public interface IBenchmarkRunner<TParams>
{
    void Run(TParams parameters, bool writeOutput = false, bool measure = false
#if TEST
        , bool verbose = false, bool check = true
#endif
        );
}