using System.Net;
using System.Net.Http.Json;
using EventManagement.Application.DTOs.Auth;
using EventManagement.Application.DTOs.Common;
using EventManagement.Application.DTOs.Users;
using EventManagement.Domain.Enums;
using EventManagement.Infrastructure.Persistence;
using EventManagement.Tests.TestInfrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace EventManagement.Tests;

public sealed class UsersApiTests
{
    private const string StrongPassword = CustomWebApplicationFactory.TestPassword;

    // ---------------- Admin Listing ----------------

    [Fact]
    public async Task GetUsers_Admin_Returns_Paginated_Searchable_And_Filterable_List()
    {
        await using var factory = await CreateFactoryAsync();
        using var adminClient = factory.CreateClientAs(UserRole.Admin);

        // Seeded users: Admin, Organizer Alpha, Organizer Beta, Attendee User (4 total)
        var page1 = await adminClient.GetFromJsonAsync<ApiResponse<PagedResultDto<UserSummaryDto>>>(
            "/api/users?skip=0&take=2&sortBy=fullName&isDescending=false");

        Assert.NotNull(page1);
        Assert.True(page1!.Success);
        Assert.Equal(4, page1.Data!.TotalCount);
        Assert.Equal(2, page1.Data.Items.Count);
        Assert.Equal("Attendee User", page1.Data.Items[0].FullName);
        Assert.Equal("Organizer Alpha", page1.Data.Items[1].FullName);

        // Search by email fragment
        var searchByEmail = await adminClient.GetFromJsonAsync<ApiResponse<PagedResultDto<UserSummaryDto>>>(
            "/api/users?search=org-b@test.local");

        Assert.True(searchByEmail!.Success);
        Assert.Equal(1, searchByEmail.Data!.TotalCount);
        Assert.Single(searchByEmail.Data.Items);
        Assert.Equal(factory.OrganizerBId, searchByEmail.Data.Items[0].Id);

        // Filter by role
        var organizers = await adminClient.GetFromJsonAsync<ApiResponse<PagedResultDto<UserSummaryDto>>>(
            $"/api/users?role={(int)UserRole.Organizer}");

        Assert.True(organizers!.Success);
        Assert.Equal(2, organizers.Data!.TotalCount);
        Assert.All(organizers.Data.Items, u => Assert.Equal(UserRole.Organizer, u.Role));

        // Filter by IsActive after deactivating one user
        await factory.SetUserActiveAsync(factory.AttendeeId, false);
        var inactive = await adminClient.GetFromJsonAsync<ApiResponse<PagedResultDto<UserSummaryDto>>>(
            "/api/users?isActive=false");

        Assert.True(inactive!.Success);
        Assert.Equal(1, inactive.Data!.TotalCount);
        Assert.Equal(factory.AttendeeId, inactive.Data.Items[0].Id);
    }

    [Fact]
    public async Task GetUsers_Search_Escapes_Sql_Like_Wildcards_Literally()
    {
        await using var factory = await CreateFactoryAsync();
        using var adminClient = factory.CreateClientAs(UserRole.Admin);

        using (var scope = factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            db.DomainUsers.AddRange(
                new EventManagement.Domain.Entities.User
                {
                    FullName = "John_Doe 50% [VIP]",
                    Email = "john_doe@test.local",
                    Role = UserRole.Attendee
                },
                new EventManagement.Domain.Entities.User
                {
                    FullName = "JohnXDoe 500 VIP",
                    Email = "johnxdoe@test.local",
                    Role = UserRole.Attendee
                });
            await db.SaveChangesAsync();
        }

        // Underscore must match literally, not as a single-character wildcard
        var underscoreSearch = await adminClient.GetFromJsonAsync<ApiResponse<PagedResultDto<UserSummaryDto>>>(
            $"/api/users?search={Uri.EscapeDataString("john_doe")}");
        Assert.True(underscoreSearch!.Success);
        Assert.Equal(1, underscoreSearch.Data!.TotalCount);
        Assert.Equal("john_doe@test.local", Assert.Single(underscoreSearch.Data.Items).Email);

        // Percent sign must match literally, not as a multi-character wildcard
        var percentSearch = await adminClient.GetFromJsonAsync<ApiResponse<PagedResultDto<UserSummaryDto>>>(
            $"/api/users?search={Uri.EscapeDataString("50%")}");
        Assert.True(percentSearch!.Success);
        Assert.Equal(1, percentSearch.Data!.TotalCount);
        Assert.Equal("john_doe@test.local", Assert.Single(percentSearch.Data.Items).Email);

        // Opening bracket must match literally
        var bracketSearch = await adminClient.GetFromJsonAsync<ApiResponse<PagedResultDto<UserSummaryDto>>>(
            $"/api/users?search={Uri.EscapeDataString("[VIP]")}");
        Assert.True(bracketSearch!.Success);
        Assert.Equal(1, bracketSearch.Data!.TotalCount);
        Assert.Equal("john_doe@test.local", Assert.Single(bracketSearch.Data.Items).Email);
    }

