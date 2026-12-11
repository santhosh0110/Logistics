using ShipFlow.Domain.Constants;
using ShipFlow.Domain.Entities.Shipments;
using ShipFlow.Domain.Enums;
using ShipFlow.Domain.Exceptions;

namespace ShipFlow.Domain.StateMachine;

public sealed record ShipmentTransitionContext(
    Shipment Shipment,
    ShipmentStatus TargetStatus,
    Guid ActorUserId,
    IReadOnlyCollection<string> ActorRoles,
    Guid? ActingBranchId,
    string LocationSummary,
    DateTime EventUtc,
    string? Remarks = null,
    string? FailureReasonCode = null,
    bool HasAssignedAgentMatch = true,
    bool HasSealedBagOrClosedManifest = true,
    bool PodRequirementsSatisfied = true,
    int MaxDeliveryAttempts = 3,
    bool IsManagerOverride = false,
    bool IsPublicVisible = true);

public sealed record ShipmentTransitionResult(
    ShipmentStatus PreviousStatus,
    ShipmentStatus NewStatus,
    ShipmentTracking TrackingEntry);

public interface IShipmentStateMachine
{
    ShipmentTransitionResult ApplyTransition(ShipmentTransitionContext context);
    bool IsTransitionAllowed(ShipmentStatus fromStatus, ShipmentStatus toStatus);
}

/// <summary>
/// Centralized 19-status Shipment State Machine enforcing WF-SSM-001, BR-SHIP-002, BR-TEN-005, and BR-DEC-006/007.
/// </summary>
public sealed class ShipmentStateMachine : IShipmentStateMachine
{
    private static readonly HashSet<ShipmentStatus> TerminalStatuses =
    [
        ShipmentStatus.DELIVERED,
        ShipmentStatus.RETURNED,
        ShipmentStatus.CANCELLED,
        ShipmentStatus.DAMAGED,
        ShipmentStatus.LOST
    ];

    private static readonly HashSet<ShipmentStatus> HoldEligibleStatuses =
    [
        ShipmentStatus.ORIGIN_RECEIVED,
        ShipmentStatus.SORTED,
        ShipmentStatus.IN_TRANSIT,
        ShipmentStatus.DESTINATION_RECEIVED
    ];

