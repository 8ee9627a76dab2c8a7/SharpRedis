using codecrafters_redis.src.Commands;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace codecrafters_redis.src.Services.factories
{
    public class ClientHandlerFactory
    {
        private readonly IRedisCommandService _commandService;
        private readonly RdbService _rdbService;
        private readonly CommandContextFactory _contextFactory;

        public ClientHandlerFactory(
            IRedisCommandService commandService,
            RdbService rdbService,
            CommandContextFactory contextFactory)
        {
            _commandService = commandService;
            _rdbService = rdbService;
            _contextFactory = contextFactory;
        }

        public ClientHandler CreateClientHandler()
        {
            return new ClientHandler(_commandService, _rdbService, _contextFactory);
        }
    }
}
