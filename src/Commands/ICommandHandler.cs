namespace codecrafters_redis.src.Commands;

public interface ICommandHandler<in TCommand> where TCommand : ICommand
{
    Task<string> HandleAsync(TCommand command);
}