    private static readonly Dictionary<(ShipmentStatus From, ShipmentStatus To), TransitionRule> Rules = new()
    {
        [(ShipmentStatus.BOOKED, ShipmentStatus.PICKUP_ASSIGNED)] = new(
            [SystemRoleTemplates.CompanyOwner, SystemRoleTemplates.CompanyAdmin, SystemRoleTemplates.BranchManager, SystemRoleTemplates.OperationsManager],
            BranchConstraint.Origin),
        [(ShipmentStatus.BOOKED, ShipmentStatus.ORIGIN_RECEIVED)] = new(
            [SystemRoleTemplates.CompanyOwner, SystemRoleTemplates.CompanyAdmin, SystemRoleTemplates.BranchManager, SystemRoleTemplates.BookingStaff, SystemRoleTemplates.WarehouseStaff],
            BranchConstraint.Origin),
        [(ShipmentStatus.BOOKED, ShipmentStatus.CANCELLED)] = new(
            [SystemRoleTemplates.CompanyOwner, SystemRoleTemplates.CompanyAdmin, SystemRoleTemplates.BranchManager, SystemRoleTemplates.OperationsManager, SystemRoleTemplates.BookingStaff, SystemRoleTemplates.Customer],
            BranchConstraint.Origin,
            RequiresRemarks: true),

        [(ShipmentStatus.PICKUP_ASSIGNED, ShipmentStatus.PICKED_UP)] = new(
            [SystemRoleTemplates.PickupAgent, SystemRoleTemplates.BranchManager, SystemRoleTemplates.CompanyOwner, SystemRoleTemplates.CompanyAdmin],
            BranchConstraint.Origin,
            RequiresAssignedAgent: true),
        [(ShipmentStatus.PICKUP_ASSIGNED, ShipmentStatus.BOOKED)] = new(
            [SystemRoleTemplates.PickupAgent, SystemRoleTemplates.BranchManager, SystemRoleTemplates.OperationsManager, SystemRoleTemplates.CompanyOwner, SystemRoleTemplates.CompanyAdmin],
            BranchConstraint.Origin,
            RequiresRemarks: true),
        [(ShipmentStatus.PICKUP_ASSIGNED, ShipmentStatus.CANCELLED)] = new(
            [SystemRoleTemplates.CompanyOwner, SystemRoleTemplates.CompanyAdmin, SystemRoleTemplates.BranchManager, SystemRoleTemplates.OperationsManager, SystemRoleTemplates.BookingStaff, SystemRoleTemplates.Customer],
            BranchConstraint.Origin,
            RequiresRemarks: true),

        [(ShipmentStatus.PICKED_UP, ShipmentStatus.ORIGIN_RECEIVED)] = new(
            [SystemRoleTemplates.WarehouseStaff, SystemRoleTemplates.BranchManager, SystemRoleTemplates.CompanyOwner, SystemRoleTemplates.CompanyAdmin],
            BranchConstraint.Origin),
        [(ShipmentStatus.PICKED_UP, ShipmentStatus.CANCELLED)] = new(
            [SystemRoleTemplates.CompanyOwner, SystemRoleTemplates.CompanyAdmin, SystemRoleTemplates.BranchManager],
            BranchConstraint.Origin,
            RequiresRemarks: true),

        [(ShipmentStatus.ORIGIN_RECEIVED, ShipmentStatus.SORTED)] = new(
            [SystemRoleTemplates.WarehouseStaff, SystemRoleTemplates.BranchManager, SystemRoleTemplates.CompanyOwner, SystemRoleTemplates.CompanyAdmin],
            BranchConstraint.Origin),
        [(ShipmentStatus.ORIGIN_RECEIVED, ShipmentStatus.CANCELLED)] = new(
            [SystemRoleTemplates.CompanyOwner, SystemRoleTemplates.CompanyAdmin, SystemRoleTemplates.BranchManager],
            BranchConstraint.Origin,
            RequiresRemarks: true),

        [(ShipmentStatus.SORTED, ShipmentStatus.BAGGED)] = new(
            [SystemRoleTemplates.WarehouseStaff, SystemRoleTemplates.BranchManager, SystemRoleTemplates.CompanyOwner, SystemRoleTemplates.CompanyAdmin],
            BranchConstraint.OriginOrCurrent),
        [(ShipmentStatus.SORTED, ShipmentStatus.DISPATCHED)] = new(
            [SystemRoleTemplates.BranchManager, SystemRoleTemplates.OperationsManager, SystemRoleTemplates.WarehouseStaff, SystemRoleTemplates.CompanyOwner, SystemRoleTemplates.CompanyAdmin],
            BranchConstraint.OriginOrCurrent,
            RequiresDispatchReadiness: true),

        [(ShipmentStatus.BAGGED, ShipmentStatus.SORTED)] = new(
            [SystemRoleTemplates.WarehouseStaff, SystemRoleTemplates.BranchManager, SystemRoleTemplates.CompanyOwner, SystemRoleTemplates.CompanyAdmin],
            BranchConstraint.OriginOrCurrent),
        [(ShipmentStatus.BAGGED, ShipmentStatus.DISPATCHED)] = new(
            [SystemRoleTemplates.BranchManager, SystemRoleTemplates.OperationsManager, SystemRoleTemplates.WarehouseStaff, SystemRoleTemplates.CompanyOwner, SystemRoleTemplates.CompanyAdmin],
            BranchConstraint.OriginOrCurrent,
            RequiresDispatchReadiness: true),

        [(ShipmentStatus.DISPATCHED, ShipmentStatus.IN_TRANSIT)] = new(
            [SystemRoleTemplates.TransportDriver, SystemRoleTemplates.OperationsManager, SystemRoleTemplates.BranchManager, SystemRoleTemplates.CompanyOwner, SystemRoleTemplates.CompanyAdmin],
            BranchConstraint.Any),
        [(ShipmentStatus.IN_TRANSIT, ShipmentStatus.IN_TRANSIT)] = new(
            [SystemRoleTemplates.TransportDriver, SystemRoleTemplates.OperationsManager, SystemRoleTemplates.BranchManager, SystemRoleTemplates.CompanyOwner, SystemRoleTemplates.CompanyAdmin],
            BranchConstraint.Any),
        [(ShipmentStatus.IN_TRANSIT, ShipmentStatus.DESTINATION_RECEIVED)] = new(
            [SystemRoleTemplates.WarehouseStaff, SystemRoleTemplates.BranchManager, SystemRoleTemplates.CompanyOwner, SystemRoleTemplates.CompanyAdmin],
            BranchConstraint.Destination),
        [(ShipmentStatus.ORIGIN_RECEIVED, ShipmentStatus.CUSTOMS_CLEARANCE)] = new(
            [SystemRoleTemplates.WarehouseStaff, SystemRoleTemplates.BranchManager, SystemRoleTemplates.OperationsManager, SystemRoleTemplates.CompanyOwner, SystemRoleTemplates.CompanyAdmin],
            BranchConstraint.Any),
        [(ShipmentStatus.DISPATCHED, ShipmentStatus.CUSTOMS_CLEARANCE)] = new(
            [SystemRoleTemplates.TransportDriver, SystemRoleTemplates.WarehouseStaff, SystemRoleTemplates.BranchManager, SystemRoleTemplates.OperationsManager, SystemRoleTemplates.CompanyOwner, SystemRoleTemplates.CompanyAdmin],
            BranchConstraint.Any),
        [(ShipmentStatus.IN_TRANSIT, ShipmentStatus.CUSTOMS_CLEARANCE)] = new(
            [SystemRoleTemplates.TransportDriver, SystemRoleTemplates.WarehouseStaff, SystemRoleTemplates.BranchManager, SystemRoleTemplates.OperationsManager, SystemRoleTemplates.CompanyOwner, SystemRoleTemplates.CompanyAdmin],
            BranchConstraint.Any),
        [(ShipmentStatus.CUSTOMS_CLEARANCE, ShipmentStatus.CUSTOMS_HELD)] = new(
            [SystemRoleTemplates.BranchManager, SystemRoleTemplates.OperationsManager, SystemRoleTemplates.CustomerSupportStaff, SystemRoleTemplates.CompanyOwner, SystemRoleTemplates.CompanyAdmin],
            BranchConstraint.Any,
            RequiresRemarks: true),
        [(ShipmentStatus.CUSTOMS_HELD, ShipmentStatus.CUSTOMS_CLEARANCE)] = new(
            [SystemRoleTemplates.BranchManager, SystemRoleTemplates.OperationsManager, SystemRoleTemplates.CompanyOwner, SystemRoleTemplates.CompanyAdmin],
            BranchConstraint.Any,
            RequiresRemarks: true),
        [(ShipmentStatus.CUSTOMS_CLEARANCE, ShipmentStatus.IN_TRANSIT)] = new(
            [SystemRoleTemplates.TransportDriver, SystemRoleTemplates.BranchManager, SystemRoleTemplates.OperationsManager, SystemRoleTemplates.CompanyOwner, SystemRoleTemplates.CompanyAdmin],
            BranchConstraint.Any),
        [(ShipmentStatus.CUSTOMS_CLEARANCE, ShipmentStatus.DESTINATION_RECEIVED)] = new(
            [SystemRoleTemplates.WarehouseStaff, SystemRoleTemplates.BranchManager, SystemRoleTemplates.CompanyOwner, SystemRoleTemplates.CompanyAdmin],
            BranchConstraint.Destination),

        [(ShipmentStatus.DESTINATION_RECEIVED, ShipmentStatus.OUT_FOR_DELIVERY)] = new(
            [SystemRoleTemplates.BranchManager, SystemRoleTemplates.OperationsManager, SystemRoleTemplates.CompanyOwner, SystemRoleTemplates.CompanyAdmin],
            BranchConstraint.Destination),

        [(ShipmentStatus.OUT_FOR_DELIVERY, ShipmentStatus.DELIVERED)] = new(
            [SystemRoleTemplates.DeliveryAgent, SystemRoleTemplates.BranchManager, SystemRoleTemplates.CompanyOwner, SystemRoleTemplates.CompanyAdmin],
            BranchConstraint.Destination,
            RequiresAssignedAgent: true,
            RequiresPod: true),
        [(ShipmentStatus.OUT_FOR_DELIVERY, ShipmentStatus.DELIVERY_FAILED)] = new(
            [SystemRoleTemplates.DeliveryAgent, SystemRoleTemplates.BranchManager, SystemRoleTemplates.CompanyOwner, SystemRoleTemplates.CompanyAdmin],
            BranchConstraint.Destination,
            RequiresAssignedAgent: true,
            RequiresFailureCode: true),

        [(ShipmentStatus.DELIVERY_FAILED, ShipmentStatus.OUT_FOR_DELIVERY)] = new(
            [SystemRoleTemplates.BranchManager, SystemRoleTemplates.OperationsManager, SystemRoleTemplates.CompanyOwner, SystemRoleTemplates.CompanyAdmin],
            BranchConstraint.Destination),
        [(ShipmentStatus.DELIVERY_FAILED, ShipmentStatus.RETURN_INITIATED)] = new(
            [SystemRoleTemplates.BranchManager, SystemRoleTemplates.OperationsManager, SystemRoleTemplates.CompanyOwner, SystemRoleTemplates.CompanyAdmin],
            BranchConstraint.Destination,
            RequiresRemarks: true),

        [(ShipmentStatus.RETURN_INITIATED, ShipmentStatus.RETURN_IN_TRANSIT)] = new(
            [SystemRoleTemplates.BranchManager, SystemRoleTemplates.OperationsManager, SystemRoleTemplates.TransportDriver, SystemRoleTemplates.CompanyOwner, SystemRoleTemplates.CompanyAdmin],
            BranchConstraint.Destination),
        [(ShipmentStatus.RETURN_IN_TRANSIT, ShipmentStatus.RETURNED)] = new(
            [SystemRoleTemplates.WarehouseStaff, SystemRoleTemplates.BranchManager, SystemRoleTemplates.CompanyOwner, SystemRoleTemplates.CompanyAdmin],
            BranchConstraint.Origin)
    };

