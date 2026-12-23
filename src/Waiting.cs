using System;
using System.Runtime.CompilerServices;
using System.Threading.Tasks;
using Windows.Foundation;

/// <summary>
/// Lets "await" work on Windows' own operations. Microsoft's version of this needs the Windows SDK installed;
/// with these few lines the compiler that comes with Windows is enough.
/// </summary>
static class Waiting
{
    public static TaskAwaiter<T> GetAwaiter<T>(this IAsyncOperation<T> op) { var t = New<T>(); op.Completed = (o, s) => End(t, s, o.ErrorCode, () => o.GetResults()); return t.Task.GetAwaiter(); }
    public static TaskAwaiter<T> GetAwaiter<T, P>(this IAsyncOperationWithProgress<T, P> op) { var t = New<T>(); op.Completed = (o, s) => End(t, s, o.ErrorCode, () => o.GetResults()); return t.Task.GetAwaiter(); }
    public static TaskAwaiter<bool> GetAwaiter(this IAsyncAction op) { var t = New<bool>(); op.Completed = (o, s) => End(t, s, o.ErrorCode, () => { o.GetResults(); return true; }); return t.Task.GetAwaiter(); }
    public static TaskAwaiter<bool> GetAwaiter<P>(this IAsyncActionWithProgress<P> op) { var t = New<bool>(); op.Completed = (o, s) => End(t, s, o.ErrorCode, () => { o.GetResults(); return true; }); return t.Task.GetAwaiter(); }

    static TaskCompletionSource<T> New<T>() { return new TaskCompletionSource<T>(TaskCreationOptions.RunContinuationsAsynchronously); }

    static void End<T>(TaskCompletionSource<T> t, AsyncStatus s, Exception error, Func<T> result)
    {
        if (s == AsyncStatus.Canceled) { t.TrySetCanceled(); return; }
        if (s == AsyncStatus.Error) { t.TrySetException(error); return; }
        try { t.TrySetResult(result()); } catch (Exception e) { t.TrySetException(e); }
    }
}
