using System.Security.Cryptography;
using System.Text;
using FosolHat.Application.Common;
using FosolHat.Application.Notifications.Dtos;
using FosolHat.Application.Notifications.Interfaces;
using FosolHat.Domain.Notifications;
using Microsoft.Extensions.Logging;

namespace FosolHat.Application.Notifications.Services;

public class AdminNotificationService : IAdminNotificationService
{
    private readonly INotificationRepository _notificationRepository;
    private readonly INotificationsUnitOfWork _unitOfWork;
    private readonly ICycleLookup _cycleLookup;
    private readonly IAllocationLookup _allocationLookup;
    private readonly TimeProvider _timeProvider;
    private readonly ILogger<AdminNotificationService> _logger;

    public AdminNotificationService(
        INotificationRepository notificationRepository,
        INotificationsUnitOfWork unitOfWork,
        ICycleLookup cycleLookup,
        IAllocationLookup allocationLookup,
        TimeProvider timeProvider,
        ILogger<AdminNotificationService> logger)
    {
        _notificationRepository = notificationRepository;
        _unitOfWork = unitOfWork;
        _cycleLookup = cycleLookup;
        _allocationLookup = allocationLookup;
        _timeProvider = timeProvider;
        _logger = logger;
    }

    public async Task<List<NotificationDto>> GetAllAsync(
        NotificationStatus? status, NotificationTemplate? template, CancellationToken cancellationToken)
    {
        var notifications = await _notificationRepository.ListAsync(status, template, cancellationToken);
        return notifications.Select(NotificationDto.From).ToList();
    }

    public async Task<NotificationDto> RetryAsync(Guid notificationId, CancellationToken cancellationToken)
    {
        var notification = await _notificationRepository.GetByIdAsync(notificationId, cancellationToken);
        if (notification == null)
        {
            throw new NotFoundException("notification.not_found", "There is no message with this id.");
        }

        notification.Retry(_timeProvider.GetUtcNow());
        await _unitOfWork.SaveChangesAsync(cancellationToken);

        return NotificationDto.From(notification);
    }

    public async Task<SendFarmerAllocationsResult> SendFarmerAllocationsAsync(
        SendFarmerAllocationsRequest request, CancellationToken cancellationToken)
    {
        var cycle = await _cycleLookup.GetAsync(request.CycleId, cancellationToken);
        if (cycle == null)
        {
            throw new NotFoundException("cycle.not_found", "There is no cycle with this id.");
        }

        var farmers = await _allocationLookup.ListByFarmerAsync(request.CycleId, request.HubId, cancellationToken);

        // The key contains a fingerprint of the text: the same text is never sent twice, a changed one is.
        var messages = new List<(FarmerAllocationInfo Farmer, string Text, string Key)>();
        foreach (var farmer in farmers)
        {
            var text = SmsTexts.FarmerAllocation(farmer);
            var key = $"farmer-allocation:{request.CycleId}:{farmer.FarmerId}:{Fingerprint(text)}";
            messages.Add((farmer, text, key));
        }

        var existingKeys = await _notificationRepository.ListExistingKeysAsync(messages.Select(m => m.Key).ToList(), cancellationToken);

        var now = _timeProvider.GetUtcNow();
        var queued = 0;
        foreach (var message in messages)
        {
            if (existingKeys.Contains(message.Key))
            {
                continue;
            }

            _notificationRepository.Add(
                new Notification(NotificationTemplate.FarmerAllocation, message.Farmer.PhoneNumber, message.Text, message.Key, now));
            queued++;
        }

        if (queued > 0)
        {
            await _unitOfWork.SaveChangesAsync(cancellationToken);
        }

        _logger.LogInformation("Queued {Count} farmer allocation messages for cycle {CycleId}", queued, request.CycleId);
        return new SendFarmerAllocationsResult(queued, messages.Count - queued);
    }

    // The first 12 hex characters of the text's SHA-256: short, and the same text always gives the same result.
    private static string Fingerprint(string text)
    {
        var hash = SHA256.HashData(Encoding.UTF8.GetBytes(text));
        return Convert.ToHexString(hash)[..12];
    }
}
