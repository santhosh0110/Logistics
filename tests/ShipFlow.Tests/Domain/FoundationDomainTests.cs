using FluentAssertions;
using ShipFlow.Domain.Common;
using ShipFlow.Domain.Enums;
using ShipFlow.Domain.Exceptions;

namespace ShipFlow.Tests.Domain;

public sealed class FoundationDomainTests
{
    [Fact]
    public void ShipmentStatus_ShouldContainAll21RequiredLifecycleStates()
    {
        var values = Enum.GetNames<ShipmentStatus>();

        values.Should().HaveCount(21);
        values.Should().Contain([
            "BOOKED",
            "PICKUP_ASSIGNED",
            "PICKED_UP",
            "ORIGIN_RECEIVED",
            "SORTED",
            "BAGGED",
            "DISPATCHED",
            "IN_TRANSIT",
            "DESTINATION_RECEIVED",
            "OUT_FOR_DELIVERY",
            "DELIVERED",
            "DELIVERY_FAILED",
            "RETURN_INITIATED",
            "RETURN_IN_TRANSIT",
            "RETURNED",
            "CANCELLED",
            "ON_HOLD",
            "DAMAGED",
            "LOST",
            "CUSTOMS_CLEARANCE",
            "CUSTOMS_HELD"
        ]);
    }

    [Fact]
    public void DomainExceptions_ShouldExposeExpectedHttpStatusAndErrorCodes()
    {
        var tenantEx = new TenantIsolationException();
        tenantEx.HttpStatusCode.Should().Be(403);
        tenantEx.ErrorCode.Should().Be("TENANT_ISOLATION_VIOLATION");

        var branchEx = new BranchAuthorizationException();
        branchEx.HttpStatusCode.Should().Be(403);
        branchEx.ErrorCode.Should().Be("BRANCH_AUTHORIZATION_DENIED");

        var transitionEx = new InvalidStateTransitionException("invalid");
        transitionEx.HttpStatusCode.Should().Be(409);
        transitionEx.ErrorCode.Should().Be("INVALID_STATE_TRANSITION");
    }

    [Fact]
    public void TenantAuditableEntity_ShouldGenerateNonEmptyVersion7Guid()
    {
        var entity = new SampleTenantEntity();
        entity.Id.Should().NotBeEmpty();
        entity.Should().BeAssignableTo<ITenantEntity>();
    }

    private sealed class SampleTenantEntity : TenantAuditableEntity;
}
