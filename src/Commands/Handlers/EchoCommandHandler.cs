using codecrafters_redis.src.Application;
using codecrafters_redis.src.Commands.Abstractions;
using codecrafters_redis.src.Protocol;
using Microsoft.Extensions.Logging;

namespace codecrafters_redis.src.Commands.Handlers;

public class EchoCommandHandler : CommandHandlerBase<EchoCommand>
{
    private readonly ILogger<EchoCommandHandler> _logger;

    public EchoCommandHandler(ILogger<EchoCommandHandler> logger)
    {
        _logger = logger;
    }

    public override Task<string> HandleAsync(EchoCommand command, CommandExecutionContext context)
    {
        _logger.LogDebug(
            "ECHO - Message: {Message}, Connection: {ConnectionId}, IsFromClient: {IsFromClient}, RemoteEndpoint: {RemoteEndpoint}",
            command.Message,
            context.ConnectionId,
            context.IsFromClient,
            context.RemoteEndPoint);

        if (string.IsNullOrEmpty(command.Message))
            return Task.FromResult(RespFormatter.Error("ERR wrong number of arguments for 'echo' command"));
        return Task.FromResult(RespFormatter.BulkString(command.Message));
    }


}
