using codecrafters_redis.src.Commands;
using Microsoft.Extensions.Logging;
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
        private readonly ILoggerFactory _loggerFactory;

        public ClientHandlerFactory(
            IRedisCommandService commandService,
            RdbService rdbService,
            CommandContextFactory contextFactory,
            ILoggerFactory loggerFactory)
        {
            _loggerFactory = loggerFactory;
            _commandService = commandService;
            _rdbService = rdbService;
            _contextFactory = contextFactory;
        }

        public ClientHandler CreateClientHandler()
        {
            return new ClientHandler(
                _commandService, 
                _rdbService, 
                _contextFactory, 
                _loggerFactory.CreateLogger<ClientHandler>());
        }
    }
}
