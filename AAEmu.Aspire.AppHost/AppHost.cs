using System.Net.Sockets;

var builder = DistributedApplication.CreateBuilder(args);

var mySql = builder
    .AddMySql("db")
    .WithImageTag("8.0")
    .WithLifetime(ContainerLifetime.Persistent)
    .WithDataVolume();

// The servers create and initialize their configured databases, updates and examples on startup.
var mySqlLoginDb = mySql.AddDatabase("aaemu-login", "aaemu_login_35aac");
var mySqlGameDb = mySql.AddDatabase("aaemu-game", "aaemu_game_35aac");

var loginServer = builder.AddDotnetProject("login-server", "../AAEmu.Login/AAEmu.Login.csproj")
    .WithEndpoint(name: "login-public", port: 1337, targetPort: 1337, isProxied: false, protocol: ProtocolType.Tcp,
        isExternal: true)
    .WithEndpoint(name: "login-internal", port: 1334, targetPort: 1334, isProxied: false, protocol: ProtocolType.Tcp,
        isExternal: false)
    .WithEndpoint(name: "http-internal", scheme: "http", isExternal: false)
    .WithHttpHealthCheck("/health/ready", endpointName: "http-internal")
    .WithEnvironment("DOTNET_SYSTEM_GLOBALIZATION_INVARIANT", "1")
    .WithEnvironment("Connections__MySQLProvider__Database", mySqlLoginDb.Resource.DatabaseName)
    .WithEnvironment("Connections__MySQLProvider__Host", mySql.Resource.PrimaryEndpoint.Property(EndpointProperty.Host))
    .WithEnvironment("Connections__MySQLProvider__Port", mySql.Resource.PrimaryEndpoint.Property(EndpointProperty.Port))
    .WithEnvironment("Connections__MySQLProvider__User", "root")
    .WithEnvironment("Connections__MySQLProvider__Password", mySql.Resource.PasswordParameter)
    .WithEnvironment("Connections__AutoApplyUpdates", "true")
    .WithEnvironment("GameServers__0__ID", "1")
    .WithEnvironment("GameServers__0__Name", "AAEmu.Game")
    .WithEnvironment("GameServers__0__Host", "127.0.0.1")
    .WithEnvironment("GameServers__0__Port", "1339")
    .WithReference(mySqlLoginDb)
    .WaitFor(mySqlLoginDb)
    .WithOtlpExporter();

var gameServer = builder.AddDotnetProject("game-server", "../AAEmu.Game/AAEmu.Game.csproj")
    .WithEndpoint(name: "game-public", port: 1339, targetPort: 1339, isProxied: false, protocol: ProtocolType.Tcp,
        isExternal: true)
    .WithEndpoint(name: "game-stream-public", port: 1350, targetPort: 1350, isProxied: false,
        protocol: ProtocolType.Tcp, isExternal: true)
    .WithEnvironment("Connections__MySQLProvider__Database", mySqlGameDb.Resource.DatabaseName)
    .WithEnvironment("Connections__MySQLProvider__Host", mySql.Resource.PrimaryEndpoint.Property(EndpointProperty.Host))
    .WithEnvironment("Connections__MySQLProvider__Port", mySql.Resource.PrimaryEndpoint.Property(EndpointProperty.Port))
    .WithEnvironment("Connections__MySQLProvider__User", "root")
    .WithEnvironment("Connections__MySQLProvider__Password", mySql.Resource.PasswordParameter)
    .WithEnvironment("Connections__AutoApplyUpdates", "true")
    .WithEnvironment("LoginNetwork__Host", loginServer.GetEndpoint("login-internal").Property(EndpointProperty.Host))
    .WithEnvironment("LoginNetwork__Port", loginServer.GetEndpoint("login-internal").Property(EndpointProperty.Port))
    .WithReference(mySqlGameDb)
    .WithReference(loginServer)
    .WaitFor(mySqlGameDb)
    .WaitFor(loginServer)
    .WithOtlpExporter();

builder.Build().Run();
