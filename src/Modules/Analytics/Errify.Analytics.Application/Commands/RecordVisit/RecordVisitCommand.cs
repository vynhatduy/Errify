using Errify.Analytics.Application.Abstractions;
using Errify.Analytics.Domain.Entities;
using Errify.SharedKernel.ClientMetadata;
using Errify.SharedKernel.Messaging;
using Errify.SharedKernel.Results;

namespace Errify.Analytics.Application.Commands.RecordVisit;

public sealed record RecordVisitCommand(
    Guid VisitorId,
    bool IsAuthenticated,
    Guid? UserId = null,
    string? UserEmail = null,
    string? IpAddress = null,
    string? UserAgent = null,
    string? Path = null) : IRequest<Result>;

public static class AnalyticsErrors
{
    public static readonly Error InvalidVisitorId = new(
        "Analytics.InvalidVisitorId",
        "Mã khách truy cập không hợp lệ.");
}

public sealed class RecordVisitCommandHandler : IRequestHandler<RecordVisitCommand, Result>
{
    private readonly IVisitorStatsRepository _repository;
    private readonly TimeProvider _timeProvider;

    public RecordVisitCommandHandler(IVisitorStatsRepository repository, TimeProvider timeProvider)
    {
        _repository = repository;
        _timeProvider = timeProvider;
    }

    public async Task<Result> HandleAsync(
        RecordVisitCommand request,
        CancellationToken cancellationToken = default)
    {
        if (request.VisitorId == Guid.Empty)
        {
            return Result.Failure(AnalyticsErrors.InvalidVisitorId);
        }

        DateTimeOffset now = _timeProvider.GetUtcNow();
        DateOnly today = DateOnly.FromDateTime(now.UtcDateTime);

        await _repository
            .RecordVisitAsync(today, request.VisitorId, request.IsAuthenticated, now, cancellationToken)
            .ConfigureAwait(false);

        ClientDeviceInfo device = ClientDeviceInfo.FromRequest(request.IpAddress, request.UserAgent);
        var trace = new AccessTraceLog(
            Guid.NewGuid(),
            request.VisitorId,
            request.IsAuthenticated,
            request.UserId,
            request.UserEmail,
            device.IpAddress,
            device.UserAgent,
            device.Browser,
            device.OperatingSystem,
            device.DeviceType,
            request.Path,
            now);

        await _repository
            .AddAccessTraceAsync(trace, cancellationToken)
            .ConfigureAwait(false);

        return Result.Success();
    }
}
