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
        private readonly RdbService _rdbService;
        private readonly ILoggerFactory _loggerFactory;

        public ClientHandlerFactory(
            RdbService rdbService,
            ILoggerFactory loggerFactory)
        {
            _loggerFactory = loggerFactory;
            _rdbService = rdbService;
        }

        public ClientHandler CreateClientHandler()
        {
            return new ClientHandler(
                _rdbService, 
                _loggerFactory.CreateLogger<ClientHandler>());
        }
    }
}
