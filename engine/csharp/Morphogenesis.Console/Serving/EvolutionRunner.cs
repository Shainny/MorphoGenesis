using Morphogenesis.Core.Evolution;

namespace Morphogenesis.Console.Serving;

/// <summary>Immutable view of an evolution run, safe to read from any thread.</summary>
public sealed class EvolutionSnapshot
{
    /// <summary>One of "idle", "running", "finished", "stopped", "error".</summary>
    public string Status { get; }

    /// <summary>Number of completed generations (0 while idle).</summary>
    public int Generation { get; }

    /// <summary>Generations requested when the run was started.</summary>
    public int TotalGenerations { get; }

    /// <summary>Best fitness seen so far, null before the first generation.</summary>
    public double? BestFitness { get; }

    /// <summary>Best fitness of every completed generation, for progress charts.</summary>
    public IReadOnlyList<double> History { get; }

    /// <summary>Full result with the best genome once the run is not running anymore.</summary>
    public GaResult? Result { get; }

    /// <summary>Message when the run failed, null otherwise.</summary>
    public string? Error { get; }

    public EvolutionSnapshot(
        string status,
        int generation,
        int totalGenerations,
        double? bestFitness,
        IReadOnlyList<double> history,
        GaResult? result,
        string? error)
    {
        Status = status;
        Generation = generation;
        TotalGenerations = totalGenerations;
        BestFitness = bestFitness;
        History = history;
        Result = result;
        Error = error;
    }
}

/// <summary>
/// Runs one <see cref="GeneticAlgorithm"/> at a time on a background thread.
/// The viewer commands the run through the API (start/stop/reset) and polls a
/// snapshot of the current state; the GA reports after every generation and
/// the progress callback breaks the loop when a stop was requested, leaving
/// the best-so-far genome available through the final result.
/// </summary>
public sealed class EvolutionRunner
{
    private readonly object _gate = new();

    private Thread? _thread;

    private volatile bool _stopRequested;

    private string _status = "idle";

    private int _generation;

    private int _totalGenerations;

    private double? _bestFitness;

    private List<double> _history = new();

    private GaResult? _result;

    private string? _error;

    /// <summary>True while an evolution runs on its background thread.</summary>
    public bool IsRunning
    {
        get
        {
            lock (_gate)
            {
                return _status == "running";
            }
        }
    }

    /// <summary>
    /// Starts a new evolution, replacing any previous finished or stopped run.
    /// </summary>
    /// <exception cref="InvalidOperationException">A run is already active.</exception>
    public void Start(ITargetShape target, GaOptions options)
    {
        if (target == null)
        {
            throw new ArgumentNullException(nameof(target));
        }
        if (options == null)
        {
            throw new ArgumentNullException(nameof(options));
        }
        lock (_gate)
        {
            if (_status == "running")
            {
                throw new InvalidOperationException("An evolution is already running.");
            }
            _stopRequested = false;
            _status = "running";
            _generation = 0;
            _totalGenerations = options.Generations;
            _bestFitness = null;
            _history = new List<double>(options.Generations);
            _result = null;
            _error = null;
            _thread = new Thread(() => Run(target, options)) { IsBackground = true };
            _thread.Start();
        }
    }

    /// <summary>Requests the running evolution to stop at the next generation.</summary>
    public void Stop()
    {
        lock (_gate)
        {
            if (_status == "running")
            {
                _stopRequested = true;
            }
        }
    }

    /// <summary>Clears the last run. Rejected while an evolution is running.</summary>
    /// <exception cref="InvalidOperationException">A run is active.</exception>
    public void Reset()
    {
        lock (_gate)
        {
            if (_status == "running")
            {
                throw new InvalidOperationException("An evolution is running; stop it first.");
            }
            _status = "idle";
            _generation = 0;
            _totalGenerations = 0;
            _bestFitness = null;
            _history = new List<double>();
            _result = null;
            _error = null;
        }
    }

    public EvolutionSnapshot Snapshot()
    {
        lock (_gate)
        {
            return new EvolutionSnapshot(
                _status,
                _generation,
                _totalGenerations,
                _bestFitness,
                new List<double>(_history),
                _result,
                _error);
        }
    }

    private void Run(ITargetShape target, GaOptions options)
    {
        try
        {
            var algorithm = new GeneticAlgorithm(target, options);
            GaResult result = algorithm.Evolve((generation, fitness) =>
            {
                bool stop;
                lock (_gate)
                {
                    _generation = generation + 1;
                    _history.Add(fitness);
                    _bestFitness = fitness;
                    stop = _stopRequested;
                }
                return stop;
            });
            lock (_gate)
            {
                _result = result;
                _bestFitness = result.BestFitness;
                _status = _stopRequested ? "stopped" : "finished";
            }
        }
        catch (Exception e)
        {
            lock (_gate)
            {
                _status = "error";
                _error = e.Message;
            }
        }
    }
}
