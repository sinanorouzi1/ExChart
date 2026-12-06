using ExChart.TestSupport;
using Xunit;

namespace ExChart.Persistence.Tests;

[CollectionDefinition(Name)]
public sealed class PostgresCollectionDefinition : ICollectionFixture<PostgresDatabaseFixture>
{
    public const string Name = "postgres";
}
