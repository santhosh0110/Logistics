namespace ShipFlow.Mobile.Core.Models;

public sealed record LoginRequest(string Email, string Password, string PortalScope = "Mobile");

public sealed record RefreshRequest(string RefreshToken);

public sealed record BranchSummaryDto(Guid Id, string BranchCode, string Name, string BranchType);

public sealed record UserProfileDto(
    Guid Id,
    Guid? CompanyId,
    string? CompanyCode,
    string? CompanyName,
    string Email,
    string FullName,
    string UserType,
    string PortalScope,
    bool HasAllBranchAccess,
    IReadOnlyList<BranchSummaryDto> Branches,
    IReadOnlyList<string> Roles,
    IReadOnlyList<string> Permissions,
    string PreferredLanguage = "en",
    string PreferredUnitSystem = "METRIC",
    string PreferredTimeZoneId = "UTC");

public sealed record UpdateUserPreferencesRequest(
    string PreferredLanguage,
    string PreferredUnitSystem,
    string PreferredTimeZoneId);

public sealed record AuthTokenResponse(
    string AccessToken,
    string RefreshToken,
    DateTime AccessTokenExpiresAtUtc,
    UserProfileDto User);

public sealed record CompanySettingDto(
    decimal VolumetricDivisor,
    string TaxProfileName,
    decimal TaxRatePercent,
    int MaxDeliveryAttempts,
    bool RequirePodOtp,
    bool RequirePodSignature,
    bool RequirePodPhoto,
    bool RequirePodGps,
    bool RequirePodReceiverName,
    string DefaultLanguage = "en",
    string DefaultUnitSystem = "METRIC",
    string DefaultTimeZoneId = "UTC",
    string BrandPrimaryColor = "#1E3A8A",
    string BrandAccentColor = "#0284C7",
    string? BrandLogoUrl = null,
    string? SupportDomain = null,
    decimal CustomsDutyDefaultPercent = 0m);

public sealed record PickupDto(
    Guid Id,
    Guid ShipmentId,
    string AwbNumber,
    Guid OriginBranchId,
    DateTime ScheduledWindowStartUtc,
    DateTime ScheduledWindowEndUtc,
    string Status,
    Guid? AssignedAgentUserId,
    string? FailureReasonCode,
    string? Remarks,
    DateTime? CollectedAtUtc);

public sealed record DeliveryAssignmentDto(
    Guid Id,
    Guid ShipmentId,
    string AwbNumber,
    Guid BranchId,
    Guid AgentUserId,
    string CurrentStatus,
    int AttemptCount,
    bool RequiresOtp,
    DateTime AssignedAtUtc);

public sealed record ManifestItemDto(
    Guid Id,
    Guid? BagId,
    string? BagCode,
    Guid? ShipmentId,
    string? AwbNumber,
    DateTime AddedAtUtc);

public sealed record ManifestDto(
    Guid Id,
    string ManifestNumber,
    string ManifestType,
    Guid OriginBranchId,
    Guid DestinationBranchId,
    Guid? VehicleId,
    Guid? DriverId,
    string Status,
    DateTime PlannedDepartureUtc,
    DateTime? DispatchedAtUtc,
    DateTime? ReceivedAtUtc,
    int ItemCount,
    IReadOnlyList<ManifestItemDto> Items);

public sealed record BagShipmentItemDto(
    Guid ShipmentId,
    string AwbNumber,
    decimal ChargeableWeightKg,
    string CurrentStatus,
    DateTime AddedAtUtc);

public sealed record BagDto(
    Guid Id,
    string BagCode,
    Guid OriginBranchId,
    Guid DestinationBranchId,
    string Status,
    string? SealNumber,
    DateTime? SealedAtUtc,
    int ShipmentCount,
    IReadOnlyList<BagShipmentItemDto> Shipments);

public sealed record CreateBagRequest(Guid OriginBranchId, Guid DestinationBranchId, string? BagCode = null);
public sealed record AddManifestItemRequest(Guid? BagId = null, string? AwbNumber = null);
public sealed record ReceiveDestinationRequest(string AwbNumber, Guid BranchId, string Condition = "GOOD", string? DiscrepancyNotes = null);
public sealed record RecordTransitEventRequest(string EventType, Guid? BranchId, string LocationName, decimal? Latitude = null, decimal? Longitude = null, string? Remarks = null);

public sealed record WarehouseScanResultDto(
    Guid ScanId,
    Guid ShipmentId,
    string AwbNumber,
    string CurrentStatus,
    string ScanStage,
    string Condition,
    bool IsDuplicateScan,
    string Message,
    DateTime ScannedAtUtc);

public sealed record CompletePodRequest(
    string? ReceiverName,
    string? OtpCode = null,
    string? SignaturePath = null,
    string? PhotoPath = null,
    decimal? Latitude = null,
    decimal? Longitude = null,
    decimal? CodCollectedAmount = null,
    string? CodCollectionMethod = null,
    string? Notes = null);

public sealed record PodMediaUploadResultDto(string StoragePath, string ContentType, long SizeBytes);

public sealed record MobileBootstrapDto(
    UserProfileDto User,
    CompanySettingDto CompanySettings,
    IReadOnlyList<PickupDto> AssignedPickups,
    IReadOnlyList<DeliveryAssignmentDto> AssignedDeliveries,
    IReadOnlyList<ManifestDto> AssignedTrips,
    DateTime ServerUtc);

public sealed record MobileSyncOperationItem(
    Guid ClientOperationId,
    string OperationType,
    string AwbNumber,
    string PayloadJson,
    DateTime ClientEventUtc);

public sealed record MobileSyncBatchRequest(IReadOnlyList<MobileSyncOperationItem> Operations);

public sealed record MobileSyncOperationResult(
    Guid ClientOperationId,
    string OperationType,
    string SyncStatus,
    string Message);

public sealed record MobileSyncBatchResponse(IReadOnlyList<MobileSyncOperationResult> Results, DateTime ServerUtc);

public sealed record PickupConfirmSyncPayload(Guid PickupId, string? Remarks);
public sealed record PickupFailSyncPayload(Guid PickupId, string FailureReasonCode, string? Remarks);
public sealed record OriginReceiveSyncPayload(Guid BranchId, string? Condition, string? DiscrepancyNotes, bool MarkAsDamaged);
public sealed record SortSyncPayload(Guid BranchId, string SortingCategory, string? Remarks);
public sealed record BagAddSyncPayload(Guid BagId);
public sealed record BagSealSyncPayload(Guid BagId);
public sealed record DeliveryCompleteSyncPayload(Guid ShipmentId, CompletePodRequest Pod);
public sealed record DeliveryFailSyncPayload(Guid ShipmentId, string FailureReasonCode, string? Remarks, string? EvidencePhotoPath);
public sealed record CustomsScanSyncPayload(Guid? BranchId, string Action, string Reason);

public sealed record PagedResult<T>(IReadOnlyList<T> Items, int Page, int PageSize, int TotalCount, int TotalPages);
