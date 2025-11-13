using Cortex.Mediator.Notifications;
using OsitoPolar.ServiceRequests.Service.Shared.Domain.Model.Events;

namespace OsitoPolar.ServiceRequests.Service.Shared.Application.Internal.EventHandlers;

public interface IEventHandler<in TEvent> : INotificationHandler<TEvent> where TEvent : IEvent
{
    
}