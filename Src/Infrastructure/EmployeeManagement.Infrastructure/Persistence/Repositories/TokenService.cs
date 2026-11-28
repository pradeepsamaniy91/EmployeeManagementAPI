using EmployeeManagement.Domain.Interfaces;
using Microsoft.Extensions.Configuration;
using Microsoft.IdentityModel.Tokens;
using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;

namespace EmployeeManagement.Infrastructure.Persistence.Repositories
{
    public class TokenService : ITokenService
    {
        private readonly IConfiguration _configuration;

        public TokenService(IConfiguration configuration)
        {
            _configuration = configuration;
        }
        string ITokenService.GenerateAccessToken(IEnumerable<Claim> claims)
        {
            var settings = _configuration.GetSection(
                "JsonWebTokenKeys");

            var secretKey = settings["IssuerSigningKey"]
                ?? throw new InvalidOperationException(
                    "JWT signing key is missing.");

            var issuer = settings["ValidIssuer"];
            var audience = settings["ValidAudience"];

            var key = new SymmetricSecurityKey(
                Encoding.UTF8.GetBytes(secretKey));

            var credentials = new SigningCredentials(
                key,
                SecurityAlgorithms.HmacSha256);

            var token = new JwtSecurityToken(
                issuer: issuer,
                audience: audience,
                claims: claims,
                expires: DateTime.UtcNow.AddMinutes(30),
                signingCredentials: credentials
            );

            return new JwtSecurityTokenHandler()
                .WriteToken(token);
        }

        string ITokenService.GenerateRefreshToken()
        {
            var randomNumber = new byte[32];

            using var rng = RandomNumberGenerator.Create();
            rng.GetBytes(randomNumber);

            return Convert.ToBase64String(randomNumber);
        }

        public ClaimsPrincipal GetPrincipalFromExpiredToken(string token)
        {
            var settings = _configuration.GetSection("JsonWebTokenKeys");

            var secretKey = settings["IssuerSigningKey"]
                ?? throw new InvalidOperationException(
                    "JWT signing key is missing.");

            var issuer = settings["ValidIssuer"];
            var audience = settings["ValidAudience"];

            var tokenValidationParameters = new TokenValidationParameters
            {
                ValidateIssuer = true,
                ValidIssuer = issuer,

                ValidateAudience = true,
                ValidAudience = audience,

                ValidateIssuerSigningKey = true,
                IssuerSigningKey = new SymmetricSecurityKey(
                    Encoding.UTF8.GetBytes(secretKey)),

                // Allow expired access tokens during refresh validation.
                ValidateLifetime = false,

                RoleClaimType = ClaimTypes.Role,
                NameClaimType = ClaimTypes.NameIdentifier
            };

            var tokenHandler = new JwtSecurityTokenHandler();

            SecurityToken securityToken;

            var principal = tokenHandler.ValidateToken(
                token,
                tokenValidationParameters,
                out securityToken);

            if (securityToken is not JwtSecurityToken jwtSecurityToken ||
                !string.Equals(
                    jwtSecurityToken.Header.Alg,
                    SecurityAlgorithms.HmacSha256,
                    StringComparison.OrdinalIgnoreCase))
            {
                throw new SecurityTokenException("Invalid token");
            }

            return principal;
        }
    }
}