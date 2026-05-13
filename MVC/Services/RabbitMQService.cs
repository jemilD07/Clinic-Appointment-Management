using System.Text;
using System.Text.Json;
using MVC.Models;
using RabbitMQ.Client;
using Microsoft.Extensions.Configuration;

namespace MVC.Services;

public class RabbitMQService : IDisposable
{
    private readonly string _hostname, _username, _password, _vhost;
    private readonly int _port;
    private IConnection _connection;
    private IModel _channel;
    private readonly string _queueName = "email_queue";
    private readonly string _notificationQueue = "notification_queue";

    public RabbitMQService(IConfiguration configuration)
    {
        _hostname = configuration["RabbitMQ:Host"];
        _port = int.Parse(configuration["RabbitMQ:Port"] ?? "5672");
        _username = configuration["RabbitMQ:Username"];
        _password = configuration["RabbitMQ:Password"];
        _vhost = configuration["RabbitMQ:VirtualHost"];
        Connect();
    }

    // RabbitMQ Connection
    private void Connect()
    {
        if (_connection == null || !_connection.IsOpen)
        {
            var factory = new ConnectionFactory
            {
                HostName = _hostname,
                Port = _port,
                UserName = _username,
                Password = _password,
                VirtualHost = _vhost
            };
            _connection = factory.CreateConnection();
        }

        if (_channel == null || !_channel.IsOpen)
        {
            _channel = _connection.CreateModel();
            _channel.QueueDeclare(queue: _queueName, durable: true, exclusive: false, autoDelete: false, arguments: null);
        }
    }


    // Email
    public Task PublishEmailMessage(EmailMessage message)
    {
        try
        {
            Connect(); // Ensure connection is alive
            var json = JsonSerializer.Serialize(message);
            var body = Encoding.UTF8.GetBytes(json);

            var properties = _channel.CreateBasicProperties();
            properties.Persistent = true;

            _channel.BasicPublish(exchange: "",
                                 routingKey: _queueName,
                                 basicProperties: properties,
                                 body: body);
        }
        catch (Exception ex)
        {
            Console.WriteLine("❌ RabbitMQ Publish Error: " + ex.Message);
            // Log the exception and handle it appropriately
        }
        return Task.CompletedTask;
    }


    //Notification

    public Task PublishNotification(NotificationMessage message)
    {
        try
        {
            Connect();

            _channel.QueueDeclare(queue: _notificationQueue,
                                  durable: true,
                                  exclusive: false,
                                  autoDelete: false,
                                  arguments: null);


            var json = JsonSerializer.Serialize(message);
            var body = Encoding.UTF8.GetBytes(json);

            var properties = _channel.CreateBasicProperties();
            properties.Persistent = true;

            _channel.BasicPublish(exchange: "",
                                  routingKey: _notificationQueue,
                                  basicProperties: properties,
                                  body: body);
            Console.WriteLine("Notification sent successfully :");
        }
        catch (Exception ex)
        {
            Console.WriteLine("❌ Notification Publish Error: " + ex.Message);
        }

        return Task.CompletedTask;
    }

    public void Dispose()
    {
        _channel?.Close();
        _connection?.Close();
    }
}
