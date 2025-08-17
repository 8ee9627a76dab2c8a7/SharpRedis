namespace codecrafters_redis.src.Commands;

public interface ICommandProcessor
{
    Task<object> ProcessAsync(ICommand command);
    void RegisterHandler<TCommand, THandler>()
        where TCommand : ICommand
        where THandler : class, ICommandHandler<TCommand>;
}
