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
        public bool TryParseRESP(ref ReadOnlySequence<byte> buffer, out List<string> commands)
        {
            commands = new List<string>();

            if (!TryReadLine(ref buffer, out var firstLine)) return false;

            var firstLineString = Encoding.ASCII.GetString(firstLine.ToArray()).TrimEnd('\r', '\n');

            if (firstLineString.StartsWith("*"))
            {
                int numberOfCommands = int.Parse(firstLineString.Substring(1));
                for (int i = 0; i < numberOfCommands; i++)
                {
                    if (!TryReadLine(ref buffer, out var lengthLine)) return false;
                    var lengthString = Encoding.ASCII.GetString(lengthLine.ToArray()).TrimEnd('\r', '\n');
                    if (!lengthString.StartsWith("$")) return false;

                    int argumentLength = int.Parse(lengthString.Substring(1));

                    if (!TryReadLine(ref buffer, out var argumentLine)) return false;
                    var argumentString = Encoding.ASCII.GetString(argumentLine.ToArray()).TrimEnd('\r', '\n');
                    commands.Add(argumentString); // Add only the argument
                }

                return true;
            }

            else if (firstLineString.StartsWith("+"))
            {
                string value = firstLineString.Substring(1);
                commands.Add(value);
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
