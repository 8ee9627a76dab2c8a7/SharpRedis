using codecrafters_redis.src.Application;
using codecrafters_redis.src.Commands;
using codecrafters_redis.src.Commands.Abstractions;
using codecrafters_redis.src.Protocol;
using codecrafters_redis.src.Storage;
using codecrafters_redis.src.Storage.Stream;
using Microsoft.Extensions.Logging;
using System.Collections.Immutable;

namespace codecrafters_redis.src.Commands.Handlers;

public class XReadCommandHandler(
    IInMemoryStorage database,
    ILogger<XReadCommandHandler> logger
    ) : CommandHandlerBase<XReadCommand>
{
    public override Task<string> HandleAsync(XReadCommand command, CommandExecutionContext context)
    {
        var results = new List<string>(command.Streams.Count);

        foreach (var req in command.Streams)
        {
            var stream = database.GetOrCreateStream(req.StreamKey!);
            var parsedId = StreamEntryId.Create(req.StartId);
            var entries = stream.GetEntriesAfter(parsedId);

            if (entries.Count == 0)
                continue;

            results.Add(FormatStream(req.StreamKey!, entries));
        }

        return Task.FromResult(results.Count == 0
            ? RespFormatter.NullArray
            : RespFormatter.Array(results.ToArray()));
    }

    private static string FormatStream(
        string key,
        List<KeyValuePair<StreamEntryId, ImmutableDictionary<string, string>>> entries)
    {
        return RespFormatter.Array(
            RespFormatter.BulkString(key),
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
    }
}