    public bool IsTransitionAllowed(ShipmentStatus fromStatus, ShipmentStatus toStatus)
    {
        if (TerminalStatuses.Contains(fromStatus))
        {
            return false;
        }

        if (toStatus is ShipmentStatus.DAMAGED or ShipmentStatus.LOST)
        {
            return true;
        }

        if (toStatus == ShipmentStatus.ON_HOLD && HoldEligibleStatuses.Contains(fromStatus))
        {
            return true;
        }

        if (fromStatus == ShipmentStatus.ON_HOLD &&
            toStatus is ShipmentStatus.ORIGIN_RECEIVED or ShipmentStatus.SORTED or ShipmentStatus.IN_TRANSIT or ShipmentStatus.DESTINATION_RECEIVED)
        {
            return true;
        }

        return Rules.ContainsKey((fromStatus, toStatus));
    }

    public ShipmentTransitionResult ApplyTransition(ShipmentTransitionContext context)
    {
        var shipment = context.Shipment;
        var fromStatus = shipment.CurrentStatus;
        var toStatus = context.TargetStatus;

        if (!IsTransitionAllowed(fromStatus, toStatus))
        {
            throw new InvalidStateTransitionException(
                $"Cannot transition shipment {shipment.AwbNumber} from {fromStatus} to {toStatus}.");
        }

        ValidateSpecialOrStandardRule(context, fromStatus, toStatus);

        if (toStatus == ShipmentStatus.ON_HOLD)
        {
            shipment.PreHoldStatus = fromStatus;
        }
        else if (fromStatus == ShipmentStatus.ON_HOLD)
        {
            if (shipment.PreHoldStatus.HasValue && toStatus != shipment.PreHoldStatus.Value)
            {
                throw new InvalidStateTransitionException(
                    $"Shipment {shipment.AwbNumber} on hold must resume at {shipment.PreHoldStatus.Value}, not {toStatus}.");
            }
            shipment.PreHoldStatus = null;
        }

        if (toStatus == ShipmentStatus.DELIVERY_FAILED)
        {
            shipment.DeliveryAttemptCount += 1;
        }

        if (toStatus == ShipmentStatus.DELIVERED)
        {
            shipment.DeliveredAtUtc = context.EventUtc;
        }

        if (toStatus == ShipmentStatus.CUSTOMS_CLEARANCE)
        {
            shipment.CustomsStatus = CustomsStatus.IN_CLEARANCE;
        }
        else if (toStatus == ShipmentStatus.CUSTOMS_HELD)
        {
            shipment.CustomsStatus = CustomsStatus.HELD;
        }
        else if (fromStatus == ShipmentStatus.CUSTOMS_CLEARANCE &&
                 toStatus is ShipmentStatus.IN_TRANSIT or ShipmentStatus.DESTINATION_RECEIVED)
        {
            shipment.CustomsStatus = CustomsStatus.CLEARED;
        }

        shipment.CurrentStatus = toStatus;
        if (context.ActingBranchId.HasValue)
        {
            shipment.CurrentBranchId = context.ActingBranchId;
        }

        if (!string.IsNullOrWhiteSpace(context.Remarks))
        {
            shipment.StatusReason = context.Remarks.Trim();
        }

        var tracking = new ShipmentTracking
        {
            CompanyId = shipment.CompanyId,
            ShipmentId = shipment.Id,
            Status = toStatus,
            BranchId = context.ActingBranchId,
            LocationSummary = context.LocationSummary,
            Remarks = context.Remarks?.Trim(),
            ActorUserId = context.ActorUserId,
            EventUtc = context.EventUtc,
            IsPublicVisible = context.IsPublicVisible
        };

        return new ShipmentTransitionResult(fromStatus, toStatus, tracking);
    }

