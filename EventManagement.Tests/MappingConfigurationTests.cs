using AutoMapper;
using EventManagement.Application.DTOs.Auth;
using EventManagement.Application.DTOs.Categories;
using EventManagement.Application.DTOs.Common;
using EventManagement.Application.DTOs.Events;
using EventManagement.Application.DTOs.Users;
using EventManagement.Application.Mappings;
using EventManagement.Domain.Entities;
using EventManagement.Domain.Enums;
using EventManagement.Domain.Inputs;
using EventManagement.Tests.TestInfrastructure;
using Microsoft.Extensions.DependencyInjection;

namespace EventManagement.Tests;

public sealed class MappingConfigurationTests : IClassFixture<CustomWebApplicationFactory>
{
    private readonly IMapper _mapper;

    public MappingConfigurationTests(CustomWebApplicationFactory factory)
    {
        _mapper = factory.Services.GetRequiredService<IMapper>();
    }

    [Fact]
    public void AutoMapper_Configuration_IsValid()
    {
        _mapper.ConfigurationProvider.AssertConfigurationIsValid();
    }

    [Fact]
    public void RegisterRequest_ToCreateIdentityUserRequest_AlwaysAssignsAttendeeRole()
    {
        var request = new RegisterRequest
        {
            FullName = "Jane Doe",
            Email = "jane@example.com",
            Password = "Passw0rd!Strong",
            ConfirmPassword = "Passw0rd!Strong",
            PhoneNumber = "+1234567890"
        };

        var mapped = _mapper.Map<CreateIdentityUserRequest>(request);

        Assert.Equal(UserRole.Attendee, mapped.Role);
        Assert.Equal(request.Email, mapped.Email);
        Assert.Equal(request.FullName, mapped.FullName);
    }

    [Fact]
    public void UpdateUserProfileRequest_ThroughInput_DoesNotOverwriteRole()
    {
        var user = new User
        {
            FullName = "Original Name",
            Email = "user@example.com",
            Role = UserRole.Attendee
        };

        var request = new UpdateUserProfileRequest
        {
            FullName = "Updated Name",
            PhoneNumber = "+1234567890",
            Role = UserRole.Admin
        };

        var input = _mapper.Map<UpdateUserProfileInput>(request);
        _mapper.Map(input, user);

        Assert.Equal("Updated Name", user.FullName);
        Assert.Equal("+1234567890", user.PhoneNumber);
        Assert.Equal(UserRole.Attendee, user.Role);
    }

    [Fact]
    public void CreateEventRequest_ThroughCreateEventInput_MapsToEvent()
    {
        var organizerId = Guid.CreateVersion7();
        var categoryId = Guid.CreateVersion7();
        var request = new CreateEventRequest
        {
            CategoryId = categoryId,
            Title = "Tech Summit",
            Description = "Annual summit",
            VenueName = "Main Hall",
            City = "Austin",
            Capacity = 250,
            TicketPrice = 49.50m,
            Currency = "USD",
            StartAtUtc = DateTime.UtcNow.AddDays(10),
            EndAtUtc = DateTime.UtcNow.AddDays(10).AddHours(4),
            Status = null
        };

        var input = _mapper.Map<CreateEventInput>(request);
        input.OrganizerId = organizerId;
        input.Slug = "tech-summit";

        var entity = _mapper.Map<Event>(input);

        Assert.Equal(categoryId, entity.CategoryId);
        Assert.Equal(organizerId, entity.OrganizerId);
        Assert.Equal("tech-summit", entity.Slug);
        Assert.Equal(EventStatus.Draft, entity.Status);
        Assert.Equal(250, entity.Capacity);
    }

    [Fact]
    public void UpdateEventRequest_WithNullStatusAndSlug_PreservesExistingValues()
    {
        var existing = new Event
        {
            Title = "Original Title",
            Slug = "original-title",
            Status = EventStatus.Published,
            OrganizerId = Guid.CreateVersion7()
        };

        var request = new UpdateEventRequest
        {
            CategoryId = Guid.CreateVersion7(),
            Title = "Updated Title",
            Description = "Updated description",
            VenueName = "Online",
            IsOnline = true,
            OnlineUrl = "https://example.com/live",
            Currency = "EUR",
            Capacity = 100,
            TicketPrice = 20m,
            StartAtUtc = DateTime.UtcNow.AddDays(5),
            EndAtUtc = DateTime.UtcNow.AddDays(5).AddHours(2),
            Status = null
        };

        var input = _mapper.Map<UpdateEventInput>(request);
        _mapper.Map(input, existing);

        Assert.Equal(EventStatus.Published, existing.Status);
        Assert.Equal("original-title", existing.Slug);
        Assert.Equal("Updated Title", existing.Title);
        Assert.Equal("EUR", existing.Currency);
    }

    [Fact]
    public void UpdateCategoryRequest_ThroughInput_PreservesId()
    {
        var originalId = Guid.CreateVersion7();
        var category = new Category
        {
            Id = originalId,
            Name = "Old",
            Slug = "old",
            IsActive = true
        };

        var request = new UpdateCategoryRequest
        {
            Name = "New Name",
            Description = "Desc",
            IsActive = false
        };

        var input = _mapper.Map<UpdateCategoryInput>(request);
        input.Slug = "new-name";
        _mapper.Map(input, category);

        Assert.Equal(originalId, category.Id);
        Assert.Equal("New Name", category.Name);
        Assert.Equal("new-name", category.Slug);
        Assert.False(category.IsActive);
    }

    [Fact]
    public void Event_ToEventDetailsDto_MapsCurrentUserRegistrationFromContext()
    {
        var userId = Guid.CreateVersion7();
        var eventEntity = new Event
        {
            Title = "Workshop",
            Slug = "workshop",
            Capacity = 10,
            Category = new Category { Name = "Tech", Slug = "tech", IsActive = true },
            Organizer = new User { FullName = "Org Name", Email = "org@example.com" },
            Registrations =
            [
                new Registration
                {
                    UserId = userId,
                    TicketCode = "TKT-123",
                    UnitPrice = 15m,
                    Status = RegistrationStatus.Confirmed,
                    RegisteredAtUtc = DateTime.UtcNow
                },
                new Registration
                {
                    UserId = Guid.CreateVersion7(),
                    TicketCode = "TKT-999",
                    UnitPrice = 15m,
                    Status = RegistrationStatus.Cancelled,
                    RegisteredAtUtc = DateTime.UtcNow
                }
            ]
        };

        var dto = _mapper.Map<EventDetailsDto>(eventEntity, opts =>
            opts.Items[MappingProfile.CurrentUserIdContextKey] = userId);

        Assert.Equal(1, dto.RegisteredCount);
        Assert.Equal(9, dto.RemainingCapacity);
        Assert.True(dto.IsCurrentUserRegistered);
        Assert.NotNull(dto.CurrentUserRegistration);
        Assert.Equal("TKT-123", dto.CurrentUserRegistration!.TicketCode);
    }

    [Fact]
    public void PagedResultDto_MapsEntitiesToDtosAndPreservesTotalCount()
    {
        var paged = new PagedResultDto<User>
        {
            TotalCount = 42,
            Items =
            [
                new User { FullName = "Alice", Email = "alice@example.com", Role = UserRole.Attendee }
            ]
        };

        var mapped = _mapper.Map<PagedResultDto<UserSummaryDto>>(paged);

        Assert.Equal(42, mapped.TotalCount);
        Assert.Single(mapped.Items);
        Assert.Equal("Alice", mapped.Items[0].FullName);
    }
}
