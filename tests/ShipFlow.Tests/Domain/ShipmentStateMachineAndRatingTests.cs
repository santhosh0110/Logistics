using FluentAssertions;
using ShipFlow.Domain.Constants;
using ShipFlow.Domain.Entities.Rating;
using ShipFlow.Domain.Entities.Shipments;
using ShipFlow.Domain.Enums;
using ShipFlow.Domain.Exceptions;
using ShipFlow.Domain.Rating;
using ShipFlow.Domain.StateMachine;

namespace ShipFlow.Tests.Domain;

public sealed class ShipmentStateMachineAndRatingTests
{
    private readonly ShipmentStateMachine _stateMachine = new();

    [Fact]
    public void StateMachine_ShouldWalkFullForwardLifecycleAndFailedRtoFlow()
    {
        var originId = Guid.NewGuid();
        var destId = Guid.NewGuid();
        var actorId = Guid.NewGuid();
        var now = DateTime.UtcNow;

        var shipment = new Shipment
        {
            CompanyId = Guid.NewGuid(),
            AwbNumber = "SF2600000001",
            OriginBranchId = originId,
            DestinationBranchId = destId,
            CurrentBranchId = originId,
            CurrentStatus = ShipmentStatus.BOOKED
        };

        var manager = new[] { SystemRoleTemplates.BranchManager };
        var pickupAgent = new[] { SystemRoleTemplates.PickupAgent };
        var warehouse = new[] { SystemRoleTemplates.WarehouseStaff };
        var driver = new[] { SystemRoleTemplates.TransportDriver };
        var deliveryAgent = new[] { SystemRoleTemplates.DeliveryAgent };

        _stateMachine.ApplyTransition(new(shipment, ShipmentStatus.PICKUP_ASSIGNED, actorId, manager, originId, "Origin", now)).NewStatus
            .Should().Be(ShipmentStatus.PICKUP_ASSIGNED);
        _stateMachine.ApplyTransition(new(shipment, ShipmentStatus.PICKED_UP, actorId, pickupAgent, originId, "Origin", now)).NewStatus
            .Should().Be(ShipmentStatus.PICKED_UP);
        _stateMachine.ApplyTransition(new(shipment, ShipmentStatus.ORIGIN_RECEIVED, actorId, warehouse, originId, "Origin WH", now)).NewStatus
            .Should().Be(ShipmentStatus.ORIGIN_RECEIVED);
        _stateMachine.ApplyTransition(new(shipment, ShipmentStatus.SORTED, actorId, warehouse, originId, "Origin WH", now)).NewStatus
            .Should().Be(ShipmentStatus.SORTED);
        _stateMachine.ApplyTransition(new(shipment, ShipmentStatus.BAGGED, actorId, warehouse, originId, "Origin WH", now)).NewStatus
            .Should().Be(ShipmentStatus.BAGGED);
        _stateMachine.ApplyTransition(new(shipment, ShipmentStatus.DISPATCHED, actorId, manager, originId, "Origin Dock", now, HasSealedBagOrClosedManifest: true)).NewStatus
            .Should().Be(ShipmentStatus.DISPATCHED);
        _stateMachine.ApplyTransition(new(shipment, ShipmentStatus.IN_TRANSIT, actorId, driver, null, "Highway Hub", now)).NewStatus
            .Should().Be(ShipmentStatus.IN_TRANSIT);
        _stateMachine.ApplyTransition(new(shipment, ShipmentStatus.DESTINATION_RECEIVED, actorId, warehouse, destId, "Dest WH", now)).NewStatus
            .Should().Be(ShipmentStatus.DESTINATION_RECEIVED);
        _stateMachine.ApplyTransition(new(shipment, ShipmentStatus.OUT_FOR_DELIVERY, actorId, manager, destId, "Dest Branch", now)).NewStatus
            .Should().Be(ShipmentStatus.OUT_FOR_DELIVERY);
        _stateMachine.ApplyTransition(new(shipment, ShipmentStatus.DELIVERY_FAILED, actorId, deliveryAgent, destId, "Customer Door", now, FailureReasonCode: "DOOR_LOCKED")).NewStatus
            .Should().Be(ShipmentStatus.DELIVERY_FAILED);
        shipment.DeliveryAttemptCount.Should().Be(1);

        _stateMachine.ApplyTransition(new(shipment, ShipmentStatus.RETURN_INITIATED, actorId, manager, destId, "Dest Branch", now, Remarks: "Customer refused")).NewStatus
            .Should().Be(ShipmentStatus.RETURN_INITIATED);
        _stateMachine.ApplyTransition(new(shipment, ShipmentStatus.RETURN_IN_TRANSIT, actorId, driver, destId, "Return Linehaul", now)).NewStatus
            .Should().Be(ShipmentStatus.RETURN_IN_TRANSIT);
        _stateMachine.ApplyTransition(new(shipment, ShipmentStatus.RETURNED, actorId, warehouse, originId, "Origin WH", now)).NewStatus
            .Should().Be(ShipmentStatus.RETURNED);
    }

