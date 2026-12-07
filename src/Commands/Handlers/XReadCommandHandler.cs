using codecrafters_redis.src.Application;
using codecrafters_redis.src.Commands;
using codecrafters_redis.src.Commands.Abstractions;
using codecrafters_redis.src.Protocol;
using codecrafters_redis.src.Storage;
using codecrafters_redis.src.Storage.Stream;
using Microsoft.Extensions.Logging;

namespace codecrafters_redis.src.Commands.Handlers;

public class XReadCommandHandler(
    IInMemoryStorage database,
    ILogger<XReadCommandHandler> logger
    ) : CommandHandlerBase<XReadCommand>
{
    public override Task<string> HandleAsync(XReadCommand command, CommandExecutionContext context)
    {
        return Task.FromResult(
            RespFormatter.Array(
               command.Streams.Select(req =>
               {
                   var stream = database.GetOrCreateStream(req.StreamKey!);

                   var parsedId = StreamEntryId.Create(req.StartId);

                   var entries = stream.GetEntriesAfter(parsedId);

                   return RespFormatter.Array(
                       RespFormatter.BulkString(req.StreamKey!),
                       RespFormatter.Array(
                           entries.Select(entry => RespFormatter.Array(
                               RespFormatter.BulkString(entry.Key.ToString()),
                               RespFormatter.Array(
                                   entry.Value.SelectMany(splatedFields => new[] {
                                       RespFormatter.BulkString(splatedFields.Key),
                                       RespFormatter.BulkString(splatedFields.Value)
                                   }).ToArray()
                               )
                           )).ToArray()
                       )
                   );
               }).ToArray()
            )
        );
    }
}