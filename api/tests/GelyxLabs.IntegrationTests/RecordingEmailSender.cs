using System.Threading.Channels;
using GelyxLabs.Application.Abstractions.Email;

namespace GelyxLabs.IntegrationTests;

/// <summary>
/// Captures outgoing emails so integration tests can assert on codes and links
/// instead of depending on an external provider.
/// </summary>
public sealed class RecordingEmailSender : IEmailSender
{
    private readonly Channel<EmailMessage> _messages = Channel.CreateUnbounded<EmailMessage>();

    public Task SendAsync(EmailMessage message, CancellationToken cancellationToken = default)
    {
        _messages.Writer.TryWrite(message);
        return Task.CompletedTask;
    }

    public async Task<EmailMessage> WaitForAsync(Func<EmailMessage, bool> predicate, TimeSpan? timeout = null)
    {
        using var cancellation = new CancellationTokenSource(timeout ?? TimeSpan.FromSeconds(15));
        await foreach (var message in _messages.Reader.ReadAllAsync(cancellation.Token))
        {
            if (predicate(message)) return message;
        }

        throw new TimeoutException("The expected email was not sent.");
    }
}
