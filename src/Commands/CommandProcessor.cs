using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace codecrafters_redis.src.Commands;

public class CommandProcessor : ICommandProcessor
{
    private readonly IServiceProvider _serviceProvider;
    private readonly ILogger<CommandProcessor> _logger;
    private readonly Dictionary<string, Type> _commandHandlerTypes = new();

    public CommandProcessor(
        IServiceProvider serviceProvider,
        ILogger<CommandProcessor> logger)
    {
        _serviceProvider = serviceProvider;
        Console.WriteLine($"[DEBUG] CommandProcessor constructor - ServiceProvider is null: {serviceProvider == null}");
        _logger = logger;
    }

    public async Task<object> ProcessAsync(ICommand command)
    {
        try
        {
            _logger.LogDebug("Processing command: {CommandType}", command.CommandType);

            var handlerType = typeof(ICommandHandler<>).MakeGenericType(command.GetType());
            var getKeyedServiceMethod = typeof(ServiceProviderKeyedServiceExtensions)
                            .GetMethod("GetKeyedService", new[] { typeof(IServiceProvider), typeof(object) })!
                            .MakeGenericMethod(handlerType);

            var handler = getKeyedServiceMethod.Invoke(null, new object[] { _serviceProvider, command.CommandType });

            if (handler == null)
            {
                _logger.LogWarning("No handler found for command: {CommandType}", command.CommandType);
                throw new InvalidOperationException($"No handler registered for command: {command.CommandType}");
            }
            var method = handlerType.GetMethod("HandleAsync");
            var task = (Task<object>)method!.Invoke(handler, new object[] { command })!;

            var result = await task;
            _logger.LogDebug("Command {CommandType} processed successfully", command.CommandType);

            return result;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error processing command: {CommandType}", command.CommandType);
            throw;
        }
    }

    public void RegisterHandler<TCommand, THandler>()
        where TCommand : ICommand
        where THandler : class, ICommandHandler<TCommand>
    {
        var commandType = Activator.CreateInstance<TCommand>().CommandType;
        _commandHandlerTypes[commandType] = typeof(THandler);
        _logger.LogDebug("Registered handler {HandlerType} for command {CommandType}",
            typeof(THandler).Name, commandType);
    }
}