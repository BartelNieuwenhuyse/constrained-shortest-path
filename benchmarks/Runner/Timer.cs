using System.Diagnostics;

namespace Runner;

public interface ITimedTask
{
    void Prepare();
    void Run(CancellationToken token);
}

public class TimerParameters
{
    public int CancellationSeconds { get; set; } = 600;
    public int MinMillisecondsToElapse { get; set; } = 1000;
    public int MinTimesToRun { get; set; } = 3;
}

/// <summary>
/// Struct holding the result of a timed run
/// </summary>
public record struct TimedMeasurement
{
    public int count;
    public double mean;
    public double? standard_deviation;
    public long total;
    public bool is_cancelled;
};

/// <summary>
/// Run a task and measure it
/// </summary>
/// <param name="parameters">Parameters to guide how the measurement is done</param>
public class TimedRunner(TimerParameters parameters)
{
    private TimeSpan timespan_before_cancellation = TimeSpan.FromSeconds(parameters.CancellationSeconds);

    public TimedMeasurement Run(ITimedTask task, bool measure)
    {
        // measure the number of times the problem can be solved within a parameters.MinMillisecondsToElapse
        int number_of_runs = 0;
        bool is_cancelled = false;
        TimedMeasurer timer = new TimedMeasurer();
        do
        {
            task.Prepare();
            
            using var cts = new CancellationTokenSource(timespan_before_cancellation);
            try
            {
                timer.Resume();
                task.Run(cts.Token);
                timer.Pause();
            }
            catch (OperationCanceledException)
            {
                Console.WriteLine("Operation was cancelled");
                timer.Stop();
                is_cancelled = true;
            }
            
            number_of_runs++;
        }
        while (measure && (timer.total <= parameters.MinMillisecondsToElapse || number_of_runs < parameters.MinTimesToRun) && !is_cancelled);

        return new TimedMeasurement()
        {
            count = number_of_runs,
            mean = timer.mean,
            standard_deviation = timer.standard_deviation,
            total = timer.total,
            is_cancelled = is_cancelled
        };
    }
}

/// <summary>
/// Stopwatch wrapper
/// That keeps a running mean and standard deviation
/// </summary>
class TimedMeasurer
{
    private readonly Stopwatch _timer = new Stopwatch();
    
    public TimedMeasurer()
    {
        Reset();
    }
    
    /// <summary>
    /// number of measurements
    /// </summary>
    public int count { get; private set; }
    
    /// <summary>
    /// Mean time elapsed per measurement
    /// </summary>
    public double mean { get; private set; }
    private double _m2;

    /// <summary>
    /// Standard deviation of time per measurement
    /// </summary>
    public double? standard_deviation => count > 1 ? Math.Sqrt(_m2 / (count - 1)) : null;
    
    /// <summary>
    /// Total elapsed time of all measurements
    /// </summary>
    public long total { get; private set; }

    /// <summary>
    /// Resume or start the measurement
    /// </summary>
    public void Resume()
    {
        _timer.Start();
    }
    public void Start() => Resume();
    
    /// <summary>
    /// Pause the measurement
    /// </summary>
    public void Pause()
    {
        _timer.Stop();
         
        // Update running mean and M2
        ++count;
        double ms = _timer.ElapsedMilliseconds - total;
        total = _timer.ElapsedMilliseconds;
        double delta = ms - mean;
        mean += delta / count;
        _m2 += delta * (ms - mean);
    }
    public void Stop() => Pause();

    /// <summary>
    /// Reset, i.e. start a new measurement
    /// </summary>
    public void Reset()
    {
        _timer.Reset();
        count = 0;
        mean = 0.0;
        _m2 = 0.0;
        total = 0;
    }
}
