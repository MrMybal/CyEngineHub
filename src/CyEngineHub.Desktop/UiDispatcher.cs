using System.Collections.Concurrent;
using SDL3;

namespace CyEngineHub.Desktop;

/// <summary>Continuations run on the thread that owns SDL, OpenGL and WebView2.</summary>
public sealed class UiDispatcher : SynchronizationContext
{
    private readonly ConcurrentQueue<Action> _pending = new();
    private readonly int _owner = Environment.CurrentManagedThreadId;
    public static UiDispatcher UIThread { get; private set; } = new();

    internal static void Install()
    {
        UIThread = new();
        SetSynchronizationContext(UIThread);
    }

    public bool CheckAccess() => _owner == Environment.CurrentManagedThreadId;
    public override SynchronizationContext CreateCopy() => this;
    public override void Post(SendOrPostCallback d, object? state) => Post(() => d(state));
    public void Post(Action action) => _pending.Enqueue(action);
    public override void Send(SendOrPostCallback d, object? state)
    {
        if (CheckAccess()) d(state);
        else InvokeAsync(() => d(state)).GetAwaiter().GetResult();
    }

    public Task InvokeAsync(Action action) => InvokeAsync(() => { action(); return true; });
    public Task<T> InvokeAsync<T>(Func<T> action)
    {
        var completion = new TaskCompletionSource<T>(TaskCreationOptions.RunContinuationsAsynchronously);
        void Execute()
        {
            try { completion.SetResult(action()); }
            catch (Exception ex) { completion.SetException(ex); }
        }
        if (CheckAccess()) Execute(); else Post(Execute);
        return completion.Task;
    }
    public Task InvokeAsync(Func<Task> action) => InvokeAsync<Task>(action).Unwrap();
    public Task<T> InvokeAsync<T>(Func<Task<T>> action) => InvokeAsync<Task<T>>(action).Unwrap();

    internal void Drain()
    {
        for (var n = 0; n < 128 && _pending.TryDequeue(out var callback); n++) callback();
    }
}

public sealed class UiTimer
{
    private static readonly HashSet<UiTimer> Active = [];
    private long _next;
    public TimeSpan Interval { get; set; }
    public event EventHandler? Tick;
    public void Start()
    {
        if (Active.Add(this)) _next = Environment.TickCount64 + (long)Interval.TotalMilliseconds;
    }
    public void Stop() => Active.Remove(this);
    internal static void Clear() => Active.Clear();
    internal static void Pump(long now)
    {
        foreach (var timer in Active.ToArray())
        {
            if (now < timer._next || !Active.Contains(timer)) continue;
            timer._next = now + (long)timer.Interval.TotalMilliseconds;
            timer.Tick?.Invoke(timer, EventArgs.Empty);
        }
    }
}

public sealed class SdlApplication : IDisposable
{
    internal static readonly Dictionary<uint, SdlWindow> Windows = [];
    private readonly SynchronizationContext? _previous = SynchronizationContext.Current;
    private readonly int _thread = Environment.CurrentManagedThreadId;
    private bool _shutdown;
    private bool _disposed;
    public static SdlApplication? Current { get; private set; }
    public SdlWindow? MainWindow { get; set; }
    public event Action? QuitRequested;
    public static IReadOnlyCollection<SdlWindow> OpenWindows => Windows.Values;

    public SdlApplication()
    {
        if (Current is not null) throw new InvalidOperationException("SDL est déjà initialisé.");
        // A close request may be cancelled, e.g. when minimizing to the Windows tray.
        SDL.SetHint(SDL.Hints.QuitOnLastWindowClose, "0");
        SDL.SetHint(SDL.Hints.WindowActivateWhenShown, "0");
        if (!SDL.Init(SDL.InitFlags.Video)) throw new InvalidOperationException(SDL.GetError());
        Current = this;
        UiDispatcher.Install();
        SDL.GLSetAttribute(SDL.GLAttr.ContextMajorVersion, 3);
        SDL.GLSetAttribute(SDL.GLAttr.ContextMinorVersion, 3);
        SDL.GLSetAttribute(SDL.GLAttr.ContextProfileMask, (int)SDL.GLProfile.Core);
        SDL.GLSetAttribute(SDL.GLAttr.DoubleBuffer, 1);
    }

    public void Shutdown() => _shutdown = true;
    public void Run(CancellationToken token = default)
    {
        if (_thread != Environment.CurrentManagedThreadId) throw new InvalidOperationException("Thread SDL incorrect.");
        while (!_shutdown && !token.IsCancellationRequested)
        {
            for (var count = 0; count < 512 && SDL.PollEvent(out SDL.Event e); count++)
            {
                if ((SDL.EventType)e.Type == SDL.EventType.Quit)
                {
                    if (QuitRequested is { } quit) quit(); else Shutdown();
                }
                else if (Windows.TryGetValue(e.Window.WindowID, out var window)) window.Process(e);
            }
            UiDispatcher.UIThread.Drain();
            var now = Environment.TickCount64;
            UiTimer.Pump(now);
            foreach (var window in Windows.Values.ToArray()) window.Render(now);
            Thread.Sleep(Windows.Values.Any(w => w.IsVisible) ? 5 : 20);
        }
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        foreach (var window in Windows.Values.Reverse().ToArray()) window.Destroy();
        UiTimer.Clear();
        SDL.Quit();
        Current = null;
        SynchronizationContext.SetSynchronizationContext(_previous);
    }
}