    private static void ValidateSpecialOrStandardRule(
        ShipmentTransitionContext context,
        ShipmentStatus fromStatus,
        ShipmentStatus toStatus)
    {
        if (toStatus == ShipmentStatus.ON_HOLD)
        {
            RequireAnyRole(context.ActorRoles, [
                SystemRoleTemplates.BranchManager, SystemRoleTemplates.OperationsManager,
                SystemRoleTemplates.CustomerSupportStaff, SystemRoleTemplates.CompanyOwner, SystemRoleTemplates.CompanyAdmin
            ], toStatus);
            EnsureCustodialBranch(context);
            RequireRemarks(context.Remarks, "Hold reason is required.");
            return;
        }

        if (fromStatus == ShipmentStatus.ON_HOLD)
        {
            RequireAnyRole(context.ActorRoles, [
                SystemRoleTemplates.BranchManager, SystemRoleTemplates.OperationsManager,
                SystemRoleTemplates.CompanyOwner, SystemRoleTemplates.CompanyAdmin
            ], toStatus);
            EnsureCustodialBranch(context);
            RequireRemarks(context.Remarks, "Hold release resolution remarks are required.");
            return;
        }

        if (toStatus == ShipmentStatus.DAMAGED)
        {
            RequireAnyRole(context.ActorRoles, [
                SystemRoleTemplates.BranchManager, SystemRoleTemplates.OperationsManager,
                SystemRoleTemplates.WarehouseStaff, SystemRoleTemplates.CompanyOwner, SystemRoleTemplates.CompanyAdmin
            ], toStatus);
            EnsureCustodialBranch(context);
            RequireRemarks(context.Remarks, "Damage discrepancy description is required.");
            return;
        }

        if (toStatus == ShipmentStatus.LOST)
        {
            RequireAnyRole(context.ActorRoles, [
                SystemRoleTemplates.CompanyOwner, SystemRoleTemplates.CompanyAdmin,
                SystemRoleTemplates.BranchManager, SystemRoleTemplates.OperationsManager
            ], toStatus);
            RequireRemarks(context.Remarks, "Loss investigation remarks are required.");
            return;
        }

        var rule = Rules[(fromStatus, toStatus)];
        RequireAnyRole(context.ActorRoles, rule.AllowedRoles, toStatus);
        ValidateBranchConstraint(context, rule.BranchConstraint);

        if (rule.RequiresAssignedAgent && !context.HasAssignedAgentMatch && !context.IsManagerOverride)
        {
            throw new ForbiddenDomainException(
                "Only the assigned agent or an authorized manager override may perform this action.",
                "ASSIGNED_AGENT_REQUIRED");
        }

        if (rule.RequiresDispatchReadiness && !context.HasSealedBagOrClosedManifest)
        {
            throw new InvalidStateTransitionException("Shipment must belong to a closed manifest (and sealed bag if bagged) before dispatch.");
        }

        if (rule.RequiresPod && !context.PodRequirementsSatisfied)
        {
            throw new ValidationDomainException("All company-configured Proof of Delivery requirements must be satisfied before completion.");
        }

        if (rule.RequiresFailureCode && string.IsNullOrWhiteSpace(context.FailureReasonCode))
        {
            throw new ValidationDomainException("Structured FailureReasonCode is required for failed delivery.");
        }

        if (rule.RequiresRemarks)
        {
            RequireRemarks(context.Remarks, $"Remarks/reason are required when transitioning to {toStatus}.");
        }

        if (fromStatus == ShipmentStatus.DELIVERY_FAILED &&
            toStatus == ShipmentStatus.OUT_FOR_DELIVERY &&
            context.Shipment.DeliveryAttemptCount >= context.MaxDeliveryAttempts &&
            !context.IsManagerOverride)
        {
            throw new InvalidStateTransitionException(
                $"Maximum delivery attempts ({context.MaxDeliveryAttempts}) reached; manager override or RTO is required.");
        }
    }

