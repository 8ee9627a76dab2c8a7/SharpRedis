namespace codecrafters_redis.src.Commands;

public interface ICommandFactory
{
    ICommand CreateCommand(string commandType, string[] args);
    ICommand CreateCommand(string commandType, string[] args, CommandContext context);
}
