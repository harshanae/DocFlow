using DocFlow.API.Auth.Models;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.IdentityModel.Tokens;
using DocFlow.Infrastructure.Persistence;

namespace DocFlow.API.Auth
{
    public static class AuthExtenstions
    {
        public static IServiceCollection AddDocFlowAuth(
            this IServiceCollection services,
            IConfiguration configuration,
            IHostEnvironment environment)
        {
            services.AddScoped<TenantContext>();
            services.AddScoped<ITenantContext>(sp => sp.GetRequiredService<TenantContext>());
            services.AddTransient<IClaimsTransformation, KeycloakClaimsTransformation>();

            services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
                .AddJwtBearer(options =>
                {
                    options.Authority = configuration["Auth:Authority"];
                    options.RequireHttpsMetadata = !environment.IsDevelopment();

                    options.TokenValidationParameters = new TokenValidationParameters
                    {
                        ValidateIssuer = true,
                        ValidateAudience = true,
                        ValidAudiences = ["docflow-api"],
                        ValidateLifetime = true,
                        ClockSkew = TimeSpan.FromSeconds(30)
                    };
                });

            services.AddAuthorizationBuilder()
                .AddPolicy("CanRead", p => p.RequireScope("documents:read"))
                .AddPolicy("CanUpload", p => p.RequireScope("documents:write"))
                .AddPolicy("AddReview", p => p
                        .RequireScope("review:write")
                        .RequireRole("ApClerk", "TenantAdmin"))
                .AddPolicy("IsTenantAdmin", p => p.RequireRole("TenantAdmin"));


            return services;
        }

        //  Keycloak sends "scope" as one space-separated string ("documents:read documents:write")
        private static AuthorizationPolicyBuilder RequireScope(
            this AuthorizationPolicyBuilder policy, string requiredScope)
        {
            return policy.RequireAssertion(context =>
                    context.User.FindFirst("scope")?.Value
                    .Split(" ", StringSplitOptions.RemoveEmptyEntries)
                    .Contains(requiredScope) == true);
        }
    }
}
