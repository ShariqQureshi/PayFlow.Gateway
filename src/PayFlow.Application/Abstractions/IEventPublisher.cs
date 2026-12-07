namespace PayFlow.Application.Abstractions;

public interface IEventPublisher
{
    Task PublishAsync(string eventType, string payloadJson, CancellationToken cancellationToken = default);
}
