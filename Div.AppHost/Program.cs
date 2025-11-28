using System.IO;

var builder = DistributedApplication.CreateBuilder(args);

#region Configuration

var dbPassword = builder.AddParameter("PostgresPassword", secret: true);
var keyCloakAdminUserName = builder.AddParameter("KeycloakUsername", secret: true);
var keyCloakAdminPassword = builder.AddParameter("KeycloakPassword", secret: true);
var pgPort = int.Parse(builder.Configuration["Parameters:PostgresPort"]!);
var keycloakPort = int.Parse(builder.Configuration["Parameters:KeycloakPort"]!);
var minioApiPort = int.Parse(builder.Configuration["Parameters:MinioApiPort"]!);
var minioUIPort = int.Parse(builder.Configuration["Parameters:MinioUIPort"]!);
var kafkaPort = int.Parse(builder.Configuration["Parameters:KafkaPort"]!);
var keycloakRealmPath = Path.Combine(AppContext.BaseDirectory, "KeycloakRealms");

#endregion

#region Components Setting

var postgres = builder.AddPostgres("postgres", port: pgPort, password: dbPassword)
    .WithLifetime(ContainerLifetime.Session);

var identityDb = postgres.AddDatabase("identity-db");
var notificationsDb = postgres.AddDatabase("notifications-db");
var filesDb = postgres.AddDatabase("files-db");

var kafka = builder.AddKafka("kafka", port: kafkaPort)
    .WithKafkaUI(containerName: "kafka-ui")
    .WithLifetime(ContainerLifetime.Session);

var redis = builder.AddRedis("redis")
    .WithLifetime(ContainerLifetime.Session);

var keycloak = builder.AddKeycloak("keycloak", keycloakPort, adminUsername: keyCloakAdminUserName, adminPassword: keyCloakAdminPassword)
    .WithRealmImport(keycloakRealmPath)
    .WithReference(identityDb)
    .WithEnvironment("KC_DB", "postgres")
    .WithEnvironment("KC_DB_URL", "jdbc:postgresql://postgres:5432/identity-db")
    .WithEnvironment("KC_DB_USERNAME", "postgres")
    .WithEnvironment("KC_DB_PASSWORD", dbPassword)
    .WithLifetime(ContainerLifetime.Session);

var minio = builder.AddMinIO("minio")
    .WithEndpoint(port: minioApiPort, targetPort: minioApiPort, name: "minio-api")
    .WithEndpoint(port: minioUIPort, targetPort: minioUIPort, name: "minio-ui");

if (builder.ExecutionContext.IsRunMode)
{
    postgres.WithDataVolume("div-postgres-data");
    kafka.WithDataVolume("div-kafka-data");
    keycloak.WithDataVolume("div-keycloak-data");
    redis.WithDataVolume("div-redis-data");
    minio.WithDataVolume("div-minio-data");
}

#endregion

builder.AddProject<Projects.Div_Identity_API>("identity-api")
    .WithReference(identityDb)
    .WithReference(kafka)
    .WithReference(keycloak)
    .WithReference(redis)
    .WaitFor(identityDb)
    .WaitFor(kafka)
    .WaitFor(keycloak)
    .WaitFor(redis);

builder.AddProject<Projects.Div_Notifications_Worker>("notifications")
    .WithReference(kafka)
    .WithReference(notificationsDb)
    .WaitFor(kafka)
    .WaitFor(notificationsDb);

builder.AddProject<Projects.Div_Notifications_API>("notifications-api")
    .WithReference(notificationsDb)
    .WaitFor(notificationsDb);

builder.AddProject<Projects.Div_Files_API>("files-api")
    .WithReference(filesDb)
    .WithReference(minio)
    .WithReference(keycloak)
    .WaitFor(filesDb)
    .WaitFor(minio)
    .WaitFor(keycloak);

builder.Build().Run();
