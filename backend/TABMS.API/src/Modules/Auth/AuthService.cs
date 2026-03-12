namespace TABMS.API.Modules.Auth;

using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;
using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;
using TABMS.API.Infrastructure.Persistence;
using TABMS.API.Shared.DTOs;
using TABMS.API.Shared.Exceptions;
using TABMS.API.Shared.Models;

public interface IAuthenticationService
{
    Task<AuthenticationResponse> LoginAsync(LoginRequest request, CancellationToken cancellationToken = default);
    Task<AuthenticationResponse> RefreshTokenAsync(RefreshTokenRequest request, CancellationToken cancellationToken = default);
    Task LogoutAsync(LogoutRequest request, string userId, string tenantId, CancellationToken cancellationToken = default);
    Task<UserDto> RegisterAsync(RegisterRequest request, CancellationToken cancellationToken = default);
    Task ForgotPasswordAsync(ForgotPasswordRequest request, CancellationToken cancellationToken = default);
}

public class AuthenticationService : IAuthenticationService
{
    private readonly TabmsDbContext _dbContext;
    private readonly IConfiguration _configuration;
    private readonly IPasswordHasher<User> _passwordHasher;
    private readonly ILogger<AuthenticationService> _logger;

    public AuthenticationService(
        TabmsDbContext dbContext,
        IConfiguration configuration,
        IPasswordHasher<User> passwordHasher,
        ILogger<AuthenticationService> logger)
    {
        _dbContext = dbContext;
        _configuration = configuration;
        _passwordHasher = passwordHasher;
        _logger = logger;
    }

    public async Task<AuthenticationResponse> LoginAsync(LoginRequest request, CancellationToken cancellationToken = default)
    {
        var user = await _dbContext.Users
            .FirstOrDefaultAsync(u => u.Email == request.Email && !u.IsDeleted, cancellationToken);

        if (user == null || !user.IsActive)
        {
            throw new UnauthorizedException("Invalid credentials");
        }

        var verifyResult = _passwordHasher.VerifyHashedPassword(user, user.PasswordHash, request.Password);
        if (verifyResult == PasswordVerificationResult.Failed)
        {
            throw new UnauthorizedException("Invalid credentials");
        }

        var tenantId = request.TenantId
            ?? user.UserRoles.FirstOrDefault()?.TenantId
            ?? throw new ValidationException("Tenant context is required for this user");

        var roles = await GetUserRolesAsync(user.Id, tenantId, cancellationToken);

        var token = GenerateJwtToken(user, tenantId, roles);
        var refreshToken = GenerateRefreshToken();

        await RotateRefreshTokenAsync(user.Id, tenantId, refreshToken, cancellationToken);

        user.LastLoginAt = DateTime.UtcNow;
        user.UpdatedAt = DateTime.UtcNow;
        await _dbContext.SaveChangesAsync(cancellationToken);

        _logger.LogInformation("User {Email} logged in for tenant {TenantId}", user.Email, tenantId);

        return new AuthenticationResponse
        {
            AccessToken = token,
            RefreshToken = refreshToken,
            User = new UserDto
            {
                Id = user.Id,
                Email = user.Email,
                FirstName = user.FirstName,
                LastName = user.LastName,
                IsActive = user.IsActive,
                LastLoginAt = user.LastLoginAt,
                CreatedAt = user.CreatedAt,
                UpdatedAt = user.UpdatedAt,
                Roles = roles
            }
        };
    }

    public async Task<AuthenticationResponse> RefreshTokenAsync(RefreshTokenRequest request, CancellationToken cancellationToken = default)
    {
        var tokenRecord = await _dbContext.RefreshTokens
            .IgnoreQueryFilters()
            .FirstOrDefaultAsync(rt =>
                rt.Token == request.RefreshToken &&
                rt.TenantId == request.TenantId &&
                !rt.IsDeleted,
                cancellationToken);

        if (tokenRecord == null || tokenRecord.IsRevoked || tokenRecord.ExpiresAt <= DateTime.UtcNow)
        {
            throw new UnauthorizedException("Invalid or expired refresh token");
        }

        var user = await _dbContext.Users
            .FirstOrDefaultAsync(u => u.Id == tokenRecord.UserId && u.IsActive && !u.IsDeleted, cancellationToken);

        if (user == null)
        {
            throw new UnauthorizedException("Invalid refresh token user");
        }

        tokenRecord.IsRevoked = true;
        tokenRecord.RevokedAt = DateTime.UtcNow;

        var roles = await GetUserRolesAsync(user.Id, request.TenantId, cancellationToken);
        var accessToken = GenerateJwtToken(user, request.TenantId, roles);
        var newRefreshToken = GenerateRefreshToken();

        await RotateRefreshTokenAsync(user.Id, request.TenantId, newRefreshToken, cancellationToken);

        user.UpdatedAt = DateTime.UtcNow;
        await _dbContext.SaveChangesAsync(cancellationToken);

        return new AuthenticationResponse
        {
            AccessToken = accessToken,
            RefreshToken = newRefreshToken,
            User = new UserDto
            {
                Id = user.Id,
                Email = user.Email,
                FirstName = user.FirstName,
                LastName = user.LastName,
                IsActive = user.IsActive,
                LastLoginAt = user.LastLoginAt,
                CreatedAt = user.CreatedAt,
                UpdatedAt = user.UpdatedAt,
                Roles = roles
            }
        };
    }

