using System.Runtime.InteropServices;

namespace Tutton.Services;

/// <summary>앱을 하나만 실행하고, 두 번째 실행은 첫 번째 창을 부르는 신호로 바꾼다.</summary>
public sealed class SingleInstance : IDisposable
{
    // Local\ : 같은 PC에 로그인한 다른 사용자와는 구분된다.
    // 예전 이름을 그대로 쓴다. 이전 TodoList.exe와 동시에 떠서 같은 파일에 쓰는 것을 막는다.
    private const string Name = @"Local\TodoList-5B0C6F0E-3B51-4B0E-9C39-2F6D5B7A1C44";

    private readonly Mutex _mutex;
    private readonly EventWaitHandle _showRequest;
    private RegisteredWaitHandle? _registration;

    private SingleInstance(Mutex mutex, EventWaitHandle showRequest)
    {
        _mutex = mutex;
        _showRequest = showRequest;
    }

    /// <summary>첫 실행이면 인스턴스를, 이미 실행 중이면 기존 앱에 신호를 보내고 null을 돌려준다.</summary>
    /// <param name="patience">이미 실행 중인 앱이 끝나기를 기다릴 시간. 업데이트로 다시 켜질 때 쓴다.</param>
    public static SingleInstance? TryAcquire(TimeSpan patience)
    {
        // 이벤트를 먼저 만든다. 첫 번째 앱이 아직 기다리기 전이어도 신호가 남아 있다가 전달된다.
        var showRequest = new EventWaitHandle(false, EventResetMode.AutoReset, Name + "-show");
        var deadline = Environment.TickCount64 + (long)patience.TotalMilliseconds;
        var mutex = new Mutex(initiallyOwned: false, Name, out var isFirst);
        while (!isFirst && Environment.TickCount64 < deadline)
        {
            mutex.Dispose(); // 들고 있으면 이전 앱이 끝나도 이름이 남아서 첫 실행이 될 수 없다.
            Thread.Sleep(100);
            mutex = new Mutex(initiallyOwned: false, Name, out isFirst);
        }
        if (isFirst)
            return new SingleInstance(mutex, showRequest);

        // Windows는 백그라운드 앱이 스스로 앞으로 나오는 것을 막는다.
        // 방금 사용자가 실행한 이 프로세스에는 권한이 있으므로 기존 앱에 넘겨준다.
        AllowSetForegroundWindow(AnyProcess);
        showRequest.Set();
        showRequest.Dispose();
        mutex.Dispose();
        return null;
    }

    /// <summary>다시 실행 신호가 올 때마다 호출된다. 호출은 스레드 풀에서 일어난다.</summary>
    public void OnShowRequested(Action callback) =>
        _registration = ThreadPool.RegisterWaitForSingleObject(
            _showRequest, (_, _) => callback(), null, Timeout.Infinite, executeOnlyOnce: false);

    public void Dispose()
    {
        _registration?.Unregister(null);
        _showRequest.Dispose();
        _mutex.Dispose();
    }

    private const int AnyProcess = -1;

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool AllowSetForegroundWindow(int processId);
}
