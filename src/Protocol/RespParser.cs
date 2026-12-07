using System;
using System.Buffers;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace codecrafters_redis.src.Protocol
{
    public class RespParser
    {
        public bool TryParseRESP(
            ref ReadOnlySequence<byte> buffer, 
            out List<string> commands,
            out int bytesConsumed)
        {
            commands = new List<string>();
            bytesConsumed = 0;
 
            long startLength = buffer.Length;
            var remaining = buffer;

            if (!TryReadLine(ref remaining, out var firstLine))
            {
                return false;                
            }

            var firstLineString = Encoding.ASCII.GetString(firstLine.ToArray()).TrimEnd('\r', '\n');

            if (firstLineString.StartsWith("*"))
            {
                // permet de valider que le format est correct et d'obtenir le nombre de commandes à lire
                if (! int.TryParse(firstLineString.AsSpan(1), out int numberOfCommands)
                    || numberOfCommands < 0
                    || numberOfCommands > 10000)
                {
                    return false;
                }


                for (int i = 0; i < numberOfCommands; i++)
                {
                    if (!TryReadLine(ref remaining, out var lengthLine))
                    {
                        commands.Clear();
                        return false;
                    }
                    var lengthString = Encoding.ASCII.GetString(lengthLine.ToArray()).TrimEnd('\r', '\n');
                    if (!lengthString.StartsWith("$"))
                    {
                        commands.Clear();
                        return false;
                    }

                    if (!int.TryParse(lengthString.AsSpan(1), out int argumentLength)
                    || argumentLength < 0
                    || argumentLength > 10000)
                    {
                        commands.Clear();
                        return false;
                    }

                    if (remaining.Length < argumentLength + 2)
                    {
                        commands.Clear();
                        return false;
                    }
                    var argument = remaining.Slice(0, argumentLength);
                    var terminator = remaining.Slice(argumentLength, 2).ToArray();
                    if (terminator[0] != '\r' || terminator[1] != '\n')
                    {
                        commands.Clear();
                        return false;
                    }
                    commands.Add(Encoding.UTF8.GetString(argument.ToArray()));
                    remaining = remaining.Slice(argumentLength + 2);
                }
                buffer = remaining;
                bytesConsumed = (int)(startLength - remaining.Length);
                return true;
            }

            else if (firstLineString.StartsWith("+"))
            {
                string value = firstLineString.Substring(1);
                commands.Add(value);
                buffer = remaining;
                bytesConsumed = (int)(startLength - remaining.Length);
                return true;
            }
            return false;
        }

        private bool TryReadLine(ref ReadOnlySequence<byte> buffer, out ReadOnlySequence<byte> line)
        {
            var position = buffer.PositionOf((byte)'\n');

            if (position == null)
            {
                line = default;
                return false;
            }

            line = buffer.Slice(0, position.Value);
            buffer = buffer.Slice(buffer.GetPosition(1, position.Value));
            return true;
        }
    }
}
