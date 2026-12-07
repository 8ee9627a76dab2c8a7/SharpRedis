using codecrafters_redis.src.EventBus;
using Microsoft.Extensions.Logging.Abstractions;

namespace codecrafters_redis.Tests;

public class EventBusTests
{
    [Fact]
    public async Task PublishInvokesSubscribersAndUnsubscribeStopsDelivery()
    {
        var bus = new SimpleEventBus(NullLogger<SimpleEventBus>.Instance);
        var received = new List<object>();
        Task Handler(object value)
        {
            received.Add(value);
            return Task.CompletedTask;
        }

        bus.Subscribe(Handler);
        await bus.PublishAsync("first");
        bus.Unsubscribe(Handler);
        await bus.PublishAsync("second");

        Assert.Equal(new object[] { "first" }, received);
        Assert.Equal(0, bus.SubscriberCount);
    }

    [Fact]
    public async Task SubscriberFailureDoesNotPreventOtherSubscribers()
    {
        var bus = new SimpleEventBus(NullLogger<SimpleEventBus>.Instance);
        var received = false;
        bus.Subscribe(_ => throw new InvalidOperationException("test failure"));
        bus.Subscribe(_ =>
        {
            received = true;
            return Task.CompletedTask;
        });

        await bus.PublishAsync("event");

        Assert.True(received);
    }

    [Fact]
    public async Task SubscriptionChangesDuringPublishApplyToNextEvent()
    {
        var bus = new SimpleEventBus(NullLogger<SimpleEventBus>.Instance);
        var deliveries = 0;
        Task Second(object _) { deliveries++; return Task.CompletedTask; }
        bus.Subscribe(_ =>
        {
            bus.Unsubscribe(Second);
            return Task.CompletedTask;
        });
        bus.Subscribe(Second);

        await bus.PublishAsync("first");
        await bus.PublishAsync("second");

        Assert.Equal(1, deliveries);
    }
}
