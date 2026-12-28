using System.Diagnostics;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Content.Server._Floof.NebulaComputing.VirtualCPU.Util;
using Content.Shared._Floof.NebulaComputing.Compilers;
using Robust.Shared.Utility;
using ThreadState = System.Threading.ThreadState;


namespace Content.Server._Floof.NebulaComputing.VirtualCPU.Assembly;


// TODO: code duplication? perhaps extract a base class
public sealed class VirtualCpuAsmCompilerThread
{
    /// <summary>Max time to compile in milliseconds, after this the task is aborted</summary>
    public const int MaxTimeToCompile = 30_000;

    public bool Running => _running && _executorThread?.ThreadState.HasFlag(ThreadState.Running) == true;
    private bool _running;

    private Thread? _executorThread;
    private List<AssemblerJob> _jobs = new(), _finishedJobs = new();

    private ISawmill _log = Logger.GetSawmill("virtual-cpu-asm-compiler");

    public void Start()
    {
        if (_running)
            Stop();

        _executorThread = new Thread(DoWorkSync)
        {
            Name = "VCPU Asm Compiler",
            IsBackground = true,
            Priority = ThreadPriority.BelowNormal
        };

        _running = true;
        _executorThread.Start();
    }

    public void Stop()
    {
        _running = false;
        _executorThread?.Interrupt();

        ConcurrencyUtils.Clear(ref _jobs);
        ConcurrencyUtils.Clear(ref _finishedJobs);
    }

    /// <summary>
    ///     Must be invoked on the game thread.
    /// </summary>
    public void Update()
    {
        var finishedJobs = ConcurrencyUtils.CopyAndClear(ref _finishedJobs);
        foreach (var job in finishedJobs)
            job.Callback(job);
    }

    /// <summary>
    ///     Enqueues a compiler job. The callback will be invoked on the game thread.
    /// </summary>
    public void EnqueueJob(EntityUid ent, string source, CompilerBase compiler, Action<AssemblerJob> callback, CancellationTokenSource? cts = null)
    {
        if (cts == null)
            cts = new();

        lock (_jobs)
        {
            // Cancel all pending jobs on this entity
            var safeToRun = true;
            for (var i = _jobs.Count - 1; i >= 0; i--)
            {
                var job = _jobs[i];
                if (job.Entity != ent)
                    continue;

                // Sanity check - instances should be different
                if (job.Compiler == compiler)
                {
                    _log.Error($"Attempted to re-use a compiler instance that was already in use while compiling for entity {ent}.");
                    safeToRun = false;
                    break;
                }

                job.Cts.CancelAsync();
                _jobs.RemoveSwap(i);
            }

            var newJob = new AssemblerJob(ent, source, compiler, cts, callback);
            if (safeToRun)
                _jobs.Add(newJob);
        }
    }

    /// <summary>
    ///     Stops all jobs for the given entity.
    /// </summary>
    public void StopAllJobs(EntityUid ent)
    {
        AssemblerJob[] jobs;
        lock (_jobs)
        {
            jobs = _jobs.Where(it => it.Entity == ent).ToArray();
            _jobs.RemoveAll(it => it.Entity == ent);
        }

        foreach (var job in jobs)
        {
            job.Result = null;
            job.Compiler.Error("Compilation has been aborted.");
        }

        lock (_finishedJobs)
            _finishedJobs.AddRange(jobs);
    }

    private void DoWorkSync()
    {
        try
        {
            while (_running && ProcessStep()) { }
        }
        catch (ThreadInterruptedException e) { return; } // Graceful exit
        catch (Exception e)
        {
            // Don't want this to throw, ever.
            try
            {
                _log.Error($"Caught critical exception while processing assembly: {e}");
            }
            catch (Exception) { return; }
        }
    }

    private bool ProcessStep()
    {
        var jobs = ConcurrencyUtils.CopyAndClear(ref _jobs);
        foreach (var job in jobs)
        {
            if (!_running)
                return false;

            try
            {
                // This is... kinda bad? We do this to limit the maximum amount of time a single compilation can take.
                // It does lead to us spawning new virtual threads though. Wonder if there's a better way.
                var cts = job.Cts;
                var task = Task.Run(() => job.Compiler.Compile(job.Source, cts.Token), cts.Token);

                // Wait for the first time
                if (!task.IsCompleted)
                    task.Wait(MaxTimeToCompile);
                // Cancel if still not completed
                if (!task.IsCompleted)
                    cts.Cancel();

                #pragma warning disable RA0004
                job.Result = task.IsCompletedSuccessfully
                    ? task.Result
                    : CompilationResult.Failure;
                #pragma warning restore RA0004

                lock (_finishedJobs)
                    _finishedJobs.Add(job);

                Thread.Sleep(50); // Arbitrary value to ensure we don't clog up the CPU and check for interrupts
            }
            catch (ThreadInterruptedException) { throw; }
            catch (Exception e)
            {
                _log.Error($"Caught exception while processing assembly for {job.Entity}: {e.Message}\n{e.StackTrace}");
                // Long sleep to avoid spamming the logs too much in case of repeated errors. Try-catch avoids crash on cancellation.
                Thread.Sleep(5000);

                lock (_finishedJobs)
                    _finishedJobs.Add(job);
            }
        }

        return true;
    }


    public sealed class AssemblerJob(
        EntityUid ent,
        string source,
        CompilerBase compiler,
        CancellationTokenSource cts,
        Action<AssemblerJob> callback)
    {
        public EntityUid Entity => ent;
        public string Source => source;
        public CompilerBase Compiler => compiler;
        public CancellationTokenSource Cts => cts;
        internal Action<AssemblerJob> Callback => callback;

        public CompilationResult? Result;
    }
}
