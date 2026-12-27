namespace Backplane.Host.Authentication;

/// <summary>
/// One way to sign in. Each ends in the same cookie with the same claims (<c>sub</c>, <c>name</c>), so nothing
/// outside this folder depends on which one is in use.
/// </summary>
internal interface ISignInMethod
{
    /// <summary>The schemes that hold a session, which sign-out ends.</summary>
    IReadOnlyList<string> SignOutSchemes { get; }

    void AddServices(IServiceCollection services);

    /// <summary>Maps <see cref="AuthenticationExtensions.LoginPath"/>, where unauthenticated requests are sent.</summary>
    void MapLogin(IEndpointRouteBuilder endpoints);
}
