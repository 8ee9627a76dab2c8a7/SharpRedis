using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;

namespace codecrafters_redis.src.Protocol
{
    public static class RespFormatter
    {
        public const string NullArray = "*-1\r\n";
        
        public static string SimpleString(string value) => $"+{value}\r\n";

        public static string Integer(int value) => $":{value}\r\n";

        public static string Error(string message) => $"-{message}\r\n";

        public static string BulkString(string value)
        {
            if (value == null)
                return "$-1\r\n";

            return $"${Encoding.UTF8.GetByteCount(value)}\r\n{value}\r\n";
        }

        public static string BulkString<TKey, TValue>(IDictionary<TKey, TValue> dictionary)
        {
            if (dictionary == null)
                throw new ArgumentNullException(nameof(dictionary));

            var items = string.Join("\r\n", dictionary.Select(kvp => $"{kvp.Key}:{kvp.Value}"));

            return BulkString(items);
        }

        public static string Array(params string[] elements)
        {
            return string.Concat(elements.Prepend($"*{elements.Length}\r\n"));
        }

        public static string FormatCommand(params string[] args)
        {
            string[] bulkStrings = args.Select(arg => BulkString(arg)).ToArray();

            return Array(bulkStrings);
        }
    }
}
