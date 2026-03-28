using codecrafters_redis.src.Application;
using codecrafters_redis.src.Commands.Abstractions;
using codecrafters_redis.src.Protocol;
using codecrafters_redis.src.Storage;
using codecrafters_redis.src.Storage.Stream;
using Microsoft.Extensions.Logging;

namespace codecrafters_redis.src.Commands.Handlers;

public class XRangeCommandHandler(
    IInMemoryStorage database, 
    ILogger<XRangeCommandHandler> logger) : ICommandHandler<XRangeCommand>
{
    public Task<string> HandleAsync(XRangeCommand command, CommandExecutionContext context)
    {
        var stream = database.GetOrCreateStream(command.StreamKey!);
        var startId = command.StartId ?? "-";
        var endId = command.EndId ?? "+";

       var parsedStartId =  StreamEntryId.Create(startId);
       var parsedEndId = StreamEntryId.Create(endId, parsedStartId);

        var entries = stream.GetEntriesInRange(parsedStartId, parsedEndId);

        return Task.FromResult(RespFormatter.Array(
            entries.Select(entry => RespFormatter.Array(
                RespFormatter.BulkString(entry.Key.ToString()),
                RespFormatter.Array(
                    entry.Value.SelectMany(splatedFields => new[] { 
                        RespFormatter.BulkString(splatedFields.Key), 
                        RespFormatter.BulkString(splatedFields.Value) 
                    }).ToArray()
                )
            )).ToArray()
        ));
    }
    
    public Task<string> HandleAsync(ICommand command, CommandExecutionContext context)
    => HandleAsync((XRangeCommand)command, context);
}