    [Theory]
    [InlineData(UserRole.Attendee)]
    [InlineData(UserRole.Organizer)]
    public async Task GetUsers_NonAdmin_Returns_403(UserRole role)
    {
        await using var factory = await CreateFactoryAsync();
        using var client = factory.CreateClientAs(role);

        var response = await client.GetAsync("/api/users");

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task GetUsers_Anonymous_Returns_401()
    {
        await using var factory = await CreateFactoryAsync();
        using var client = factory.CreateClient();

        var response = await client.GetAsync("/api/users");

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    // ---------------- Get By Id ----------------

    [Fact]
    public async Task GetUserById_Admin_Can_Read_Any_User_And_Returns_404_For_Unknown_Id()
    {
        await using var factory = await CreateFactoryAsync();
        using var adminClient = factory.CreateClientAs(UserRole.Admin);

        var response = await adminClient.GetAsync($"/api/users/{factory.AttendeeId}");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var envelope = await response.Content.ReadFromJsonAsync<ApiResponse<UserDetailsDto>>();
        Assert.True(envelope!.Success);
        Assert.Equal(factory.AttendeeId, envelope.Data!.Id);
        Assert.Equal("attendee@test.local", envelope.Data.Email);

        var missing = await adminClient.GetAsync($"/api/users/{Guid.NewGuid()}");
        Assert.Equal(HttpStatusCode.NotFound, missing.StatusCode);
    }

    [Fact]
    public async Task GetUserById_Self_Succeeds_And_Other_User_Returns_403()
    {
        await using var factory = await CreateFactoryAsync();
        using var attendeeClient = factory.CreateClientAs(UserRole.Attendee);

        var selfResponse = await attendeeClient.GetAsync($"/api/users/{factory.AttendeeId}");
        Assert.Equal(HttpStatusCode.OK, selfResponse.StatusCode);

        var selfEnvelope = await selfResponse.Content.ReadFromJsonAsync<ApiResponse<UserDetailsDto>>();
        Assert.True(selfEnvelope!.Success);
        Assert.Equal(factory.AttendeeId, selfEnvelope.Data!.Id);

        var otherResponse = await attendeeClient.GetAsync($"/api/users/{factory.OrganizerAId}");
        Assert.Equal(HttpStatusCode.Forbidden, otherResponse.StatusCode);
    }

    // ---------------- Profile Updates ----------------

    [Fact]
    public async Task UpdateProfile_Self_Succeeds_And_Syncs_PhoneNumber()
    {
        await using var factory = await CreateFactoryAsync();
        await factory.CreateLoginAsync(factory.AttendeeId);
        using var attendeeClient = factory.CreateClientAs(UserRole.Attendee);

        var response = await attendeeClient.PutAsJsonAsync($"/api/users/{factory.AttendeeId}", new UpdateUserProfileRequest
        {
            FullName = "Updated Attendee Name",
            PhoneNumber = "+15551234567"
        });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var envelope = await response.Content.ReadFromJsonAsync<ApiResponse<UserDetailsDto>>();
        Assert.True(envelope!.Success);
        Assert.Equal("Updated Attendee Name", envelope.Data!.FullName);
        Assert.Equal("+15551234567", envelope.Data.PhoneNumber);
        Assert.Equal(UserRole.Attendee, envelope.Data.Role);

        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var appUser = await db.Users.SingleAsync(u => u.DomainUserId == factory.AttendeeId);
        Assert.Equal("+15551234567", appUser.PhoneNumber);
    }

    [Fact]
    public async Task UpdateProfile_NonAdmin_Cannot_Update_Other_User_Returns_403()
    {
        await using var factory = await CreateFactoryAsync();
        using var attendeeClient = factory.CreateClientAs(UserRole.Attendee);

        var response = await attendeeClient.PutAsJsonAsync($"/api/users/{factory.OrganizerAId}", new UpdateUserProfileRequest
        {
            FullName = "Hijacked Name"
        });

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task UpdateProfile_NonAdmin_Cannot_Change_Own_Role_Returns_403()
    {
        await using var factory = await CreateFactoryAsync();
        using var attendeeClient = factory.CreateClientAs(UserRole.Attendee);

        var response = await attendeeClient.PutAsJsonAsync($"/api/users/{factory.AttendeeId}", new UpdateUserProfileRequest
        {
            FullName = "Attendee Escalation Attempt",
            Role = UserRole.Admin
        });

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);

        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var user = await db.DomainUsers.SingleAsync(u => u.Id == factory.AttendeeId);
        Assert.Equal(UserRole.Attendee, user.Role);
    }

    [Fact]
    public async Task UpdateProfile_Admin_Can_Promote_Attendee_To_Organizer_And_Old_Token_Is_Rejected()
    {
        await using var factory = await CreateFactoryAsync();
        await factory.CreateLoginAsync(factory.AttendeeId);

        using var anonClient = factory.CreateClient();
        var loginResp = await anonClient.PostAsJsonAsync("/api/auth/login", new LoginRequest
        {
            Email = "attendee@test.local",
            Password = StrongPassword
        });
        var initialAuth = (await loginResp.Content.ReadFromJsonAsync<ApiResponse<AuthResponse>>())!.Data!;

        using var oldTokenClient = factory.CreateBearerClient(initialAuth.AccessToken);
        var beforePromotion = await oldTokenClient.GetAsync($"/api/users/{factory.AttendeeId}");
        Assert.Equal(HttpStatusCode.OK, beforePromotion.StatusCode);

        using var adminClient = factory.CreateClientAs(UserRole.Admin);
        var promoteResp = await adminClient.PutAsJsonAsync($"/api/users/{factory.AttendeeId}", new UpdateUserProfileRequest
        {
            FullName = "Promoted Organizer",
            PhoneNumber = "+15559990000",
            Role = UserRole.Organizer
        });

        Assert.Equal(HttpStatusCode.OK, promoteResp.StatusCode);
        var promoted = (await promoteResp.Content.ReadFromJsonAsync<ApiResponse<UserDetailsDto>>())!.Data!;
        Assert.Equal(UserRole.Organizer, promoted.Role);
        Assert.Equal("Promoted Organizer", promoted.FullName);

        // Old JWT with Attendee role claim is rejected immediately.
        var afterPromotionWithOldToken = await oldTokenClient.GetAsync($"/api/users/{factory.AttendeeId}");
        Assert.Equal(HttpStatusCode.Unauthorized, afterPromotionWithOldToken.StatusCode);

        // Re-login issues a fresh JWT with Organizer role.
        var reloginResp = await anonClient.PostAsJsonAsync("/api/auth/login", new LoginRequest
        {
            Email = "attendee@test.local",
            Password = StrongPassword
        });
        Assert.Equal(HttpStatusCode.OK, reloginResp.StatusCode);
        var refreshedAuth = (await reloginResp.Content.ReadFromJsonAsync<ApiResponse<AuthResponse>>())!.Data!;
        Assert.Equal(UserRole.Organizer, refreshedAuth.User.Role);
    }

    [Fact]
    public async Task UpdateProfile_Admin_Cannot_Demote_Self_Returns_400()
    {
        await using var factory = await CreateFactoryAsync();
        using var adminClient = factory.CreateClientAs(UserRole.Admin);

        var response = await adminClient.PutAsJsonAsync($"/api/users/{factory.AdminId}", new UpdateUserProfileRequest
        {
            FullName = "System Admin",
            Role = UserRole.Attendee
        });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    // ---------------- Status Toggle & Deactivated Token Rejection ----------------

    [Fact]
    public async Task UpdateStatus_NonAdmin_Returns_403_And_Admin_Cannot_Deactivate_Self_Returns_400()
    {
        await using var factory = await CreateFactoryAsync();

        using var organizerClient = factory.CreateClientAs(UserRole.Organizer);
        var forbidden = await organizerClient.PatchAsJsonAsync(
            $"/api/users/{factory.AttendeeId}/status",
            new UpdateUserStatusRequest { IsActive = false });
        Assert.Equal(HttpStatusCode.Forbidden, forbidden.StatusCode);

        using var adminClient = factory.CreateClientAs(UserRole.Admin);
        var selfDeactivate = await adminClient.PatchAsJsonAsync(
            $"/api/users/{factory.AdminId}/status",
            new UpdateUserStatusRequest { IsActive = false });
        Assert.Equal(HttpStatusCode.BadRequest, selfDeactivate.StatusCode);

        var missingBodyField = await adminClient.PatchAsJsonAsync(
            $"/api/users/{factory.AttendeeId}/status",
            new { });
        Assert.Equal(HttpStatusCode.BadRequest, missingBodyField.StatusCode);
    }

    [Fact]
    public async Task UpdateStatus_Deactivating_User_Immediately_Rejects_Existing_Jwt_And_Reactivation_Restores_Login()
    {
        await using var factory = await CreateFactoryAsync();
        await factory.CreateLoginAsync(factory.AttendeeId);

        using var anonClient = factory.CreateClient();
        var loginResp = await anonClient.PostAsJsonAsync("/api/auth/login", new LoginRequest
        {
            Email = "attendee@test.local",
            Password = StrongPassword
        });
        Assert.Equal(HttpStatusCode.OK, loginResp.StatusCode);
        var auth = (await loginResp.Content.ReadFromJsonAsync<ApiResponse<AuthResponse>>())!.Data!;

        using var bearerClient = factory.CreateBearerClient(auth.AccessToken);
        var activeProfileResp = await bearerClient.GetAsync($"/api/users/{factory.AttendeeId}");
        Assert.Equal(HttpStatusCode.OK, activeProfileResp.StatusCode);

        // Admin deactivates the user.
        using var adminClient = factory.CreateClientAs(UserRole.Admin);
        var deactivateResp = await adminClient.PatchAsJsonAsync(
            $"/api/users/{factory.AttendeeId}/status",
            new UpdateUserStatusRequest { IsActive = false });
        Assert.Equal(HttpStatusCode.OK, deactivateResp.StatusCode);
        var deactivatedDto = (await deactivateResp.Content.ReadFromJsonAsync<ApiResponse<UserDetailsDto>>())!.Data!;
        Assert.False(deactivatedDto.IsActive);

        // Existing Bearer token is rejected immediately on both /api/users/{id} and /api/auth/me.
        var rejectedUsersResp = await bearerClient.GetAsync($"/api/users/{factory.AttendeeId}");
        Assert.Equal(HttpStatusCode.Unauthorized, rejectedUsersResp.StatusCode);

        var rejectedMeResp = await bearerClient.GetAsync("/api/auth/me");
        Assert.Equal(HttpStatusCode.Unauthorized, rejectedMeResp.StatusCode);

        // Subsequent login is also blocked with 403 Forbidden.
        var blockedLogin = await anonClient.PostAsJsonAsync("/api/auth/login", new LoginRequest
        {
            Email = "attendee@test.local",
            Password = StrongPassword
        });
        Assert.Equal(HttpStatusCode.Forbidden, blockedLogin.StatusCode);

        // Admin reactivates the user; login works again.
        var reactivateResp = await adminClient.PatchAsJsonAsync(
            $"/api/users/{factory.AttendeeId}/status",
            new UpdateUserStatusRequest { IsActive = true });
        Assert.Equal(HttpStatusCode.OK, reactivateResp.StatusCode);

        var restoredLogin = await anonClient.PostAsJsonAsync("/api/auth/login", new LoginRequest
        {
            Email = "attendee@test.local",
            Password = StrongPassword
        });
        Assert.Equal(HttpStatusCode.OK, restoredLogin.StatusCode);
    }

    // ---------------- Admin Creating Organizer Accounts ----------------

    [Fact]
    public async Task CreateUser_Admin_Can_Create_Organizer_Account_Who_Can_Login_With_Organizer_Role()
    {
        await using var factory = await CreateFactoryAsync();
        using var adminClient = factory.CreateClientAs(UserRole.Admin);

        var createResp = await adminClient.PostAsJsonAsync("/api/users", new CreateUserRequest
        {
            FullName = "New Organizer",
            Email = "new.organizer@test.local",
            Password = StrongPassword,
            ConfirmPassword = StrongPassword,
            PhoneNumber = "+15550001111",
            Role = UserRole.Organizer
        });

        Assert.Equal(HttpStatusCode.Created, createResp.StatusCode);
        var created = (await createResp.Content.ReadFromJsonAsync<ApiResponse<UserDetailsDto>>())!.Data!;
        Assert.Equal(UserRole.Organizer, created.Role);
        Assert.Equal("new.organizer@test.local", created.Email);
        Assert.True(created.IsActive);

        // Newly provisioned Organizer can log in and receives Organizer role.
        using var anonClient = factory.CreateClient();
        var loginResp = await anonClient.PostAsJsonAsync("/api/auth/login", new LoginRequest
        {
            Email = "new.organizer@test.local",
            Password = StrongPassword
        });
        Assert.Equal(HttpStatusCode.OK, loginResp.StatusCode);
        var auth = (await loginResp.Content.ReadFromJsonAsync<ApiResponse<AuthResponse>>())!.Data!;
        Assert.Equal(UserRole.Organizer, auth.User.Role);
        Assert.Equal(created.Id, auth.User.Id);
    }

    [Fact]
    public async Task CreateUser_Duplicate_Email_Returns_409_And_NonAdmin_Returns_403()
    {
        await using var factory = await CreateFactoryAsync();
        using var adminClient = factory.CreateClientAs(UserRole.Admin);

        var duplicateResp = await adminClient.PostAsJsonAsync("/api/users", new CreateUserRequest
        {
            FullName = "Duplicate Organizer",
            Email = "org-a@test.local",
            Password = StrongPassword,
            ConfirmPassword = StrongPassword,
            Role = UserRole.Organizer
        });
        Assert.Equal(HttpStatusCode.Conflict, duplicateResp.StatusCode);

        using var organizerClient = factory.CreateClientAs(UserRole.Organizer);
        var forbiddenResp = await organizerClient.PostAsJsonAsync("/api/users", new CreateUserRequest
        {
            FullName = "Unauthorized Provision",
            Email = "someone@test.local",
            Password = StrongPassword,
            ConfirmPassword = StrongPassword,
            Role = UserRole.Organizer
        });
        Assert.Equal(HttpStatusCode.Forbidden, forbiddenResp.StatusCode);
    }

    private static async Task<CustomWebApplicationFactory> CreateFactoryAsync()
    {
        var factory = new CustomWebApplicationFactory();
        await factory.InitializeAsync();
        return factory;
    }
}
