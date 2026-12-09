using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using EventManagement.Application.DTOs.Categories;
using EventManagement.Application.DTOs.Common;
using EventManagement.Application.DTOs.Events;
using EventManagement.Application.DTOs.Payments;
using EventManagement.Application.DTOs.Registrations;
using EventManagement.Domain.Entities;
using EventManagement.Domain.Enums;
using EventManagement.Infrastructure.Persistence;
using EventManagement.Tests.TestInfrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace EventManagement.Tests;

public sealed class PaymentsApiTests
{
    [Fact]
    public async Task Simulate_Paid_Event_Success_Confirms_Registration_And_Ignores_Spoofed_Amount()
    {
        await using var factory = new CustomWebApplicationFactory();
        await factory.InitializeAsync();
        using var adminClient = factory.CreateClientAs(UserRole.Admin);
        using var organizerClient = factory.CreateClientAs(UserRole.Organizer, factory.OrganizerAId);
        using var attendeeClient = factory.CreateClientAs(UserRole.Attendee, factory.AttendeeId);

        var category = await CreateCategoryAsync(adminClient, "Conferences");
        var ev = await CreateEventAsync(organizerClient, category.Id, "Paid Summit", ticketPrice: 125.50m);
        var registration = await CreateRegistrationAsync(attendeeClient, ev.Id);

        Assert.Equal(RegistrationStatus.Pending, registration.Status);

        // Attempt to spoof amount & currency in body; server must derive both from registration/event
        var spoofedPayload = new
        {
            registrationId = registration.Id,
            method = PaymentMethod.Card,
            outcome = SimulatedPaymentOutcome.Succeed,
            amount = 0.01m,
            currency = "EUR"
        };

        var payResp = await attendeeClient.PostAsync(
            "/api/payments/simulate",
            new StringContent(JsonSerializer.Serialize(spoofedPayload), Encoding.UTF8, "application/json"));

        Assert.Equal(HttpStatusCode.Created, payResp.StatusCode);
        var envelope = await payResp.Content.ReadFromJsonAsync<ApiResponse<PaymentDto>>();
        Assert.True(envelope!.Success);
        var payment = envelope.Data!;

        Assert.Equal(registration.Id, payment.RegistrationId);
        Assert.Equal(125.50m, payment.Amount);
        Assert.Equal("USD", payment.Currency);
        Assert.Equal(PaymentStatus.Succeeded, payment.Status);
        Assert.Equal(PaymentMethod.Card, payment.Method);
        Assert.Equal("SimulatedGateway", payment.Provider);
        Assert.False(string.IsNullOrWhiteSpace(payment.TransactionReference));
        Assert.NotNull(payment.PaidAtUtc);
        Assert.Null(payment.FailureReason);
        Assert.Equal(RegistrationStatus.Confirmed, payment.RegistrationStatus);

        // Verify DB consistency
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var persistedReg = await db.Registrations.SingleAsync(r => r.Id == registration.Id);
        Assert.Equal(RegistrationStatus.Confirmed, persistedReg.Status);
    }