    public async Task LogoutAsync(LogoutRequest request, string userId, string tenantId, CancellationToken cancellationToken = default)
    {
        var tokensQuery = _dbContext.RefreshTokens
            .IgnoreQueryFilters()
            .Where(rt => rt.UserId.ToString() == userId && rt.TenantId == tenantId && !rt.IsDeleted && !rt.IsRevoked);

        if (!request.RevokeAllSessions)
        {
            tokensQuery = tokensQuery.Where(rt => rt.Token == request.RefreshToken);
        }

        var tokens = await tokensQuery.ToListAsync(cancellationToken);
        foreach (var token in tokens)
        {
            token.IsRevoked = true;
            token.RevokedAt = DateTime.UtcNow;
            token.UpdatedAt = DateTime.UtcNow;
            token.UpdatedBy = userId;
        }

        await _dbContext.SaveChangesAsync(cancellationToken);
        _logger.LogInformation("Logout/revoke completed for user {UserId}, tenant {TenantId}, revokedCount={Count}", userId, tenantId, tokens.Count);
    }

    public async Task<UserDto> RegisterAsync(RegisterRequest request, CancellationToken cancellationToken = default)
    {
        var existing = await _dbContext.Users.AnyAsync(u => u.Email == request.Email, cancellationToken);
        if (existing)
        {
            throw new ValidationException("Email already exists");
        }

        var user = new User
        {
            Id = Guid.NewGuid(),
            Email = request.Email,
            FirstName = request.FirstName,
            LastName = request.LastName,
            IsActive = true,
            CreatedAt = DateTime.UtcNow,
            CreatedBy = "system",
            PasswordHash = string.Empty
        };

        user.PasswordHash = _passwordHasher.HashPassword(user, request.Password);

        var role = await _dbContext.Roles
            .IgnoreQueryFilters()
            .FirstOrDefaultAsync(r => r.TenantId == request.TenantId && r.Name == request.RoleName && !r.IsDeleted, cancellationToken);

        if (role == null)
        {
            role = new Role
            {
                Id = Guid.NewGuid(),
                TenantId = request.TenantId,
                Name = request.RoleName,
                Description = "Default role",
                CreatedAt = DateTime.UtcNow,
                CreatedBy = "system"
            };
            await _dbContext.Roles.AddAsync(role, cancellationToken);
        }

        var userRole = new UserRole
        {
            Id = Guid.NewGuid(),
            UserId = user.Id,
            RoleId = role.Id,
            TenantId = request.TenantId,
            CreatedAt = DateTime.UtcNow,
            CreatedBy = "system"
        };

        await _dbContext.Users.AddAsync(user, cancellationToken);
        await _dbContext.UserRoles.AddAsync(userRole, cancellationToken);
        await _dbContext.SaveChangesAsync(cancellationToken);

        _logger.LogInformation("User {Email} registered for tenant {TenantId}", user.Email, request.TenantId);

        return new UserDto
        {
            Id = user.Id,
            Email = user.Email,
            FirstName = user.FirstName,
            LastName = user.LastName,
            IsActive = user.IsActive,
            CreatedAt = user.CreatedAt,
            UpdatedAt = user.UpdatedAt,
            Roles = new List<string> { role.Name }
        };
    }

