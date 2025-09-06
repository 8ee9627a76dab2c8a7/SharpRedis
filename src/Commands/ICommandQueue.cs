using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace codecrafters_redis.src.Commands
{
    public interface ICommandQueue
    {
        Task EnqueueBatchAsync(IEnumerable<CommandWithContext> commands, CancellationToken cancellationToken);
        Task<List<CommandWithContext>> DequeueBatchAsync(CancellationToken cancellationToken);
    }
}