    [Fact]
    public async Task Simulate_Paid_Event_Failure_Keeps_Registration_Pending_And_Maintains_Attempt_History()
    {
        await using var factory = new CustomWebApplicationFactory();
        await factory.InitializeAsync();
        using var adminClient = factory.CreateClientAs(UserRole.Admin);
        using var organizerClient = factory.CreateClientAs(UserRole.Organizer, factory.OrganizerAId);
        using var attendeeClient = factory.CreateClientAs(UserRole.Attendee, factory.AttendeeId);

        var category = await CreateCategoryAsync(adminClient, "Workshops");
        var ev = await CreateEventAsync(organizerClient, category.Id, "Retry Workshop", ticketPrice: 75m);
        var registration = await CreateRegistrationAsync(attendeeClient, ev.Id);

        // First attempt: Fail
        var failResp = await attendeeClient.PostAsJsonAsync("/api/payments/simulate", new SimulatePaymentRequest
        {
            RegistrationId = registration.Id,
            Method = PaymentMethod.Card,
            Outcome = SimulatedPaymentOutcome.Fail,
            FailureReason = "Insufficient funds"
        });

        Assert.Equal(HttpStatusCode.Created, failResp.StatusCode);
        var failedPayment = (await failResp.Content.ReadFromJsonAsync<ApiResponse<PaymentDto>>())!.Data!;
        Assert.Equal(PaymentStatus.Failed, failedPayment.Status);
        Assert.Equal("Insufficient funds", failedPayment.FailureReason);
        Assert.Null(failedPayment.PaidAtUtc);
        Assert.Equal(RegistrationStatus.Pending, failedPayment.RegistrationStatus);

        // Second attempt: Succeed
        var successResp = await attendeeClient.PostAsJsonAsync("/api/payments/simulate", new SimulatePaymentRequest
        {
            RegistrationId = registration.Id,
            Method = PaymentMethod.BankTransfer,
            Outcome = SimulatedPaymentOutcome.Succeed
        });

        Assert.Equal(HttpStatusCode.Created, successResp.StatusCode);
        var succeededPayment = (await successResp.Content.ReadFromJsonAsync<ApiResponse<PaymentDto>>())!.Data!;
        Assert.Equal(PaymentStatus.Succeeded, succeededPayment.Status);
        Assert.Equal(PaymentMethod.BankTransfer, succeededPayment.Method);
        Assert.NotNull(succeededPayment.PaidAtUtc);
        Assert.Equal(RegistrationStatus.Confirmed, succeededPayment.RegistrationStatus);

        // Payment history contains both attempts, newest first
        var historyResp = await attendeeClient.GetFromJsonAsync<ApiResponse<IReadOnlyList<PaymentDto>>>(
            $"/api/payments/registrations/{registration.Id}");
        Assert.True(historyResp!.Success);
        Assert.Equal(2, historyResp.Data!.Count);
        Assert.Equal(succeededPayment.Id, historyResp.Data[0].Id);
        Assert.Equal(PaymentStatus.Succeeded, historyResp.Data[0].Status);
        Assert.Equal(failedPayment.Id, historyResp.Data[1].Id);
        Assert.Equal(PaymentStatus.Failed, historyResp.Data[1].Status);
    }

    [Fact]
    public async Task Free_Event_Confirms_Immediately_And_Simulate_Settles_As_Free()
    {
        await using var factory = new CustomWebApplicationFactory();
        await factory.InitializeAsync();
        using var adminClient = factory.CreateClientAs(UserRole.Admin);
        using var organizerClient = factory.CreateClientAs(UserRole.Organizer, factory.OrganizerAId);
        using var attendeeClient = factory.CreateClientAs(UserRole.Attendee, factory.AttendeeId);

        var category = await CreateCategoryAsync(adminClient, "Community");
        var freeEvent = await CreateEventAsync(organizerClient, category.Id, "Free Meetup", ticketPrice: 0m);
        var registration = await CreateRegistrationAsync(attendeeClient, freeEvent.Id);

        Assert.Equal(RegistrationStatus.Confirmed, registration.Status);

        // Even if Outcome = Fail is passed for a free event, it settles as Free/Succeeded
        var payResp = await attendeeClient.PostAsJsonAsync("/api/payments/simulate", new SimulatePaymentRequest
        {
            RegistrationId = registration.Id,
            Outcome = SimulatedPaymentOutcome.Fail
        });

        Assert.Equal(HttpStatusCode.Created, payResp.StatusCode);
        var payment = (await payResp.Content.ReadFromJsonAsync<ApiResponse<PaymentDto>>())!.Data!;
        Assert.Equal(0m, payment.Amount);
        Assert.Equal(PaymentMethod.Free, payment.Method);
        Assert.Equal(PaymentStatus.Succeeded, payment.Status);
        Assert.Equal("System", payment.Provider);
        Assert.NotNull(payment.PaidAtUtc);
        Assert.Equal(RegistrationStatus.Confirmed, payment.RegistrationStatus);

        // Cancelling a free registration does NOT mark the $0 Free payment as Refunded
        var cancelResp = await attendeeClient.PatchAsJsonAsync(
            $"/api/registrations/{registration.Id}/cancel",
            new CancelRegistrationRequest { Reason = "Cannot attend" });
        Assert.Equal(HttpStatusCode.OK, cancelResp.StatusCode);

        var paymentAfterCancel = (await attendeeClient.GetFromJsonAsync<ApiResponse<PaymentDto>>(
            $"/api/payments/{payment.Id}"))!.Data!;
        Assert.Equal(PaymentStatus.Succeeded, paymentAfterCancel.Status);
        Assert.Null(paymentAfterCancel.RefundedAtUtc);
    }

