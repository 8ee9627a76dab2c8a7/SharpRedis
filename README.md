[![progress-banner](https://backend.codecrafters.io/progress/redis/3b235848-8045-416d-b219-c18549ef7e81)](https://app.codecrafters.io/users/codecrafters-bot?r=2qF)

# SharpRedis

SharpRedis is a Redis-compatible server implemented in C# for the
[CodeCrafters Build Your Own Redis challenge](https://codecrafters.io/challenges/redis).

## Requirements

- .NET 9 SDK

The application targets `net9.0`, matching the `dotnet-9.0` CodeCrafters language pack.

## Run the server

From the repository root, start the server on its default port, `6379`:

```sh
./spawn_redis_server.sh
```

The launcher delegates to `dotnet run --project . --configuration Release` and
passes command-line arguments through. For example, to choose another port:

```sh
./spawn_redis_server.sh -- --port 6380
```

The server also accepts `--replicaof <host> <port>`, `--dir <path>`, and
`--dbfilename <name>`. To run it without the launcher, use:

```sh
dotnet run --project . --configuration Release -- --port 6380
```

## Build and test

The solution includes the server and its test project. The following commands
match the restore, build, and test steps in `.github/workflows/ci.yml`:

```sh
dotnet restore codecrafters-redis.sln
dotnet build codecrafters-redis.sln --configuration Release --no-restore
dotnet test codecrafters-redis.sln --configuration Release --no-build --verbosity normal
```

## Project layout

- `Program.cs` wires up the server, storage, replication services, and command handlers.
- `src/Server/RedisServer.cs` hosts the server; protocol and command implementations live under `src/`.
- `tests/codecrafters-redis.Tests/` contains the test project.
- `spawn_redis_server.sh` is the CodeCrafters launcher; leave it unchanged because the platform uses it to run submissions.
