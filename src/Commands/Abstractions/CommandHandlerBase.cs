using codecrafters_redis.src.Application;

namespace codecrafters_redis.src.Commands.Abstractions;

public abstract class CommandHandlerBase<TCommand> : ICommandHandler<TCommand>
    where TCommand : ICommand
{
    public Task<string> HandleAsync(ICommand command, CommandExecutionContext context)
        => HandleAsync((TCommand)command, context);

    public abstract Task<string> HandleAsync(TCommand command, CommandExecutionContext context);
}