    private static void RequireAnyRole(IReadOnlyCollection<string> actorRoles, string[] allowedRoles, ShipmentStatus target)
    {
        if (!actorRoles.Any(r => allowedRoles.Contains(r, StringComparer.OrdinalIgnoreCase)))
        {
            throw new ForbiddenDomainException(
                $"User role is not permitted to transition shipment to {target}.",
                "ROLE_TRANSITION_DENIED");
        }
    }

    private static void ValidateBranchConstraint(ShipmentTransitionContext context, BranchConstraint constraint)
    {
        if (constraint == BranchConstraint.Any)
        {
            return;
        }

        var shipment = context.Shipment;
        var actingBranch = context.ActingBranchId;

        if (constraint == BranchConstraint.Origin && actingBranch != shipment.OriginBranchId)
        {
            throw new BranchAuthorizationException(
                $"Operation requires origin branch '{shipment.OriginBranchId}'.");
        }

        if (constraint == BranchConstraint.Destination && actingBranch != shipment.DestinationBranchId)
        {
            throw new BranchAuthorizationException(
                $"Operation requires destination branch '{shipment.DestinationBranchId}'.");
        }

        if (constraint == BranchConstraint.OriginOrCurrent)
        {
            var expected = shipment.CurrentBranchId ?? shipment.OriginBranchId;
            if (actingBranch != expected)
            {
                throw new BranchAuthorizationException(
                    $"Operation requires custodial branch '{expected}'.");
            }
        }
    }

    private static void EnsureCustodialBranch(ShipmentTransitionContext context)
    {
        var expected = context.Shipment.CurrentBranchId ?? context.Shipment.OriginBranchId;
        if (context.ActingBranchId.HasValue && context.ActingBranchId.Value != expected)
        {
            throw new BranchAuthorizationException($"Operation requires custodial branch '{expected}'.");
        }
    }

    private static void RequireRemarks(string? remarks, string message)
    {
        if (string.IsNullOrWhiteSpace(remarks))
        {
            throw new ValidationDomainException(message);
        }
    }

    private enum BranchConstraint
    {
        Any,
        Origin,
        Destination,
        OriginOrCurrent
    }

    private sealed record TransitionRule(
        string[] AllowedRoles,
        BranchConstraint BranchConstraint,
        bool RequiresRemarks = false,
        bool RequiresAssignedAgent = false,
        bool RequiresDispatchReadiness = false,
        bool RequiresPod = false,
        bool RequiresFailureCode = false);
}
