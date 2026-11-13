using System.Security.Claims;

namespace Rms.Risk.Mango.Interfaces;

public interface IUserService
{
    /// <summary>
    /// Get currently logged in user identity
    /// </summary>
    /// <returns></returns>
    ClaimsPrincipal GetUser();

    /// <summary>
    /// Is user authenticated?
    /// </summary>
    bool IsAuthenticated { get; }

    /// <summary>
    /// Get email
    /// </summary>
    /// <returns></returns>
    // ReSharper disable once MemberCanBePrivate.Global
    string GetEmail();

    /// <summary>
    /// Get any user identity claim
    /// </summary>
    /// <param name="claimType"></param>
    /// <returns></returns>
    // ReSharper disable once MemberCanBePrivate.Global
    string? Get(string claimType);

    /// <summary>
    /// Get access tokens
    /// </summary>
    /// <returns></returns>
    Task<UserTokens?> GetTokens();
}