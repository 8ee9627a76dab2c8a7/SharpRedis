using codecrafters_redis.src.Protocol;
using Microsoft.Extensions.Logging;

namespace codecrafters_redis.src.Commands.Handlers
{
    public class PingCommandHandler : ICommandHandler<PingCommand>
    {
        private readonly ILogger<PingCommandHandler> _logger;

        public PingCommandHandler(ILogger<PingCommandHandler> logger)
        {
            _logger = logger;
        }

        public Task<string> HandleAsync(PingCommand command)
        {
            _logger.LogDebug("Processing PING command with message: {Message}", command.Message);

            var response = string.IsNullOrEmpty(command.Message) ? "PONG" : command.Message;
            var respResponse = RespFormatter.SimpleString(response);

            _logger.LogDebug("PING response: {Response}", respResponse);

            return Task.FromResult(respResponse);
        }
    }
}