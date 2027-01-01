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
    public async override Task<string> HandleAsync(XReadCommand command, CommandExecutionContext context)
    {
        using var timeout = new CancellationTokenSource();
        if (command.BlockMs > 0)
            timeout.CancelAfter(command.BlockMs.Value);

        while (true)
        {
            var results = new List<string>(command.Streams.Count);
            var signals = new List<Task>(command.Streams.Count);

            foreach (var req in command.Streams)
            {
                var stream = database.GetOrCreateStream(req.StreamKey!);
                var parsedId = StreamEntryId.Create(req.StartId);

                signals.Add(stream.NextEntry);
                
                var entries = stream.GetEntriesAfter(parsedId);

                if (entries.Count == 0)
                    continue;

                results.Add(FormatStream(req.StreamKey!, entries));
            }

            if (results.Count > 0)
                return RespFormatter.Array(results.ToArray());

            if (!command.IsBlocking)
                return RespFormatter.NullArray;

            try
            {
                await Task.WhenAny(signals).WaitAsync(timeout.Token);
            }
            catch (OperationCanceledException)
            {
                return RespFormatter.NullArray;
            }
        }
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
