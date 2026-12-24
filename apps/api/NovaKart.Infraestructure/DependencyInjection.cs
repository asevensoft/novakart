using Microsoft.EntityFrameworkCore;
using Microsoft.AspNetCore.Identity;
using NovaKart.Application.Common.Authentication;
using NovaKart.Domain.Entities;
using NovaKart.Infraestructure.Authentication;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using NovaKart.Domain.Interfaces;
using NovaKart.Infraestructure.Persistence.Repositories;
using NovaKart.Application.Common.Caching;
using NovaKart.Infraestructure.Caching;

namespace NovaKart.Infraestructure
{
    public static class DependencyInjection
    {
        public static IServiceCollection AddInfrastructure(this IServiceCollection services, IConfiguration configuration)
        {
            var connectionString = Environment.GetEnvironmentVariable("DB_CONNECTION_STRING")
                ?? configuration.GetConnectionString("DefaultConnection");

            services.AddDbContext<ApplicationDbContext>(options =>
                options.UseNpgsql(connectionString));

            services.AddScoped<IProductRepository, ProductsRepository>();
            services.AddScoped<IUserRepository, UsersRepository>();
            services.AddScoped<IPasswordHasher<User>, PasswordHasher<User>>();
            services.AddScoped<IPasswordService, PasswordService>();
            services.AddSingleton(TimeProvider.System);

            var redisConnectionString = configuration["REDIS_CONNECTION_STRING"];
            if (string.IsNullOrWhiteSpace(redisConnectionString))
            {
                throw new InvalidOperationException("REDIS_CONNECTION_STRING is required. Set it in apps/api/.env for local development.");
            }

            services.AddStackExchangeRedisCache(options =>
            {
                options.Configuration = redisConnectionString;
                options.InstanceName = configuration["REDIS_INSTANCE_NAME"]
                    ?? "novakart:development:";
            });
            services.AddScoped<ICacheService, RedisCacheService>();

            return services;
        }
    }
}