    [Fact]
    public async Task Duplicate_Payment_Is_Rejected_And_IdempotencyKey_Replays_Safely()
    {
        await using var factory = new CustomWebApplicationFactory();
        await factory.InitializeAsync();
        using var adminClient = factory.CreateClientAs(UserRole.Admin);
        using var organizerClient = factory.CreateClientAs(UserRole.Organizer, factory.OrganizerAId);
        using var attendeeClient = factory.CreateClientAs(UserRole.Attendee, factory.AttendeeId);

        var category = await CreateCategoryAsync(adminClient, "Idempotency");
        var ev = await CreateEventAsync(organizerClient, category.Id, "VIP Gala", ticketPrice: 200m);
        var registration = await CreateRegistrationAsync(attendeeClient, ev.Id);

        const string idempotencyKey = "idem-key-vip-001";

        var firstResp = await attendeeClient.PostAsJsonAsync("/api/payments/simulate", new SimulatePaymentRequest
        {
            RegistrationId = registration.Id,
            Method = PaymentMethod.Card,
            Outcome = SimulatedPaymentOutcome.Succeed,
            IdempotencyKey = idempotencyKey
        });
        Assert.Equal(HttpStatusCode.Created, firstResp.StatusCode);
        var first = (await firstResp.Content.ReadFromJsonAsync<ApiResponse<PaymentDto>>())!.Data!;

        // Replay with same IdempotencyKey -> 200 OK with same payment ID
        var replayResp = await attendeeClient.PostAsJsonAsync("/api/payments/simulate", new SimulatePaymentRequest
        {
            RegistrationId = registration.Id,
            Method = PaymentMethod.Card,
            Outcome = SimulatedPaymentOutcome.Succeed,
            IdempotencyKey = idempotencyKey
        });
        Assert.Equal(HttpStatusCode.OK, replayResp.StatusCode);
        var replayed = (await replayResp.Content.ReadFromJsonAsync<ApiResponse<PaymentDto>>())!.Data!;
        Assert.Equal(first.Id, replayed.Id);
        Assert.Equal(first.TransactionReference, replayed.TransactionReference);

        // New attempt without matching IdempotencyKey -> 409 Conflict
        var duplicateResp = await attendeeClient.PostAsJsonAsync("/api/payments/simulate", new SimulatePaymentRequest
        {
            RegistrationId = registration.Id,
            Method = PaymentMethod.Card,
            Outcome = SimulatedPaymentOutcome.Succeed
        });
        Assert.Equal(HttpStatusCode.Conflict, duplicateResp.StatusCode);

        // Verify only 1 payment row exists
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var count = await db.Payments.CountAsync(p => p.RegistrationId == registration.Id);
        Assert.Equal(1, count);
    }

    [Fact]
    public async Task Concurrent_Simulate_Requests_Allow_Only_One_Succeeded_Payment()
    {
        await using var factory = new CustomWebApplicationFactory();
        await factory.InitializeAsync();
        using var adminClient = factory.CreateClientAs(UserRole.Admin);
        using var organizerClient = factory.CreateClientAs(UserRole.Organizer, factory.OrganizerAId);
        using var attendeeClient = factory.CreateClientAs(UserRole.Attendee, factory.AttendeeId);

        var category = await CreateCategoryAsync(adminClient, "Concurrency");
        var ev = await CreateEventAsync(organizerClient, category.Id, "Flash Sale Event", ticketPrice: 99m);
        var registration = await CreateRegistrationAsync(attendeeClient, ev.Id);

        var tasks = Enumerable.Range(0, 6).Select(_ =>
            attendeeClient.PostAsJsonAsync("/api/payments/simulate", new SimulatePaymentRequest
            {
                RegistrationId = registration.Id,
                Method = PaymentMethod.Card,
                Outcome = SimulatedPaymentOutcome.Succeed
            }));

        var responses = await Task.WhenAll(tasks);

        var statusSummary = string.Join(", ", responses.Select(r => $"{(int)r.StatusCode} {r.StatusCode}"));
        Assert.True(
            responses.Count(r => r.StatusCode == HttpStatusCode.Created) == 1 &&
            responses.Count(r => r.StatusCode == HttpStatusCode.Conflict) == 5,
            $"Expected 1 Created and 5 Conflict, but got: {statusSummary}");

        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var succeededCount = await db.Payments.CountAsync(
            p => p.RegistrationId == registration.Id && p.Status == PaymentStatus.Succeeded);
        Assert.Equal(1, succeededCount);
    }

