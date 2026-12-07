using codecrafters_redis.src.Application;
using codecrafters_redis.src.Commands.Abstractions;
using codecrafters_redis.src.Protocol;
using codecrafters_redis.src.Storage;
using Microsoft.Extensions.Logging;
using System.Text;

namespace codecrafters_redis.src.Commands.Handlers;

public class KeysCommandHandler(IInMemoryStorage memoryStorage, ILogger<KeysCommandHandler> logger) : CommandHandlerBase<KeysCommand>
{
    public override Task<string> HandleAsync(KeysCommand command, CommandExecutionContext context)
    {
        var allKeys = memoryStorage.GetAllKeys();
        var pattern = command.Pattern ?? "*";
        var matchingKeys = allKeys.Where(key => MatchesPattern(pattern, key));
        var respResult = RespFormatter.Array(matchingKeys
                        .Select(key => RespFormatter.BulkString(key))
                        .ToArray());
        return Task.FromResult(respResult);
    }

    private static bool MatchesPattern(string pattern, string key)
    {
        var patternBytes = Encoding.UTF8.GetBytes(pattern);
        var keyBytes = Encoding.UTF8.GetBytes(key);
        var matches = new bool[keyBytes.Length + 1];
        var next = new bool[matches.Length];
        var characterSetBuffer = new bool[256];
        matches[0] = true;

        for (int i = 0; i < patternBytes.Length; i++)
        {
            byte token = patternBytes[i];
            if (token == '*')
            {
                next[0] = matches[0];
                for (int j = 1; j < next.Length; j++)
                    next[j] = matches[j] || next[j - 1];
            }
            else
            {
                next[0] = false;
                bool[]? characterSet = null;
                bool negate = false;
                bool wildcard = token == '?';
                if (token == '[')
                {
                    characterSet = characterSetBuffer;
                    Array.Clear(characterSet);
                    i++;
                    if (i < patternBytes.Length && patternBytes[i] == '^')
                    {
                        negate = true;
                        i++;
                    }
                    while (i < patternBytes.Length && patternBytes[i] != ']')
                    {
                        if (patternBytes[i] == '\\' && i + 1 < patternBytes.Length)
                            characterSet[patternBytes[++i]] = true;
                        else if (i + 2 < patternBytes.Length && patternBytes[i + 1] == '-')
                        {
                            int start = Math.Min(patternBytes[i], patternBytes[i + 2]);
                            int end = Math.Max(patternBytes[i], patternBytes[i + 2]);
                            for (int value = start; value <= end; value++)
                                characterSet[value] = true;
                            i += 2;
                        }
                        else
                            characterSet[patternBytes[i]] = true;
                        i++;
                    }
                }
                else if (token == '\\' && i + 1 < patternBytes.Length)
                {
                    token = patternBytes[++i];
                }

                for (int j = 1; j < next.Length; j++)
                {
                    bool characterMatches = characterSet != null
                        ? characterSet[keyBytes[j - 1]] != negate
                        : wildcard || token == keyBytes[j - 1];
                    next[j] = matches[j - 1] && characterMatches;
                }
            }
            (matches, next) = (next, matches);
        }
        return matches[keyBytes.Length];
    }
}
