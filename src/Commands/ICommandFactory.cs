namespace codecrafters_redis.src.Commands;

public interface ICommandFactory
{
   object CreateCommand(string commandType, List<string> args, CommandContext context);
}