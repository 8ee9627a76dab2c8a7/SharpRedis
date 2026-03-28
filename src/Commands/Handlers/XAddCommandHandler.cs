using codecrafters_redis.src.Application;
using codecrafters_redis.src.Commands.Abstractions;
using codecrafters_redis.src.Protocol;
using codecrafters_redis.src.Storage;
using codecrafters_redis.src.Storage.Stream;
using Microsoft.Extensions.Logging;
using System.Collections.Immutable;

namespace codecrafters_redis.src.Commands.Handlers;

public class XAddCommandHandler(
    IInMemoryStorage database, 
    ILogger<XAddCommandHandler> logger) : ICommandHandler<XAddCommand>
{
    private const string ZeroIdError = "The ID specified in XADD must be greater than 0-0";
    private const string InvalidIdError = "The ID specified in XADD is equal or smaller than the target stream top item";

    public Task<string> HandleAsync(XAddCommand command, CommandExecutionContext context)
    {
        logger.LogInformation("Handling XADD command for stream '{StreamKey}' with entry ID '{EntryId}'", command.StreamKey, command.EntryId);
        logger.LogInformation("Handling XADD command with key-values pair '{FieldValues}'", command.FieldValues);

        var fieldValues = command.FieldValues;

        var fields = new Dictionary<string, string>();
        for(int i=0; i< fieldValues.Count; i += 2)
        {
            var field = fieldValues[i];
            var value = fieldValues[i + 1];
            fields[field] = value;
        }

        var stream = database.GetOrCreateStream(command.StreamKey);

        var entryId = StreamEntryId.Create(command.EntryId, stream.LastEntryId);
        if (entryId == StreamEntryId.Zero)
            return Task.FromResult(RespFormatter.Error($"ERR {ZeroIdError}"));

        bool appended = stream.TryAddEntry(entryId, fields.ToImmutableDictionary());

        if (! appended)
            return Task.FromResult(RespFormatter.Error($"ERR {InvalidIdError}"));

        return Task.FromResult(RespFormatter.BulkString(entryId.ToString()));
    }

    public Task<string> HandleAsync(ICommand command, CommandExecutionContext context)
    => HandleAsync((XAddCommand)command, context);
}
