namespace CordSharp.Core.Gateway
{
    public sealed partial class CordSharpGatewayClient
    {
        private async Task DispatchCallbacksAsync(CancellationToken cancellationToken)
        {
            try
            {
                await foreach (var callback in _callbacks.Reader.ReadAllAsync(cancellationToken))
                {
                    cancellationToken.ThrowIfCancellationRequested();
                    await Task.Run(callback, cancellationToken).WaitAsync(cancellationToken).ConfigureAwait(false);
                }
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested) { }
        }

        private ValueTask SafeInvokeEvent<T>(Func<T, Task> handlers, T arg, string name) =>
            QueueSubscribers(handlers, subscriber => subscriber(arg), name);

        private ValueTask SafeInvokeEvent<T1, T2>(Func<T1, T2, Task> handlers, T1 first, T2 second, string name) =>
            QueueSubscribers(handlers, subscriber => subscriber(first, second), name);

        private ValueTask SafeInvokeEvent<T1, T2, T3>(Func<T1, T2, T3, Task> handlers, T1 first, T2 second, T3 third, string name) =>
            QueueSubscribers(handlers, subscriber => subscriber(first, second, third), name);

        private ValueTask QueueSubscribers<T>(T handlers, Func<T, Task> invoke, string name) where T : Delegate =>
            _callbacks.Writer.WriteAsync(async () =>
            {
                foreach (T subscriber in handlers.GetInvocationList())
                {
                    try { await invoke(subscriber).ConfigureAwait(false); }
                    catch (Exception ex) { Logged?.Invoke($"Event {name} failed: {ex.Message}", LogSeverity.Error); }
                }
            }, _disposalCts.Token);
    }
}
