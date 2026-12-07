using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using PayFlow.Application.Abstractions;
using PayFlow.Application.Services;
using PayFlow.Infrastructure.Caching;
using PayFlow.Infrastructure.Messaging;
using PayFlow.Infrastructure.Persistence;
using StackExchange.Redis;

namespace PayFlow.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddPayFlowInfrastructure(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        var sqlConnection = configuration.GetConnectionString("SqlServer")
            ?? "Server=localhost,1433;Database=PayFlowDb;User Id=sa;Password=YourStrong!Passw0rd;TrustServerCertificate=True;";
        var redisConnection = configuration.GetConnectionString("Redis") ?? "localhost:6379,abortConnect=false";

        services.AddDbContext<PayFlowDbContext>(options => options.UseSqlServer(sqlConnection));
        services.AddSingleton<IConnectionMultiplexer>(_ => ConnectionMultiplexer.Connect(redisConnection));

        services.AddScoped<IPaymentRepository, EfPaymentRepository>();
        services.AddScoped<IIdempotencyStore, RedisIdempotencyStore>();
        services.AddSingleton<IEventPublisher, RabbitMqEventPublisher>();
        services.AddScoped<PaymentGatewayService>();
        services.AddHostedService<OutboxDispatcherService>();

        return services;
    }
}