    public async Task ForgotPasswordAsync(ForgotPasswordRequest request, CancellationToken cancellationToken = default)
    {
        var user = await _dbContext.Users
            .IgnoreQueryFilters()
            .FirstOrDefaultAsync(u => u.Email == request.Email && !u.IsDeleted, cancellationToken);

        if (user == null || !user.IsActive)
        {
            throw new UnauthorizedException("Invalid credentials");
        }

        var isInTenant = await _dbContext.UserRoles
            .IgnoreQueryFilters()
            .AnyAsync(ur => ur.UserId == user.Id && ur.TenantId == request.TenantId && !ur.IsDeleted, cancellationToken);

        if (!isInTenant)
        {
            throw new UnauthorizedException("Invalid credentials");
        }

        user.PasswordHash = _passwordHasher.HashPassword(user, request.NewPassword);
        user.UpdatedAt = DateTime.UtcNow;
        user.UpdatedBy = "forgot-password";

        var activeTokens = await _dbContext.RefreshTokens
            .IgnoreQueryFilters()
            .Where(rt => rt.UserId == user.Id && rt.TenantId == request.TenantId && !rt.IsRevoked && !rt.IsDeleted)
            .ToListAsync(cancellationToken);

        foreach (var token in activeTokens)
        {
            token.IsRevoked = true;
            token.RevokedAt = DateTime.UtcNow;
            token.UpdatedAt = DateTime.UtcNow;
            token.UpdatedBy = "forgot-password";
        }

        await _dbContext.SaveChangesAsync(cancellationToken);
        _logger.LogInformation("Password reset completed for {Email} in tenant {TenantId}", request.Email, request.TenantId);
    }

    private string GenerateJwtToken(User user, string tenantId, List<string> roles)
    {
        var jwtSection = _configuration.GetSection("Jwt");
        var secretKey = jwtSection["SecretKey"] ?? throw new InvalidOperationException("JWT SecretKey not configured");
        var issuer = jwtSection["Issuer"] ?? "TABMS.API";
        var audience = jwtSection["Audience"] ?? "TABMS.Client";
        var expirationMinutes = int.TryParse(jwtSection["ExpirationMinutes"], out var m) ? m : 60;

        var claims = new List<Claim>
        {
            new(JwtRegisteredClaimNames.Sub, user.Id.ToString()),
            new(JwtRegisteredClaimNames.Email, user.Email),
            new("TenantId", tenantId),
            new(ClaimTypes.Name, $"{user.FirstName} {user.LastName}".Trim())
        };

        claims.AddRange(roles.Select(role => new Claim(ClaimTypes.Role, role)));

        var key = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(secretKey));
        var credentials = new SigningCredentials(key, SecurityAlgorithms.HmacSha256);

        var token = new JwtSecurityToken(
            issuer: issuer,
            audience: audience,
            claims: claims,
            expires: DateTime.UtcNow.AddMinutes(expirationMinutes),
            signingCredentials: credentials);

        return new JwtSecurityTokenHandler().WriteToken(token);
    }

    private static string GenerateRefreshToken()
    {
        var random = new byte[32];
        using var rng = System.Security.Cryptography.RandomNumberGenerator.Create();
        rng.GetBytes(random);
        return Convert.ToBase64String(random);
    }

    private async Task<List<string>> GetUserRolesAsync(Guid userId, string tenantId, CancellationToken cancellationToken)
    {
        return await _dbContext.UserRoles
            .IgnoreQueryFilters()
            .Where(ur => ur.UserId == userId && ur.TenantId == tenantId && !ur.IsDeleted)
            .Join(
                _dbContext.Roles.IgnoreQueryFilters().Where(r => !r.IsDeleted),
                userRole => userRole.RoleId,
                role => role.Id,
                (userRole, role) => role.Name)
            .Distinct()
            .ToListAsync(cancellationToken);
    }

    private async Task RotateRefreshTokenAsync(Guid userId, string tenantId, string newToken, CancellationToken cancellationToken)
    {
        var existingActiveTokens = await _dbContext.RefreshTokens
            .IgnoreQueryFilters()
            .Where(rt => rt.UserId == userId && rt.TenantId == tenantId && !rt.IsRevoked && !rt.IsDeleted)
            .ToListAsync(cancellationToken);

        foreach (var token in existingActiveTokens)
        {
            token.IsRevoked = true;
            token.RevokedAt = DateTime.UtcNow;
        }

        var refreshDays = int.TryParse(_configuration["Jwt:RefreshTokenExpirationDays"], out var d) ? d : 7;

        await _dbContext.RefreshTokens.AddAsync(new RefreshToken
        {
            Id = Guid.NewGuid(),
            UserId = userId,
            TenantId = tenantId,
            Token = newToken,
            ExpiresAt = DateTime.UtcNow.AddDays(refreshDays),
            IsRevoked = false,
            CreatedAt = DateTime.UtcNow,
            CreatedBy = "system"
        }, cancellationToken);
    }
}