    [Fact]
    public async Task Cancel_Registration_Refunds_Succeeded_Payment_And_Preserves_Failed_Attempts()
    {
        await using var factory = new CustomWebApplicationFactory();
        await factory.InitializeAsync();
        using var adminClient = factory.CreateClientAs(UserRole.Admin);
        using var organizerClient = factory.CreateClientAs(UserRole.Organizer, factory.OrganizerAId);
        using var attendeeClient = factory.CreateClientAs(UserRole.Attendee, factory.AttendeeId);

        var category = await CreateCategoryAsync(adminClient, "Refunds");
        var ev = await CreateEventAsync(organizerClient, category.Id, "Refundable Conf", ticketPrice: 150m);
        var registration = await CreateRegistrationAsync(attendeeClient, ev.Id);

        // Failed attempt first
        var failResp = await attendeeClient.PostAsJsonAsync("/api/payments/simulate", new SimulatePaymentRequest
        {
            RegistrationId = registration.Id,
            Method = PaymentMethod.Card,
            Outcome = SimulatedPaymentOutcome.Fail,
            FailureReason = "Card expired"
        });
        var failedPayment = (await failResp.Content.ReadFromJsonAsync<ApiResponse<PaymentDto>>())!.Data!;

        // Succeeded attempt second
        var successResp = await attendeeClient.PostAsJsonAsync("/api/payments/simulate", new SimulatePaymentRequest
        {
            RegistrationId = registration.Id,
            Method = PaymentMethod.Card,
            Outcome = SimulatedPaymentOutcome.Succeed
        });
        var succeededPayment = (await successResp.Content.ReadFromJsonAsync<ApiResponse<PaymentDto>>())!.Data!;

        // Cancel registration
        var cancelResp = await attendeeClient.PatchAsJsonAsync(
            $"/api/registrations/{registration.Id}/cancel",
            new CancelRegistrationRequest { Reason = "Travel plans changed" });
        Assert.Equal(HttpStatusCode.OK, cancelResp.StatusCode);

        // Verify payment statuses after cancellation
        var history = (await attendeeClient.GetFromJsonAsync<ApiResponse<IReadOnlyList<PaymentDto>>>(
            $"/api/payments/registrations/{registration.Id}"))!.Data!;

        var refunded = history.Single(p => p.Id == succeededPayment.Id);
        Assert.Equal(PaymentStatus.Refunded, refunded.Status);
        Assert.NotNull(refunded.RefundedAtUtc);
        Assert.Equal("Travel plans changed", refunded.RefundReason);
        Assert.Equal(RegistrationStatus.Cancelled, refunded.RegistrationStatus);

        var stillFailed = history.Single(p => p.Id == failedPayment.Id);
        Assert.Equal(PaymentStatus.Failed, stillFailed.Status);
        Assert.Null(stillFailed.RefundedAtUtc);

        // Attempting to pay for a cancelled registration -> 409 Conflict
        var payCancelledResp = await attendeeClient.PostAsJsonAsync("/api/payments/simulate", new SimulatePaymentRequest
        {
            RegistrationId = registration.Id,
            Method = PaymentMethod.Card,
            Outcome = SimulatedPaymentOutcome.Succeed
        });
        Assert.Equal(HttpStatusCode.Conflict, payCancelledResp.StatusCode);

        // Re-registering after cancellation allows a fresh payment
        var reRegistered = await CreateRegistrationAsync(attendeeClient, ev.Id);
        Assert.Equal(RegistrationStatus.Pending, reRegistered.Status);
        var freshPayResp = await attendeeClient.PostAsJsonAsync("/api/payments/simulate", new SimulatePaymentRequest
        {
            RegistrationId = reRegistered.Id,
            Method = PaymentMethod.Card,
            Outcome = SimulatedPaymentOutcome.Succeed
        });
        Assert.Equal(HttpStatusCode.Created, freshPayResp.StatusCode);
    }

