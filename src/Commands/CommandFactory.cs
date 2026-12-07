using codecrafters_redis.src.Commands.Abstractions;

namespace codecrafters_redis.src.Commands
{
    public class CommandFactory : ICommandFactory
    {
        public ICommand CreateCommand(string commandName, List<string> args)
        {
            return commandName switch
            {
                "PING" => new PingCommand { Message = args.ElementAtOrDefault(0) },
                "SET" => new SetCommand
                {
                    Key = args.ElementAtOrDefault(0) ?? "",
                    Value = args.ElementAtOrDefault(1) ?? "",
                    ExpiryMs = ParseExpiry(args)
                },
                "GET" => new GetCommand { Key = args.ElementAtOrDefault(0) ?? "" },
                "ECHO" => new EchoCommand { Message = args.ElementAtOrDefault(0) ?? "" },
                "INFO" => new InfoCommand { Section = args.ElementAtOrDefault(0) ?? "" },
                "REPLICAOF" => new ReplicaOfCommand
                {
                    MasterHost = args.ElementAtOrDefault(0) ?? "",
                    MasterPort = args.ElementAtOrDefault(1) ?? ""
                },
                "REPLCONF" => new ReplConfCommand
                {
                    SubCommand = args.ElementAtOrDefault(0) ?? "",
                    Value = args.ElementAtOrDefault(1) ?? ""
                },
                "PSYNC" => new PsyncCommand
                {
                    ReplicationId = args.ElementAtOrDefault(0) ?? "",
                    Offset = ParseOffset(args.ElementAtOrDefault(1))
                },

                "WAIT" => new WaitCommand
                {
                    NumOfReplicas = args.Count > 0 && int.TryParse(args[0], out int replicas) ? replicas : 0,
                    TimeOut = args.Count > 1 && int.TryParse(args[1], out int timeout) ? timeout : 0
                },
                "CONFIG" => new ConfigGetCommand
                {
                    SubCommand = args.ElementAtOrDefault(0) ?? "",
                    Parameter = args.ElementAtOrDefault(1) ?? ""
                },
                "KEYS" => new KeysCommand
                {
                    Pattern = args.ElementAtOrDefault(0) ?? "*"
                },
                "TYPE" => new TypeCommand
                {
                    Key = args.ElementAtOrDefault(0) ?? ""
                },
                "XADD" => new XAddCommand
                {
                    StreamKey = args.ElementAtOrDefault(0) ?? "",
                    EntryId = args.ElementAtOrDefault(1) ?? "*",
                    FieldValues = args.Skip(2).ToList()
                },
                "XRANGE" => new XRangeCommand
                {
                    StreamReadRequest = new StreamReadRequest(args.ElementAtOrDefault(0) ?? "", args.ElementAtOrDefault(1) ?? "-"),
                    EndId = args.ElementAtOrDefault(2) ?? "+",
                    Count = args.Count > 3 && int.TryParse(args[3], out int count) ? count : (int?)null
                },
                XReadCommand.Name => ParseXRead(args),
                _ => throw new ArgumentException($"Unknown command: {commandName}")
            };
        }

        private static TimeSpan? ParseExpiry(List<string> args)
        {
            for (int i = 0; i < args.Count - 1; i++)
            {
                if (args[i].Equals("PX", StringComparison.OrdinalIgnoreCase) &&
                    int.TryParse(args[i + 1], out var milliseconds))
                {
                    return TimeSpan.FromMilliseconds(milliseconds);
                }
            }
            return null;
        }

        private static long ParseOffset(string? offsetStr)
        {
            return offsetStr != null && long.TryParse(offsetStr, out long offset) ? offset : -1;
        }

        private static XReadCommand ParseXRead(List<string> args)
        {
            int? count = null;
            int? blockMs = null;

            int i = 0;
            while (i < args.Count)
            {
                var token = args[i];
                if (token.Equals("COUNT", StringComparison.OrdinalIgnoreCase) && i + 1 < args.Count)
                {
                    count = int.TryParse(args[i + 1], out var c) ? c : null;
                    i += 2;
                }
                else if (token.Equals("BLOCK", StringComparison.OrdinalIgnoreCase) && i + 1 < args.Count)
                {
                    blockMs = int.TryParse(args[i + 1], out var b) ? b : null;
                    i += 2;
                }
                else
                {
                    break;
                }
            }

            var remaining = args.Skip(i).ToList();

            return new XReadCommand
            {
                Streams = ParseStreams(remaining),
                Count = count,
                BlockMs = blockMs
            };
        }

        private static IReadOnlyList<StreamReadRequest> ParseStreams(List<string> args)
        {
            int streamsIndex = args.FindIndex(a =>
                a.Equals("STREAMS", StringComparison.OrdinalIgnoreCase));

            if (streamsIndex < 0)
                throw new ArgumentException("XREAD: missing STREAMS keyword");

            var afterStreams = args.Skip(streamsIndex + 1).ToList();

            if (afterStreams.Count == 0 || afterStreams.Count % 2 != 0)
                throw new ArgumentException("XREAD: unbalanced list of streams and ids");

            int n = afterStreams.Count / 2;

            var keys = afterStreams.Take(n);
            var ids = afterStreams.Skip(n);

            return keys.Zip(ids, (key, id) => new StreamReadRequest(key, id)).ToList();
        }
    }
}