    [Fact]
    public void StateMachine_ShouldRejectInvalidTransitionsCrossBranchAndUnauthorizedCancellations()
    {
        var originId = Guid.NewGuid();
        var destId = Guid.NewGuid();
        var actorId = Guid.NewGuid();
        var now = DateTime.UtcNow;

        var shipment = new Shipment
        {
            CompanyId = Guid.NewGuid(),
            AwbNumber = "SF2600000002",
            OriginBranchId = originId,
            DestinationBranchId = destId,
            CurrentBranchId = originId,
            CurrentStatus = ShipmentStatus.BOOKED
        };

        // Direct jump BOOKED -> DELIVERED rejected
        Action invalidJump = () => _stateMachine.ApplyTransition(new(
            shipment, ShipmentStatus.DELIVERED, actorId, [SystemRoleTemplates.CompanyOwner], destId, "Dest", now));
        invalidJump.Should().Throw<InvalidStateTransitionException>();

        // Customer cannot cancel after PICKUP_ASSIGNED / ORIGIN_RECEIVED (BR-DEC-006)
        shipment.CurrentStatus = ShipmentStatus.ORIGIN_RECEIVED;
        Action customerLateCancel = () => _stateMachine.ApplyTransition(new(
            shipment, ShipmentStatus.CANCELLED, actorId, [SystemRoleTemplates.Customer], originId, "Origin", now, Remarks: "Changed mind"));
        customerLateCancel.Should().Throw<ForbiddenDomainException>();

        // Origin staff cannot perform destination receiving (BR-TEN-005)
        shipment.CurrentStatus = ShipmentStatus.IN_TRANSIT;
        Action originReceivingDest = () => _stateMachine.ApplyTransition(new(
            shipment, ShipmentStatus.DESTINATION_RECEIVED, actorId, [SystemRoleTemplates.WarehouseStaff], originId, "Origin", now));
        originReceivingDest.Should().Throw<BranchAuthorizationException>();
    }

    [Fact]
    public void WeightRateCalculator_ShouldUseMaxChargeableWeightAndApplyCodAndTaxDecimals()
    {
        var rateCard = new RateCard
        {
            OriginZone = "NORTH",
            DestinationZone = "SOUTH",
            FuelSurchargePercent = 10m,
            HandlingFee = 5m,
            CodFeePercent = 2m,
            MinCodFee = 3m,
            Slabs =
            [
                new RateSlab { MinWeightKg = 0m, MaxWeightKg = 5m, BaseCharge = 20m, PerAdditionalKgCharge = 0m },
                new RateSlab { MinWeightKg = 5.001m, MaxWeightKg = 50m, BaseCharge = 25m, PerAdditionalKgCharge = 4m }
            ]
        };

        // Actual = 3 kg, Volumetric = (50 * 40 * 30) / 5000 = 12.000 kg -> Chargeable = 12.000 kg
        var result = WeightRateCalculator.Calculate(
            [new PackageWeightInput(1, 3m, 50m, 40m, 30m)],
            companyVolumetricDivisor: 5000m,
            serviceDivisorOverride: null,
            rateCard: rateCard,
            taxRatePercent: 18m,
            paymentMode: PaymentMode.COD,
            codAmount: 200m);

        result.TotalActualWeightKg.Should().Be(3.000m);
        result.TotalVolumetricWeightKg.Should().Be(12.000m);
        result.ChargeableWeightKg.Should().Be(12.000m);
        result.BaseCharge.Should().Be(25.00m);
        // Extra = 12.000 - 5.001 = 6.999 * 4 = 27.996 -> 28.00
        result.WeightCharge.Should().Be(28.00m);
        // Fuel = (25 + 28) * 10% = 5.30
        result.FuelSurcharge.Should().Be(5.30m);
        // COD = 200 * 2% = 4.00 (> Min 3.00)
        result.CodFee.Should().Be(4.00m);
        // Subtotal = 25 + 28 + 5.30 + 5 + 4 = 67.30
        result.Subtotal.Should().Be(67.30m);
        // Tax = 67.30 * 18% = 12.114 -> 12.11
        result.TaxAmount.Should().Be(12.11m);
        result.GrandTotal.Should().Be(79.41m);
    }
}