    [Fact]
    public async Task Cancel_Unpaid_Pending_Registration_Does_Not_Refund_Failed_Attempts()
    {
        await using var factory = new CustomWebApplicationFactory();
        await factory.InitializeAsync();
        using var adminClient = factory.CreateClientAs(UserRole.Admin);
        using var organizerClient = factory.CreateClientAs(UserRole.Organizer, factory.OrganizerAId);
        using var attendeeClient = factory.CreateClientAs(UserRole.Attendee, factory.AttendeeId);

        var category = await CreateCategoryAsync(adminClient, "UnpaidCancel");
        var ev = await CreateEventAsync(organizerClient, category.Id, "Unpaid Event", ticketPrice: 40m);
        var registration = await CreateRegistrationAsync(attendeeClient, ev.Id);

        await attendeeClient.PostAsJsonAsync("/api/payments/simulate", new SimulatePaymentRequest
        {
            RegistrationId = registration.Id,
            Method = PaymentMethod.Card,
            Outcome = SimulatedPaymentOutcome.Fail
        });

        var cancelResp = await attendeeClient.PatchAsJsonAsync(
            $"/api/registrations/{registration.Id}/cancel",
            new CancelRegistrationRequest { Reason = "Changed mind" });
        Assert.Equal(HttpStatusCode.OK, cancelResp.StatusCode);

        var history = (await attendeeClient.GetFromJsonAsync<ApiResponse<IReadOnlyList<PaymentDto>>>(
            $"/api/payments/registrations/{registration.Id}"))!.Data!;
        Assert.Single(history);
        Assert.Equal(PaymentStatus.Failed, history[0].Status);
        Assert.Null(history[0].RefundedAtUtc);
    }

    [Fact]
    public async Task Validation_Authorization_And_Pagination_Are_Enforced()
    {
        await using var factory = new CustomWebApplicationFactory();
        await factory.InitializeAsync();
        using var guestClient = factory.CreateClientAs(null);
        using var adminClient = factory.CreateClientAs(UserRole.Admin);
        using var organizerAClient = factory.CreateClientAs(UserRole.Organizer, factory.OrganizerAId);
        using var organizerBClient = factory.CreateClientAs(UserRole.Organizer, factory.OrganizerBId);
        using var attendee1Client = factory.CreateClientAs(UserRole.Attendee, factory.AttendeeId);

        var attendee2Id = await SeedAttendeeAsync(factory, "Attendee Two", "pay-att2@test.local");
        using var attendee2Client = factory.CreateClientAs(UserRole.Attendee, attendee2Id);

        var category = await CreateCategoryAsync(adminClient, "AuthPay");
        var ev = await CreateEventAsync(organizerAClient, category.Id, "Org A Paid Event", ticketPrice: 60m);
        var registration = await CreateRegistrationAsync(attendee1Client, ev.Id);

        // Unauthenticated -> 401
        Assert.Equal(
            HttpStatusCode.Unauthorized,
            (await guestClient.PostAsJsonAsync("/api/payments/simulate", new SimulatePaymentRequest
            {
                RegistrationId = registration.Id,
                Method = PaymentMethod.Card
            })).StatusCode);

        // Free method on paid event -> 400
        Assert.Equal(
            HttpStatusCode.BadRequest,
            (await attendee1Client.PostAsJsonAsync("/api/payments/simulate", new SimulatePaymentRequest
            {
                RegistrationId = registration.Id,
                Method = PaymentMethod.Free
            })).StatusCode);

        // Attendee 2 cannot pay for Attendee 1's registration -> 403
        Assert.Equal(
            HttpStatusCode.Forbidden,
            (await attendee2Client.PostAsJsonAsync("/api/payments/simulate", new SimulatePaymentRequest
            {
                RegistrationId = registration.Id,
                Method = PaymentMethod.Card
            })).StatusCode);

        // Non-existent registration -> 404
        Assert.Equal(
            HttpStatusCode.NotFound,
            (await attendee1Client.PostAsJsonAsync("/api/payments/simulate", new SimulatePaymentRequest
            {
                RegistrationId = Guid.NewGuid(),
                Method = PaymentMethod.Card
            })).StatusCode);

        // Attendee 1 pays successfully
        var payResp = await attendee1Client.PostAsJsonAsync("/api/payments/simulate", new SimulatePaymentRequest
        {
            RegistrationId = registration.Id,
            Method = PaymentMethod.Card,
            Outcome = SimulatedPaymentOutcome.Succeed
        });
        Assert.Equal(HttpStatusCode.Created, payResp.StatusCode);
        var payment = (await payResp.Content.ReadFromJsonAsync<ApiResponse<PaymentDto>>())!.Data!;

        // Access checks for GET /api/payments/{id} and registration history
        Assert.Equal(HttpStatusCode.Forbidden, (await attendee2Client.GetAsync($"/api/payments/{payment.Id}")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await organizerBClient.GetAsync($"/api/payments/{payment.Id}")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await organizerAClient.GetAsync($"/api/payments/{payment.Id}")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await adminClient.GetAsync($"/api/payments/{payment.Id}")).StatusCode);

        // Admin-only search endpoint
        Assert.Equal(HttpStatusCode.Forbidden, (await attendee1Client.GetAsync("/api/payments")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await organizerAClient.GetAsync("/api/payments")).StatusCode);

        var adminSearch = await adminClient.GetFromJsonAsync<ApiResponse<PagedResultDto<PaymentDto>>>(
            $"/api/payments?status={(int)PaymentStatus.Succeeded}&sortBy=amount&isDescending=true&take=10&skip=0");
        Assert.True(adminSearch!.Success);
        Assert.Equal(1, adminSearch.Data!.TotalCount);
        Assert.Single(adminSearch.Data.Items);

        // Attendee 1 /my returns their payment; Attendee 2 /my is empty
        var att1My = await attendee1Client.GetFromJsonAsync<ApiResponse<PagedResultDto<PaymentDto>>>("/api/payments/my");
        Assert.Equal(1, att1My!.Data!.TotalCount);

        var att2My = await attendee2Client.GetFromJsonAsync<ApiResponse<PagedResultDto<PaymentDto>>>("/api/payments/my");
        Assert.Equal(0, att2My!.Data!.TotalCount);
    }

