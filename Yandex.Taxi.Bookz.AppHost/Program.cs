var builder = DistributedApplication.CreateBuilder(args);

// PostgreSQL — the only infrastructure dependency. Aspire starts it in a container.
var dbPassword = builder.AddParameter("PostgresPassword", secret: true);

var postgres = builder.AddPostgres("postgres", password: dbPassword)
    .WithLifetime(ContainerLifetime.Session);

var identityDb = postgres.AddDatabase("identitydb");
var booksDb = postgres.AddDatabase("booksdb");

if (builder.ExecutionContext.IsRunMode)
{
    // Persist data between runs during local development.
    postgres.WithDataVolume("bookz-postgres-data");
}

// Identity service: registration / login, issues JWTs.
var identityApi = builder.AddProject<Projects.Yandex_Taxi_Bookz_Identity_API>("identity-api")
    .WithReference(identityDb)
    .WaitFor(identityDb);

// Books service: per-user CRUD over the book library, validates JWTs.
var booksApi = builder.AddProject<Projects.Yandex_Taxi_Bookz_Books_API>("books-api")
    .WithReference(booksDb)
    .WaitFor(booksDb);

// Blazor web frontend: cookie login + library UI, calls the two APIs.
builder.AddProject<Projects.Yandex_Taxi_Bookz_Web>("web")
    .WithReference(identityApi)
    .WithReference(booksApi)
    .WaitFor(identityApi)
    .WaitFor(booksApi)
    .WithExternalHttpEndpoints();

builder.Build().Run();
