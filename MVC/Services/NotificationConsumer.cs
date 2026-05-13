using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Text.Json;
using System.Threading.Tasks;
using MVC.Models;
using RabbitMQ.Client;
using RabbitMQ.Client.Events;

namespace MVC.Services
{
    public class NotificationConsumer : BackgroundService
    {
        private readonly IServiceProvider _serviceProvider;
        private IConnection _connection;
        private IModel _channel;

        private readonly string _queueName = "notification_queue";

        public NotificationConsumer(IServiceProvider serviceProvider, IConfiguration config)
        {
            _serviceProvider = serviceProvider;

            var factory = new ConnectionFactory()
            {
                HostName = config["RabbitMQ:Host"],
                Port = int.Parse(config["RabbitMQ:Port"]),
                UserName = config["RabbitMQ:Username"],
                Password = config["RabbitMQ:Password"],
                VirtualHost = config["RabbitMQ:VirtualHost"]

            };

            _connection = factory.CreateConnection();
            _channel = _connection.CreateModel();

            _channel.QueueDeclare(
             queue: _queueName,
             durable: true,
               exclusive: false,
             autoDelete: false,
             arguments: null
             );
        }

        protected override Task ExecuteAsync(CancellationToken stoppingToken)
        {
            try
            {
                var consumer = new EventingBasicConsumer(_channel);

                consumer.Received += async (model, ea) =>
                {

                    var body = ea.Body.ToArray();
                    var json = Encoding.UTF8.GetString(body);

                    Console.WriteLine("📦 Raw Message: " + json);

                    var message = JsonSerializer.Deserialize<NotificationMessage>(json);

                    using var scope = _serviceProvider.CreateScope();
                    var redis = scope.ServiceProvider.GetRequiredService<RedisService>();

                    string key = $"user_notifications_{message.UserId}";

                    var existing = await redis.GetAsync<List<NotificationMessage>>(key) ?? new List<NotificationMessage>();

                    existing.Add(message);

                    await redis.SetAsync(key, existing, 60);

                    await redis.Increment($"user_notification_count_{message.UserId}");


                    _channel.BasicAck(ea.DeliveryTag, false);
                };

                _channel.BasicConsume(queue: _queueName, autoAck: false, consumer: consumer);

            }
            catch (Exception ex)
            {
                Console.WriteLine("Error to received message : " + ex.Message);
            }
            return Task.CompletedTask;
        }

    }
}