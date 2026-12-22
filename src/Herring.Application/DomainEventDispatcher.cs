using Herring.Application.Abstractions.Messaging;
using Herring.Domain;
using Microsoft.Extensions.DependencyInjection;

namespace Herring.Application;

internal sealed class DomainEventDispatcher(IServiceProvider serviceProvider)
    : IDomainEventDispatcher
{
    public async Task DispatchAsync(
        IReadOnlyCollection<IDomainEvent> domainEvents,
        CancellationToken cancellationToken)
    {
        foreach (var domainEvent in domainEvents)
        {
            var handlerType = typeof(IDomainEventHandler<>).MakeGenericType(domainEvent.GetType());
            var handlers = serviceProvider.GetServices(handlerType);
            foreach (var handler in handlers)
            {
                await ((dynamic)handler!).Handle((dynamic)domainEvent, cancellationToken);
            }
        }
    }
}