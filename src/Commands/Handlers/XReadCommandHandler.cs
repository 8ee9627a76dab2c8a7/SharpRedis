using codecrafters_redis.src.Application;
using codecrafters_redis.src.Commands;
using codecrafters_redis.src.Commands.Abstractions;
using codecrafters_redis.src.Protocol;
using codecrafters_redis.src.Storage;
using codecrafters_redis.src.Storage.Stream;
using Microsoft.Extensions.Logging;

public class XReadCommandHandler(
    IInMemoryStorage database,
    ILogger<XReadCommandHandler> logger
    ) : CommandHandlerBase<XReadCommand>
{
    public override Task<string> HandleAsync(XReadCommand command, CommandExecutionContext context)
    {
        var stream = database.GetOrCreateStream(command.StreamKey!);
        var startId = command.StartId ?? "-";

        var parsedStartId = StreamEntryId.Parse(startId);

        var entries = stream.GetEntriesAfter(parsedStartId);

        return Task.FromResult(
            RespFormatter.Array(
                RespFormatter.Array(
                    // streamkey
                    RespFormatter.BulkString(command.StreamKey!),
                    RespFormatter.Array(
                        entries.Select(entry =>
                            RespFormatter.Array(
                                RespFormatter.BulkString(entry.Key.ToString()),
                                RespFormatter.Array(
                                    entry.Value.SelectMany(splatted => new[]
                                    {
                                        RespFormatter.BulkString(splatted.Key),
                                        RespFormatter.BulkString(splatted.Value)

                                    }).ToArray()
                                )
                            )
                        ).ToArray()

                    )
                )
        ));
    }
}