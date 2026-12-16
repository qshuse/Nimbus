using System.Text;
using Nimbus.Domain.Constants;
using Nimbus.Domain.Entities;
using Nimbus.Domain.Repositories.Interfaces;
using Nimbus.Domain.Settings;
using Nimbus.Infrastructure.Data;
using Nimbus.Infrastructure.Messaging;
using Nimbus.Infrastructure.Rag;
using Nimbus.Infrastructure.Repositories;
using Nimbus.Infrastructure.Services;
using Nimbus.Infrastructure.Services.Interfaces;
using Nimbus.Infrastructure.Storage;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.IdentityModel.Tokens;
using StackExchange.Redis;

namespace Nimbus.Infrastructure.Extensions;

public static class ServiceCollectionExtensions
{
    public static IServiceCollection AddInfrastructure(this IServiceCollection services, IConfiguration configuration)
    {
        services.Configure<SqlSettings>(configuration.GetSection(nameof(SqlSettings)));
        services.Configure<RedisSettings>(configuration.GetSection(nameof(RedisSettings)));
        services.Configure<JwtSettings>(configuration.GetSection(nameof(JwtSettings)));
        services.Configure<RabbitMqSettings>(configuration.GetSection(nameof(RabbitMqSettings)));
        services.Configure<MinioSettings>(configuration.GetSection(nameof(MinioSettings)));
        services.Configure<UploadSettings>(configuration.GetSection(nameof(UploadSettings)));
        services.Configure<AuthSettings>(configuration.GetSection(nameof(AuthSettings)));
        services.Configure<LightRagSettings>(configuration.GetSection(nameof(LightRagSettings)));

        var sqlSettings = configuration.GetSection(nameof(SqlSettings)).Get<SqlSettings>() ?? new SqlSettings();
        services.AddDbContext<ApplicationDbContext>(options => options.UseNpgsql(sqlSettings.ConnectionString));
        services.AddScoped<IApplicationDbContext>(sp => sp.GetRequiredService<ApplicationDbContext>());

        var redisSettings = configuration.GetSection(nameof(RedisSettings)).Get<RedisSettings>();
        if (redisSettings is not null && !string.IsNullOrWhiteSpace(redisSettings.ConnectionString))
        {
            services.AddSingleton<IConnectionMultiplexer>(_ =>
            {
                var options = ConfigurationOptions.Parse(redisSettings.ConnectionString);
                options.DefaultDatabase = redisSettings.DefaultDatabase;
                options.AbortOnConnectFail = false;
                return ConnectionMultiplexer.Connect(options);
            });
        }

        var authBuilder = services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme);
        var jwtSettings = configuration.GetSection(nameof(JwtSettings)).Get<JwtSettings>();
        if (jwtSettings is not null)
        {
            authBuilder.AddJwtBearer(options =>
            {
                options.MapInboundClaims = false;
                options.TokenValidationParameters = new TokenValidationParameters
                {
                    ValidateIssuer = true,
                    ValidateAudience = true,
                    ValidateLifetime = true,
                    ValidateIssuerSigningKey = true,
                    ValidIssuer = jwtSettings.Issuer,
                    ValidAudience = jwtSettings.Audience,
                    IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwtSettings.SecretKey)),
                };

                options.Events = new JwtBearerEvents
                {
                    OnChallenge = async context =>
                    {
                        context.HandleResponse();
                        if (context.Response.HasStarted) return;

                        var returnCode = context.AuthenticateFailure is SecurityTokenExpiredException
                            ? ReturnCodes.TokenExpired
                            : ReturnCodes.Unauthorized;

                        context.Response.Headers.WWWAuthenticate = JwtBearerDefaults.AuthenticationScheme;
                        await context.Response.WriteApiErrorAsync(returnCode);
                    },
                    OnTokenValidated = async context =>
                    {
                        var tokenId = context.Principal?.FindFirst("jti")?.Value;
                        if (string.IsNullOrWhiteSpace(tokenId))
                        {
                            context.Fail("Token không có jti.");
                            return;
                        }

                        var permissions = context.HttpContext.RequestServices.GetRequiredService<IAuthorizationPermissionService>();
                        if (await permissions.IsRevokedAsync(tokenId, context.HttpContext.RequestAborted))
                            context.Fail("Token đã bị thu hồi.");
                    },
                    OnForbidden = context => context.Response.WriteApiErrorAsync(ReturnCodes.Forbidden),
                };
            });
        }

        services.AddSingleton<IObjectStorage, MinioObjectStorage>();
        services.AddHostedService<MinioBucketInitializer>();

        var lightRagSettings = configuration.GetSection(nameof(LightRagSettings)).Get<LightRagSettings>() ?? new LightRagSettings();
        services.AddHttpClient<ILightRagClient, LightRagClient>(client =>
        {
            client.BaseAddress = new Uri(lightRagSettings.BaseUrl.TrimEnd('/') + "/");
            client.Timeout = TimeSpan.FromSeconds(lightRagSettings.TimeoutSeconds);
            if (!string.IsNullOrWhiteSpace(lightRagSettings.ApiKey))
                client.DefaultRequestHeaders.Add("X-API-Key", lightRagSettings.ApiKey);
        });

        services.AddSingleton<IRabbitMqClient, RabbitMqClient>();
        services.AddHostedService<OutboxPublisherService>();

        services.AddScoped(typeof(IBaseRepository<,>), typeof(BaseRepository<,>));
        services.AddScoped<IRepositoryManager, RepositoryManager>();

        services.AddScoped<IServiceManager, ServiceManager>();
        services.AddScoped<IAuthService, AuthService>();
        services.AddScoped<IUserService, UserService>();
        services.AddScoped<IChatService, ChatService>();
        services.AddScoped<IAuthorizationPermissionService, AuthorizationPermissionService>();
        services.AddScoped<IPasswordHasher<ApplicationUser>, PasswordHasher<ApplicationUser>>();

        return services;
    }
}
