using System.Net;
using System.Net.Http.Json;
using EventManagement.Application.DTOs.Auth;
using EventManagement.Application.DTOs.Categories;
using EventManagement.Application.DTOs.Common;
using EventManagement.Application.DTOs.Users;
using EventManagement.Domain.Enums;
using EventManagement.Infrastructure.Identity;
using EventManagement.Infrastructure.Persistence;
using EventManagement.Tests.TestInfrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.IdentityModel.JsonWebTokens;

namespace EventManagement.Tests;

public sealed class AuthApiTests
{
    private const string StrongPassword = CustomWebApplicationFactory.TestPassword;

    // ---------------- Registration ----------------

    [Fact]
    public async Task Register_Creates_Attendee_Returns_Token_And_Stores_Only_A_Password_Hash()
    {
        await using var factory = await CreateFactoryAsync();
        using var client = factory.CreateClient();

        var response = await client.PostAsJsonAsync("/api/auth/register", NewRegistration("new.user@test.local"));

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var body = await response.Content.ReadAsStringAsync();
        Assert.DoesNotContain("passwordHash", body, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain(StrongPassword, body);

        var envelope = await response.Content.ReadFromJsonAsync<ApiResponse<AuthResponse>>();
        Assert.NotNull(envelope);
        Assert.True(envelope!.Success);
        Assert.Null(envelope.Error);
        var auth = envelope.Data;
        Assert.NotNull(auth);
        Assert.False(string.IsNullOrWhiteSpace(auth!.AccessToken));
        Assert.Equal(UserRole.Attendee, auth.User.Role);
        Assert.Equal("new.user@test.local", auth.User.Email);
        Assert.True(auth.ExpiresAtUtc > DateTime.UtcNow);

        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var appUser = await db.Users.SingleAsync(u => u.DomainUserId == auth.User.Id);
        Assert.False(string.IsNullOrWhiteSpace(appUser.PasswordHash));
        Assert.NotEqual(StrongPassword, appUser.PasswordHash);
    }

    [Fact]
    public async Task Register_Ignores_Privileged_Role_In_Payload()
    {
        await using var factory = await CreateFactoryAsync();
        using var client = factory.CreateClient();

        var response = await client.PostAsJsonAsync("/api/auth/register", new
        {
            fullName = "Sneaky User",
            email = "sneaky@test.local",
            password = StrongPassword,
            confirmPassword = StrongPassword,
            role = "Admin"
        });

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var envelope = await response.Content.ReadFromJsonAsync<ApiResponse<AuthResponse>>();
        Assert.True(envelope!.Success);
        var auth = envelope.Data;
        Assert.Equal(UserRole.Attendee, auth!.User.Role);
        Assert.Equal(nameof(UserRole.Attendee), ReadClaim(auth.AccessToken, "role"));
    }

    [Theory]
    [InlineData("dup@test.local")]
    [InlineData("  DUP@Test.Local  ")]
    public async Task Register_Duplicate_Email_Is_Rejected_Case_And_Whitespace_Insensitive(string secondEmail)
    {
        await using var factory = await CreateFactoryAsync();
        using var client = factory.CreateClient();

        var first = await client.PostAsJsonAsync("/api/auth/register", NewRegistration("dup@test.local"));
        Assert.Equal(HttpStatusCode.Created, first.StatusCode);

        var second = await client.PostAsJsonAsync("/api/auth/register", NewRegistration(secondEmail));
        Assert.Equal(HttpStatusCode.Conflict, second.StatusCode);
    }

    [Fact]
    public async Task Register_Existing_Seeded_Email_Returns_409()
    {
        await using var factory = await CreateFactoryAsync();
        using var client = factory.CreateClient();

        var response = await client.PostAsJsonAsync("/api/auth/register", NewRegistration("admin@test.local"));

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
    }

    [Theory]
    [InlineData("weak", "weak", "Password")]                         // too short / no complexity
    [InlineData("alllowercase1!", "alllowercase1!", "Password")]     // missing uppercase
    [InlineData("NoDigitsHere!", "NoDigitsHere!", "Password")]       // missing digit
    [InlineData("NoSymbol123A", "NoSymbol123A", "Password")]         // missing non-alphanumeric
    [InlineData(StrongPassword, "Different1!", "ConfirmPassword")]   // mismatch
    public async Task Register_Invalid_Password_Returns_400_With_Field_Error(
        string password,
        string confirmPassword,
        string expectedErrorField)
    {
        await using var factory = await CreateFactoryAsync();
        using var client = factory.CreateClient();

        var response = await client.PostAsJsonAsync("/api/auth/register", new RegisterRequest
        {
            FullName = "Weak Password",
            Email = "weak@test.local",
            Password = password,
            ConfirmPassword = confirmPassword
        });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var errorResponse = await response.Content.ReadFromJsonAsync<ApiResponse<object>>();
        Assert.NotNull(errorResponse);
        Assert.False(errorResponse!.Success);
        Assert.Null(errorResponse.Data);
        Assert.NotNull(errorResponse.Error);
        Assert.Contains(expectedErrorField, errorResponse.Error!, StringComparison.OrdinalIgnoreCase);
    }

    [Theory]
    [InlineData("", "valid@test.local")]          // missing name
    [InlineData("A", "valid@test.local")]         // name too short
    [InlineData("Valid Name", "not-an-email")]    // invalid email
    [InlineData("Valid Name", "")]                // missing email
    public async Task Register_Invalid_Name_Or_Email_Returns_400(string fullName, string email)
    {
        await using var factory = await CreateFactoryAsync();
        using var client = factory.CreateClient();

        var response = await client.PostAsJsonAsync("/api/auth/register", new RegisterRequest
        {
            FullName = fullName,
            Email = email,
            Password = StrongPassword,
            ConfirmPassword = StrongPassword
        });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Register_Password_Without_Symbol_Returns_Readable_ApiResponse_Error()
    {
        await using var factory = await CreateFactoryAsync();
        using var client = factory.CreateClient();

        var response = await client.PostAsJsonAsync("/api/auth/register", new RegisterRequest
        {
            FullName = "Symbol Missing",
            Email = "nosymbol@test.local",
            Password = "NoSymbol123A",
            ConfirmPassword = "NoSymbol123A"
        });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var rawBody = await response.Content.ReadAsStringAsync();
        Assert.DoesNotContain("Exception", rawBody, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("StackTrace", rawBody, StringComparison.OrdinalIgnoreCase);

        var errorResponse = await response.Content.ReadFromJsonAsync<ApiResponse<object>>();
        Assert.NotNull(errorResponse);
        Assert.False(errorResponse!.Success);
        Assert.Null(errorResponse.Data);
        Assert.Equal("Passwords must have at least one non alphanumeric character.", errorResponse.Error);
    }

    [Fact]
    public async Task Malformed_Json_Returns_400_ApiResponse_Without_Internal_Details()
    {
        await using var factory = await CreateFactoryAsync();
        using var client = factory.CreateClient();

        using var content = new StringContent("{ invalid json", System.Text.Encoding.UTF8, "application/json");
        var response = await client.PostAsync("/api/auth/login", content);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var rawBody = await response.Content.ReadAsStringAsync();
        Assert.DoesNotContain("StackTrace", rawBody, StringComparison.OrdinalIgnoreCase);

        var errorResponse = await response.Content.ReadFromJsonAsync<ApiResponse<object>>();
        Assert.NotNull(errorResponse);
        Assert.False(errorResponse!.Success);
        Assert.Null(errorResponse.Data);
        Assert.False(string.IsNullOrWhiteSpace(errorResponse.Error));
    }

    // ---------------- Login ----------------

    [Fact]
    public async Task Login_Returns_Token_With_Expected_Claims_For_Each_Role()
    {
        await using var factory = await CreateFactoryAsync();
        await factory.CreateLoginAsync(factory.AdminId);
        await factory.CreateLoginAsync(factory.OrganizerAId);
        using var client = factory.CreateClient();

        foreach (var (email, userId, role) in new[]
                 {
                     ("admin@test.local", factory.AdminId, UserRole.Admin),
                     ("org-a@test.local", factory.OrganizerAId, UserRole.Organizer)
                 })
        {
            // Email casing/whitespace must not matter at login.
            var response = await client.PostAsJsonAsync(
                "/api/auth/login",
                new LoginRequest { Email = $"  {email.ToUpperInvariant()} ", Password = StrongPassword });

            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            var envelope = await response.Content.ReadFromJsonAsync<ApiResponse<AuthResponse>>();
            Assert.NotNull(envelope);
            Assert.True(envelope!.Success);
            Assert.Null(envelope.Error);
            var auth = envelope.Data;
            Assert.NotNull(auth);
            Assert.Equal(role, auth!.User.Role);

            var token = new JsonWebTokenHandler().ReadJsonWebToken(auth.AccessToken);
            Assert.Equal(userId.ToString(), token.Subject);
            Assert.Equal(userId.ToString(), token.GetClaim("domain_user_id").Value);
            Assert.Equal(role.ToString(), token.GetClaim("role").Value);
            Assert.Equal("EventManagement", token.Issuer);
            Assert.Contains("EventManagementClient", token.Audiences);
            Assert.True(token.ValidTo > DateTime.UtcNow);
        }
    }

    [Fact]
    public async Task Login_Unknown_Email_And_Wrong_Password_Return_Identical_401()
    {
        await using var factory = await CreateFactoryAsync();
        await factory.CreateLoginAsync(factory.AttendeeId);
        using var client = factory.CreateClient();

        var unknown = await client.PostAsJsonAsync(
            "/api/auth/login",
            new LoginRequest { Email = "nobody@test.local", Password = StrongPassword });
        var wrongPassword = await client.PostAsJsonAsync(
            "/api/auth/login",
            new LoginRequest { Email = "attendee@test.local", Password = "WrongPassw0rd!" });

        Assert.Equal(HttpStatusCode.Unauthorized, unknown.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, wrongPassword.StatusCode);

        var unknownError = await unknown.Content.ReadFromJsonAsync<ApiResponse<object>>();
        var wrongError = await wrongPassword.Content.ReadFromJsonAsync<ApiResponse<object>>();
        Assert.False(unknownError!.Success);
        Assert.Null(unknownError.Data);
        Assert.False(wrongError!.Success);
        Assert.Null(wrongError.Data);
        Assert.Equal(unknownError.Error, wrongError.Error);
    }

    [Fact]
    public async Task Login_Locks_Account_After_Five_Failed_Attempts()
    {
        await using var factory = await CreateFactoryAsync();
        await factory.CreateLoginAsync(factory.AttendeeId);
        using var client = factory.CreateClient();

        for (var i = 0; i < 5; i++)
        {
            var failed = await client.PostAsJsonAsync(
                "/api/auth/login",
                new LoginRequest { Email = "attendee@test.local", Password = "WrongPassw0rd!" });
            Assert.Equal(HttpStatusCode.Unauthorized, failed.StatusCode);
        }

        // Even the correct password is rejected while locked out.
        var locked = await client.PostAsJsonAsync(
            "/api/auth/login",
            new LoginRequest { Email = "attendee@test.local", Password = StrongPassword });

        Assert.Equal(HttpStatusCode.Unauthorized, locked.StatusCode);
        var lockedError = await locked.Content.ReadFromJsonAsync<ApiResponse<object>>();
        Assert.False(lockedError!.Success);
        Assert.Null(lockedError.Data);
        Assert.Contains("locked", lockedError.Error, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task Login_Deactivated_User_Returns_403()
    {
        await using var factory = await CreateFactoryAsync();
        await factory.CreateLoginAsync(factory.AttendeeId);
        await factory.SetUserActiveAsync(factory.AttendeeId, isActive: false);
        using var client = factory.CreateClient();

        var response = await client.PostAsJsonAsync(
            "/api/auth/login",
            new LoginRequest { Email = "attendee@test.local", Password = StrongPassword });

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    // ---------------- Token usage / authorization ----------------

    [Fact]
    public async Task Bearer_Token_Authorizes_By_Role_Server_Side()
    {
        await using var factory = await CreateFactoryAsync();
        await factory.CreateLoginAsync(factory.AdminId);
        using var anonymous = factory.CreateClient();

        var adminToken = await LoginAsync(anonymous, "admin@test.local");
        var attendeeToken = (await RegisterAsync(anonymous, "plain.attendee@test.local")).AccessToken;

        using var adminClient = factory.CreateBearerClient(adminToken);
        using var attendeeClient = factory.CreateBearerClient(attendeeToken);

        var adminCreate = await adminClient.PostAsJsonAsync("/api/categories", new CreateCategoryRequest { Name = "Security" });
        Assert.Equal(HttpStatusCode.Created, adminCreate.StatusCode);

        var attendeeCreate = await attendeeClient.PostAsJsonAsync("/api/categories", new CreateCategoryRequest { Name = "Hacking" });
        Assert.Equal(HttpStatusCode.Forbidden, attendeeCreate.StatusCode);
        var forbidden = await attendeeCreate.Content.ReadFromJsonAsync<ApiResponse<object>>();
        Assert.NotNull(forbidden);
        Assert.False(forbidden!.Success);
        Assert.Null(forbidden.Data);
        Assert.False(string.IsNullOrWhiteSpace(forbidden.Error));

        var meEnvelope = await attendeeClient.GetFromJsonAsync<ApiResponse<UserSummaryDto>>("/api/auth/me");
        Assert.True(meEnvelope!.Success);
        Assert.Null(meEnvelope.Error);
        var me = meEnvelope.Data;
        Assert.Equal("plain.attendee@test.local", me!.Email);
        Assert.Equal(UserRole.Attendee, me.Role);
    }

    [Fact]
    public async Task Missing_Invalid_Or_Tampered_Token_Returns_401()
    {
        await using var factory = await CreateFactoryAsync();
        using var anonymous = factory.CreateClient();

        var noToken = await anonymous.GetAsync("/api/auth/me");
        Assert.Equal(HttpStatusCode.Unauthorized, noToken.StatusCode);

        using var garbageClient = factory.CreateBearerClient("not-a-jwt");
        var garbage = await garbageClient.GetAsync("/api/auth/me");
        Assert.Equal(HttpStatusCode.Unauthorized, garbage.StatusCode);
        var errorResponse = await garbage.Content.ReadFromJsonAsync<ApiResponse<object>>();
        Assert.NotNull(errorResponse);
        Assert.False(errorResponse!.Success);
        Assert.Null(errorResponse.Data);
        Assert.False(string.IsNullOrWhiteSpace(errorResponse.Error));

        // Flip a character in the signature: signature validation must fail.
        var validToken = (await RegisterAsync(anonymous, "tamper@test.local")).AccessToken;
        var tampered = validToken[..^2] + (validToken[^2] == 'A' ? 'B' : 'A') + validToken[^1];
        using var tamperedClient = factory.CreateBearerClient(tampered);
        var tamperedResponse = await tamperedClient.GetAsync("/api/auth/me");
        Assert.Equal(HttpStatusCode.Unauthorized, tamperedResponse.StatusCode);
    }

    [Fact]
    public async Task Existing_Token_Is_Rejected_After_User_Is_Deactivated()
    {
        await using var factory = await CreateFactoryAsync();
        using var anonymous = factory.CreateClient();

        var auth = await RegisterAsync(anonymous, "soon.inactive@test.local");
        using var client = factory.CreateBearerClient(auth.AccessToken);

        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/api/auth/me")).StatusCode);

        await factory.SetUserActiveAsync(auth.User.Id, isActive: false);

        Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync("/api/auth/me")).StatusCode);
    }

    // ---------------- Helpers ----------------

    private static async Task<CustomWebApplicationFactory> CreateFactoryAsync()
    {
        var factory = new CustomWebApplicationFactory();
        await factory.InitializeAsync();
        return factory;
    }

    private static RegisterRequest NewRegistration(string email) => new()
    {
        FullName = "Test User",
        Email = email,
        Password = StrongPassword,
        ConfirmPassword = StrongPassword,
        PhoneNumber = "+1 555 0100"
    };

    private static async Task<AuthResponse> RegisterAsync(HttpClient client, string email)
    {
        var response = await client.PostAsJsonAsync("/api/auth/register", NewRegistration(email));
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var envelope = await response.Content.ReadFromJsonAsync<ApiResponse<AuthResponse>>();
        Assert.True(envelope!.Success);
        return envelope.Data!;
    }

    private static async Task<string> LoginAsync(HttpClient client, string email)
    {
        var response = await client.PostAsJsonAsync(
            "/api/auth/login",
            new LoginRequest { Email = email, Password = StrongPassword });
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var envelope = await response.Content.ReadFromJsonAsync<ApiResponse<AuthResponse>>();
        Assert.True(envelope!.Success);
        return envelope.Data!.AccessToken;
    }

    private static string ReadClaim(string token, string claimType)
        => new JsonWebTokenHandler().ReadJsonWebToken(token).GetClaim(claimType).Value;
}
