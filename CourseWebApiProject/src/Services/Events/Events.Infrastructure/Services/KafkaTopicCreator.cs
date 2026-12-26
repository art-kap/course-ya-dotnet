using Confluent.Kafka;
using Confluent.Kafka.Admin;
using Contracts;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace Events.Infrastructure.Services;

public class KafkaTopicCreator(string bootstrapServers, ILogger<KafkaTopicCreator> logger) : IHostedService
{
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(30);

    private readonly string _bootstrapServers = bootstrapServers;
    private readonly ILogger _logger = logger;

    public async Task StartAsync(CancellationToken cancellationToken)
    {
        var topicName = KafkaTopics.BookingConfirmed;

        var adminConfig = new AdminClientConfig { BootstrapServers = _bootstrapServers };
        using var adminClient = new AdminClientBuilder(adminConfig).Build();

        try
        {
            var topics = adminClient.GetMetadata(Timeout);

            if (topics.Topics.Any(t => t.Topic == topicName))
            {
                _logger.LogInformation($"Топик '{topicName}' уже создан.");
                return;
            }

            await adminClient.CreateTopicsAsync(
            [
                new TopicSpecification
                {
                    Name = topicName,
                    NumPartitions = 1,
                    ReplicationFactor = 1
                }
            ]);
        }
        catch (CreateTopicsException ex) when (ex.Results.Any(r => r.Error.Code == ErrorCode.TopicAlreadyExists))
        {
            _logger.LogError(ex, $"Топик '{topicName}' был создан ранее.");
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, $"Ошибка при создании топика '{topicName}'.");
        }
    }

    public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;
}
