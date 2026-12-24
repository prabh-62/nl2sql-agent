var builder = DistributedApplication.CreateBuilder(args);

// Existing Azure resources, referenced by name only. Nothing here provisions or changes them:
// Aspire's Azure SQL and Azure OpenAI integrations would re-deploy the free-tier database and
// create a new model deployment, even with RunAsExisting (see docs/adr/0003-app-service-publish.md).
// Authentication is Entra-only everywhere: locally your `az login`, in Azure a managed identity.
var sqlServerName = builder.AddParameter("sqlServerName");
var sqlDatabaseName = builder.AddParameter("sqlDatabaseName");
var foundryName = builder.AddParameter("foundryName");
var chatDeployment = builder.AddParameter("chatDeployment");

var db = builder.AddConnectionString("db", ReferenceExpression.Create(
    $"Server=tcp:{sqlServerName}.database.windows.net,1433;Database={sqlDatabaseName};Authentication=Active Directory Default;Encrypt=True;Connect Timeout=60"));

var foundry = builder.AddConnectionString("foundry", ReferenceExpression.Create(
    $"Endpoint=https://{foundryName}.cognitiveservices.azure.com/;Deployment={chatDeployment}"));

// Deploys the schema (dacpac), adds the reader identity, loads the seed, then exits.
var migrations = builder.AddDotnetProject("migrations", "../Nl2Sql.MigrationService/Nl2Sql.MigrationService.csproj")
    .WithReference(db);

// The nl2sql-reader managed identity (infra/bootstrap) that App Service and CI sign in as.
// Its client ID isn't secret; the migration service adds it to the nl2sql_reader role.
if (builder.Configuration["ReaderIdentity:ClientId"] is { Length: > 0 } readerClientId)
{
    migrations
        .WithEnvironment("ReaderIdentity__Name", "nl2sql-reader")
        .WithEnvironment("ReaderIdentity__ClientId", readerClientId);
}

var api = builder.AddDotnetProject("api", "../Nl2Sql.Api/Nl2Sql.Api.csproj")
    .WithReference(db)
    .WaitForCompletion(migrations)
    .WithReference(foundry)
    .WithHttpHealthCheck("/health")
    .WithExternalHttpEndpoints();

if (builder.ExecutionContext.IsRunMode)
{
    // Locally, only try developer credentials (Azure CLI etc.). Otherwise DefaultAzureCredential
    // first probes the managed-identity endpoint, which isn't there and adds seconds per token.
    api.WithEnvironment("AZURE_TOKEN_CREDENTIALS", "dev");
    migrations.WithEnvironment("AZURE_TOKEN_CREDENTIALS", "dev");

    // You sign in as an Entra admin locally, so generated SQL runs as this reader user instead.
    api.WithEnvironment("Database__ImpersonateUser", "nl2sql_reader_dev");
}

builder.AddViteApp("web", "../web")
    .WithPnpm()
    .WithReference(api)
    .WaitFor(api);

builder.Build().Run();