    private static async Task<CategoryDto> CreateCategoryAsync(HttpClient adminClient, string name)
    {
        var resp = await adminClient.PostAsJsonAsync("/api/categories", new CreateCategoryRequest
        {
            Name = name,
            Description = $"{name} category"
        });
        resp.EnsureSuccessStatusCode();
        return (await resp.Content.ReadFromJsonAsync<ApiResponse<CategoryDto>>())!.Data!;
    }

    private static async Task<EventDetailsDto> CreateEventAsync(
        HttpClient organizerClient,
        Guid categoryId,
        string title,
        decimal ticketPrice)
    {
        var start = DateTime.UtcNow.AddDays(10);
        var resp = await organizerClient.PostAsJsonAsync("/api/events", new CreateEventRequest
        {
            CategoryId = categoryId,
            Title = title,
            Description = $"{title} description",
            VenueName = "Main Hall",
            City = "Austin",
            IsOnline = false,
            StartAtUtc = start,
            EndAtUtc = start.AddHours(4),
            Capacity = 20,
            TicketPrice = ticketPrice,
            Currency = "USD",
            Status = EventStatus.Published
        });
        resp.EnsureSuccessStatusCode();
        return (await resp.Content.ReadFromJsonAsync<ApiResponse<EventDetailsDto>>())!.Data!;
    }

    private static async Task<RegistrationDto> CreateRegistrationAsync(HttpClient client, Guid eventId)
    {
        var resp = await client.PostAsJsonAsync("/api/registrations", new CreateRegistrationRequest { EventId = eventId });
        resp.EnsureSuccessStatusCode();
        return (await resp.Content.ReadFromJsonAsync<ApiResponse<RegistrationDto>>())!.Data!;
    }

    private static async Task<Guid> SeedAttendeeAsync(CustomWebApplicationFactory factory, string fullName, string email)
    {
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var user = new User { FullName = fullName, Email = email, Role = UserRole.Attendee };
        db.DomainUsers.Add(user);
        await db.SaveChangesAsync();
        return user.Id;
    }
}
