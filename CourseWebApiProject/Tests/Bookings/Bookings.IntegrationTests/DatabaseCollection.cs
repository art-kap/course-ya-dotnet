namespace Bookings.IntegrationTests;

[CollectionDefinition("Database collection")]
public class DatabaseCollection : ICollectionFixture<PostgreSqlFixture>
{
    // Этот класс не содержит кода. 
    // Он служит исключительно точкой привязки для интерфейса ICollectionFixture.
}
