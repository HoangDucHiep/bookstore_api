using System.Collections.Concurrent;
using Serilog.Core;
using Serilog.Events;

namespace BookStore.IntegrationTests.Payments;

/// <summary>Gom mọi log (đã render, kèm exception) của app trong test để kiểm tra secret không bị lộ.</summary>
public sealed class CapturingLogSink : ILogEventSink
{
    private readonly ConcurrentQueue<string> _messages = new();

    public IReadOnlyCollection<string> Messages => _messages.ToArray();

    public void Emit(LogEvent logEvent) =>
        _messages.Enqueue(logEvent.RenderMessage() + " " + logEvent.Exception + " "
                          + string.Join(' ', logEvent.Properties.Values.Select(v => v.ToString())));
}
