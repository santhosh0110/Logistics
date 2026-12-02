using FluentValidation;
using ShipFlow.Application.Common.Models;

namespace ShipFlow.Application.Dispatch;

public sealed record VehicleDto(Guid Id, string RegistrationNumber, string VehicleType, decimal CapacityKg, bool IsActive);
public sealed record CreateVehicleRequest(string RegistrationNumber, string VehicleType, decimal CapacityKg);
public sealed record UpdateVehicleRequest(string VehicleType, decimal CapacityKg, bool IsActive);

public sealed record DriverDto(Guid Id, string DriverName, string LicenseNumber, string Phone, Guid? UserId, bool IsActive);
public sealed record CreateDriverRequest(string DriverName, string LicenseNumber, string Phone, Guid? UserId);
public sealed record UpdateDriverRequest(string DriverName, string LicenseNumber, string Phone, Guid? UserId, bool IsActive);

public sealed record ManifestItemDto(Guid Id, Guid? BagId, string? BagCode, Guid? ShipmentId, string? AwbNumber, DateTime AddedAtUtc);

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

public sealed record CreateManifestRequest(
    Guid OriginBranchId,
    Guid DestinationBranchId,
    string ManifestType = "FORWARD",
    Guid? VehicleId = null,
    Guid? DriverId = null,
    DateTime? PlannedDepartureUtc = null);

public sealed record AddManifestItemRequest(Guid? BagId = null, string? AwbNumber = null);
public sealed record CloseManifestRequest(Guid? VehicleId = null, Guid? DriverId = null);

public sealed record ReceiveManifestRequest(
    Guid BranchId,
    IReadOnlyList<string> ScannedAwbs,
    IReadOnlyList<string>? DamagedAwbs = null,
    string? DiscrepancyNotes = null);

public sealed record ReceiveManifestResultDto(
    Guid ManifestId,
    string ManifestNumber,
    string ManifestStatus,
    int ExpectedShipments,
    int ReceivedShipments,
    IReadOnlyList<string> MissingAwbs,
    IReadOnlyList<string> ExcessAwbs,
    IReadOnlyList<string> DamagedAwbs);

public sealed record ReceiveDestinationRequest(
    string AwbNumber,
    Guid BranchId,
    string Condition = "GOOD",
    string? DiscrepancyNotes = null);

public sealed record RecordTransitEventRequest(
    string EventType,
    Guid? BranchId,
    string LocationName,
    decimal? Latitude = null,
    decimal? Longitude = null,
    string? Remarks = null);

public sealed record TransitEventDto(
    Guid Id,
    Guid ManifestId,
    string EventType,
    Guid? BranchId,
    string LocationName,
    decimal? Latitude,
    decimal? Longitude,
    string? Remarks,
    DateTime EventUtc);

public interface IFleetService
{
    Task<IReadOnlyList<VehicleDto>> GetVehiclesAsync(CancellationToken cancellationToken = default);
    Task<VehicleDto> CreateVehicleAsync(CreateVehicleRequest request, CancellationToken cancellationToken = default);
    Task<VehicleDto> UpdateVehicleAsync(Guid id, UpdateVehicleRequest request, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<DriverDto>> GetDriversAsync(CancellationToken cancellationToken = default);
    Task<DriverDto> CreateDriverAsync(CreateDriverRequest request, CancellationToken cancellationToken = default);
    Task<DriverDto> UpdateDriverAsync(Guid id, UpdateDriverRequest request, CancellationToken cancellationToken = default);
}

public interface IManifestService
{
    Task<PagedResult<ManifestDto>> GetManifestsAsync(string? status, Guid? branchId, int page, int pageSize, CancellationToken cancellationToken = default);
    Task<ManifestDto> CreateManifestAsync(CreateManifestRequest request, CancellationToken cancellationToken = default);
    Task<ManifestDto> AddItemAsync(Guid manifestId, AddManifestItemRequest request, CancellationToken cancellationToken = default);
    Task<ManifestDto> CloseManifestAsync(Guid manifestId, CloseManifestRequest request, Guid? idempotencyKey, CancellationToken cancellationToken = default);
    Task<ManifestDto> DispatchManifestAsync(Guid manifestId, CancellationToken cancellationToken = default);
    Task<ReceiveManifestResultDto> ReceiveManifestAsync(Guid manifestId, ReceiveManifestRequest request, CancellationToken cancellationToken = default);
    Task<ShipFlow.Application.Warehouse.WarehouseScanResultDto> ReceiveDestinationAsync(ReceiveDestinationRequest request, CancellationToken cancellationToken = default);
}

public interface ITransitService
{
    Task<IReadOnlyList<TransitEventDto>> GetEventsAsync(Guid manifestId, CancellationToken cancellationToken = default);
    Task<TransitEventDto> RecordEventAsync(Guid manifestId, RecordTransitEventRequest request, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<ManifestDto>> GetMyTripsAsync(CancellationToken cancellationToken = default);
}

public sealed class CreateVehicleRequestValidator : AbstractValidator<CreateVehicleRequest>
{
    public CreateVehicleRequestValidator()
    {
        RuleFor(x => x.RegistrationNumber).NotEmpty().MaximumLength(40);
        RuleFor(x => x.VehicleType).NotEmpty().MaximumLength(60);
        RuleFor(x => x.CapacityKg).GreaterThan(0m);
    }
}

public sealed class CreateDriverRequestValidator : AbstractValidator<CreateDriverRequest>
{
    public CreateDriverRequestValidator()
    {
        RuleFor(x => x.DriverName).NotEmpty().MaximumLength(150);
        RuleFor(x => x.LicenseNumber).NotEmpty().MaximumLength(80);
        RuleFor(x => x.Phone).NotEmpty().MaximumLength(50);
    }
}

public sealed class CreateManifestRequestValidator : AbstractValidator<CreateManifestRequest>
{
    public CreateManifestRequestValidator()
    {
        RuleFor(x => x.OriginBranchId).NotEmpty();
        RuleFor(x => x.DestinationBranchId).NotEmpty();
        RuleFor(x => x.ManifestType).Must(t => t is "FORWARD" or "RETURN");
    }
}

public sealed class RecordTransitEventRequestValidator : AbstractValidator<RecordTransitEventRequest>
{
    public RecordTransitEventRequestValidator()
    {
        RuleFor(x => x.EventType).Must(t => t is "DEPARTED" or "HUB_ARRIVED" or "HUB_DEPARTED" or "DELAYED" or "EXCEPTION");
        RuleFor(x => x.LocationName).NotEmpty().MaximumLength(150);
    }
}
