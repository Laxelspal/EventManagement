using AutoMapper;
using EventManagement.Application.DTOs.Attendance;
using EventManagement.Application.DTOs.Auth;
using EventManagement.Application.DTOs.Categories;
using EventManagement.Application.DTOs.Common;
using EventManagement.Application.DTOs.Events;
using EventManagement.Application.DTOs.Payments;
using EventManagement.Application.DTOs.Registrations;
using EventManagement.Application.DTOs.Users;
using EventManagement.Domain.Entities;
using EventManagement.Domain.Enums;
using EventManagement.Domain.Inputs;

namespace EventManagement.Application.Mappings;

public sealed class MappingProfile : Profile
{
    public const string CurrentUserIdContextKey = "CurrentUserId";

    public MappingProfile()
    {
        // ----- Common Pagination Envelope -----
        CreateMap(typeof(PagedResultDto<>), typeof(PagedResultDto<>));

        // ----- Categories (convention-based) -----
        CreateMap<CreateCategoryRequest, CreateCategoryInput>(MemberList.Source);
        CreateMap<UpdateCategoryRequest, UpdateCategoryInput>(MemberList.Source);
        CreateMap<CreateCategoryInput, Category>(MemberList.Source);
        CreateMap<UpdateCategoryInput, Category>(MemberList.Source);
        CreateMap<Category, CategoryDto>();
        CreateMap<Category, EventCategoryDto>();

        // ----- Users & Auth -----
        CreateMap<CreateUserRequest, CreateIdentityUserRequest>();
        CreateMap<RegisterRequest, CreateIdentityUserRequest>()
            .ForMember(d => d.Role, opt => opt.MapFrom(_ => UserRole.Attendee));

        CreateMap<CreateIdentityUserRequest, CreateUserInput>();
        CreateMap<UpdateUserProfileRequest, UpdateUserProfileInput>();
        CreateMap<CreateUserInput, User>(MemberList.Source);
        CreateMap<UpdateUserProfileInput, User>(MemberList.Source);

        CreateMap<User, UserSummaryDto>();
        CreateMap<User, UserDetailsDto>();
        CreateMap<User, EventOrganizerDto>();

        // ----- Events -----
        CreateMap<CreateEventRequest, CreateEventInput>(MemberList.Source);
        CreateMap<UpdateEventRequest, UpdateEventInput>(MemberList.Source);

        CreateMap<EventInput, Event>(MemberList.Source)
            .Include<CreateEventInput, Event>()
            .Include<UpdateEventInput, Event>()
            .ForMember(d => d.Status, opt => opt.PreCondition(s => s.Status.HasValue));
        CreateMap<CreateEventInput, Event>(MemberList.Source);
        CreateMap<UpdateEventInput, Event>(MemberList.Source)
            .ForMember(d => d.Slug, opt => opt.PreCondition(s => !string.IsNullOrWhiteSpace(s.Slug)));

        CreateMap<Event, EventListItemDto>()
            .ForMember(d => d.OrganizerName, opt => opt.MapFrom(s => s.Organizer.FullName));

        CreateMap<Event, EventDetailsDto>()
            .ForMember(d => d.RegisteredCount, opt => opt.MapFrom(s => CountActiveRegistrations(s)))
            .ForMember(d => d.RemainingCapacity, opt => opt.MapFrom(s => Math.Max(0, s.Capacity - CountActiveRegistrations(s))))
            .ForMember(d => d.IsCurrentUserRegistered, opt => opt.MapFrom((src, _, _, ctx) =>
                FindCurrentUserRegistration(src, ctx) is not null))
            .ForMember(d => d.CurrentUserRegistration, opt => opt.MapFrom((src, _, _, ctx) =>
            {
                var registration = FindCurrentUserRegistration(src, ctx);
                return registration is null ? null : ctx.Mapper.Map<CurrentUserEventRegistrationDto>(registration);
            }));

        // ----- Registrations -----
        CreateMap<Registration, CurrentUserEventRegistrationDto>();
        CreateMap<Registration, RegistrationDto>()
            .ForMember(d => d.VenueName, opt => opt.MapFrom(s => s.Event.VenueName))
            .ForMember(d => d.City, opt => opt.MapFrom(s => s.Event.City))
            .ForMember(d => d.IsOnline, opt => opt.MapFrom(s => s.Event.IsOnline))
            .ForMember(d => d.Currency, opt => opt.MapFrom(s => s.Event.Currency))
            .ForMember(d => d.AttendeeFullName, opt => opt.MapFrom(s => s.User.FullName))
            .ForMember(d => d.AttendeeEmail, opt => opt.MapFrom(s => s.User.Email));

        // ----- Payments -----
        CreateMap<Payment, PaymentDto>()
            .ForMember(d => d.TicketCode, opt => opt.MapFrom(s => s.Registration.TicketCode))
            .ForMember(d => d.EventId, opt => opt.MapFrom(s => s.Registration.EventId))
            .ForMember(d => d.EventTitle, opt => opt.MapFrom(s => s.Registration.Event.Title))
            .ForMember(d => d.UserId, opt => opt.MapFrom(s => s.Registration.UserId))
            .ForMember(d => d.AttendeeFullName, opt => opt.MapFrom(s => s.Registration.User.FullName))
            .ForMember(d => d.AttendeeEmail, opt => opt.MapFrom(s => s.Registration.User.Email));

        // ----- Attendance -----
        CreateMap<Attendance, AttendanceDto>()
            .ForMember(d => d.EventId, opt => opt.MapFrom(s => s.Registration.EventId))
            .ForMember(d => d.EventTitle, opt => opt.MapFrom(s => s.Registration.Event.Title))
            .ForMember(d => d.UserId, opt => opt.MapFrom(s => s.Registration.UserId))
            .ForMember(d => d.AttendeeFullName, opt => opt.MapFrom(s => s.Registration.User.FullName))
            .ForMember(d => d.AttendeeEmail, opt => opt.MapFrom(s => s.Registration.User.Email))
            .ForMember(d => d.TicketCode, opt => opt.MapFrom(s => s.Registration.TicketCode))
            .ForMember(d => d.CheckedInByName, opt => opt.MapFrom(s =>
                s.CheckedInByUser != null ? s.CheckedInByUser.FullName : null));
    }

    private static int CountActiveRegistrations(Event source)
        => source.Registrations.Count(r => r.Status != RegistrationStatus.Cancelled);

    private static Registration? FindCurrentUserRegistration(Event source, ResolutionContext context)
    {
        if (!context.Items.TryGetValue(CurrentUserIdContextKey, out var value) || value is not Guid currentUserId)
        {
            return null;
        }

        return source.Registrations
            .Where(r => r.UserId == currentUserId && r.Status != RegistrationStatus.Cancelled)
            .OrderByDescending(r => r.RegisteredAtUtc)
            .FirstOrDefault();
    }
}
