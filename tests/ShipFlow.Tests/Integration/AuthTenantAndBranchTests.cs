using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using FluentAssertions;
using ShipFlow.Application.Organization;
using ShipFlow.Application.Security;

namespace ShipFlow.Tests.Integration;

public sealed class AuthTenantAndBranchTests : IClassFixture<ShipFlowWebApplicationFactory>
{
    private readonly ShipFlowWebApplicationFactory _factory;

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true
    };

    public AuthTenantAndBranchTests(ShipFlowWebApplicationFactory factory)
    {
        _factory = factory;
    }

    [Fact]
    public async Task Onboarding_PortalIsolation_And_RefreshTokenReuseRevocation_ShouldWorkEndToEnd()
    {
        var client = _factory.CreateClient();
        var ownerEmail = $"owner-{Guid.NewGuid():N}@alpha.example";
        var prefix = $"A{Random.Shared.Next(100, 999)}";

        var registerRes = await client.PostAsJsonAsync("/api/v1/auth/register-company", new RegisterCompanyRequest(
            "Alpha Logistics Pvt Ltd",
            "Alpha Express",
            prefix,
            ownerEmail,
            "+15550100",
            "US",
            "USD",
            "TAX-123",
            "STARTER",
            "MONTHLY",
            "Alpha Owner",
            "Owner#2026!",
            "Alpha HQ",
            "HQ01",
            "Austin",
            "TX",
            "78701"));

        registerRes.StatusCode.Should().Be(HttpStatusCode.Created);
        var regJson = await registerRes.Content.ReadFromJsonAsync<JsonElement>();
        var companyId = regJson.GetProperty("companyId").GetGuid();

        // Pending owner cannot log in yet
        var pendingLogin = await client.PostAsJsonAsync("/api/v1/auth/login",
            new LoginRequest(ownerEmail, "Owner#2026!", "Admin"));
        pendingLogin.StatusCode.Should().Be(HttpStatusCode.Forbidden);

        // Super Admin logs in and approves company
        var superToken = await LoginAsync(
            client,
            ShipFlowWebApplicationFactory.SuperAdminEmail,
            ShipFlowWebApplicationFactory.SuperAdminPassword,
            "SuperAdmin");

        var superClient = CreateAuthorizedClient(superToken.AccessToken);
        (await superClient.PostAsync($"/api/v1/platform/companies/{companyId}/approve", null))
            .StatusCode.Should().Be(HttpStatusCode.NoContent);

        // Super Admin cannot access tenant operational endpoints (BR-DEC-012)
        (await superClient.GetAsync("/api/v1/branches")).StatusCode.Should().Be(HttpStatusCode.Forbidden);

        // Approved Owner logs into Admin portal
        var ownerSession1 = await LoginAsync(client, ownerEmail, "Owner#2026!", "Admin");
        ownerSession1.User.CompanyId.Should().Be(companyId);
        ownerSession1.User.Permissions.Should().Contain("branch.manage");

        // Owner cannot log into SuperAdmin portal
        var wrongPortal = await client.PostAsJsonAsync("/api/v1/auth/login",
            new LoginRequest(ownerEmail, "Owner#2026!", "SuperAdmin"));
        wrongPortal.StatusCode.Should().Be(HttpStatusCode.Forbidden);

        // Refresh token rotation
        var refreshRes = await client.PostAsJsonAsync("/api/v1/auth/refresh",
            new RefreshTokenRequest(ownerSession1.RefreshToken));
        refreshRes.StatusCode.Should().Be(HttpStatusCode.OK);
        var ownerSession2 = (await refreshRes.Content.ReadFromJsonAsync<AuthTokenResponse>(JsonOptions))!;
        ownerSession2.RefreshToken.Should().NotBe(ownerSession1.RefreshToken);

        // Reuse attack with old refresh token revokes the entire token family
        var reuseAttempt = await client.PostAsJsonAsync("/api/v1/auth/refresh",
            new RefreshTokenRequest(ownerSession1.RefreshToken));
        reuseAttempt.StatusCode.Should().Be(HttpStatusCode.Unauthorized);

        var revokedNewTokenAttempt = await client.PostAsJsonAsync("/api/v1/auth/refresh",
            new RefreshTokenRequest(ownerSession2.RefreshToken));
        revokedNewTokenAttempt.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task CrossTenantIsolation_And_BranchAuthorization_ShouldBeEnforced()
    {
        var anonClient = _factory.CreateClient();
        var superToken = await LoginAsync(
            anonClient,
            ShipFlowWebApplicationFactory.SuperAdminEmail,
            ShipFlowWebApplicationFactory.SuperAdminPassword,
            "SuperAdmin");
        var superClient = CreateAuthorizedClient(superToken.AccessToken);

        var companyA = await RegisterAndApproveCompanyAsync(anonClient, superClient, "TA");
        var companyB = await RegisterAndApproveCompanyAsync(anonClient, superClient, "TB");

        var clientA = CreateAuthorizedClient(companyA.Session.AccessToken);
        var clientB = CreateAuthorizedClient(companyB.Session.AccessToken);

        // Company A branches (1 initial + 1 created = 2, max for STARTER)
        var branchesA = (await clientA.GetFromJsonAsync<List<BranchDto>>("/api/v1/branches", JsonOptions))!;
        branchesA.Should().HaveCount(1);
        var branchA1 = branchesA[0];

        var createBranch2Res = await clientA.PostAsJsonAsync("/api/v1/branches", new CreateBranchRequest(
            "DEST01",
            "Destination Hub",
            "DESTINATION",
            "100 Harbor Rd",
            "Dallas",
            "TX",
            "75201",
            "SOUTH",
            "America/Chicago"));
        createBranch2Res.StatusCode.Should().Be(HttpStatusCode.Created);
        var branchA2 = (await createBranch2Res.Content.ReadFromJsonAsync<BranchDto>(JsonOptions))!;

        // Quota exceeded on 3rd branch for STARTER plan (MaxBranches = 2)
        var quotaRes = await clientA.PostAsJsonAsync("/api/v1/branches", new CreateBranchRequest(
            "HUB03", "Extra Hub", "HUB", "200 Oak", "Houston", "TX", "77001", "SOUTH", "UTC"));
        quotaRes.StatusCode.Should().Be(HttpStatusCode.Forbidden);

        // TEST-TEN-001: Company B cannot read or mutate Company A's branch
        (await clientB.GetAsync($"/api/v1/branches/{branchA1.Id}")).StatusCode.Should().Be(HttpStatusCode.NotFound);
        var crossTenantWh = await clientB.PostAsJsonAsync($"/api/v1/branches/{branchA1.Id}/warehouses",
            new CreateWarehouseRequest("WH-ROGUE", "Rogue Warehouse"));
        crossTenantWh.StatusCode.Should().Be(HttpStatusCode.NotFound);

        // TEST-BRN-001: Staff assigned only to Branch A1 cannot operate on Branch A2
        var staffEmail = $"bm-{Guid.NewGuid():N}@alpha.example";
        var createStaffRes = await clientA.PostAsJsonAsync("/api/v1/users", new CreateUserRequest(
            staffEmail,
            "Branch One Manager",
            "+15550199",
            "Manager#2026!",
            HasAllBranchAccess: false,
            BranchIds: [branchA1.Id],
            RoleNames: ["Branch Manager"]));
        createStaffRes.StatusCode.Should().Be(HttpStatusCode.Created);

        var staffSession = await LoginAsync(anonClient, staffEmail, "Manager#2026!", "Admin");
        var staffClient = CreateAuthorizedClient(staffSession.AccessToken);

        var allowedWh = await staffClient.PostAsJsonAsync($"/api/v1/branches/{branchA1.Id}/warehouses",
            new CreateWarehouseRequest("WH-B1-A", "Branch 1 Dock"));
        allowedWh.StatusCode.Should().Be(HttpStatusCode.Created);

        var deniedWh = await staffClient.PostAsJsonAsync($"/api/v1/branches/{branchA2.Id}/warehouses",
            new CreateWarehouseRequest("WH-B2-A", "Unauthorized Dock"));
        deniedWh.StatusCode.Should().Be(HttpStatusCode.Forbidden);

        // Suspension blocks operational writes, reactivation restores access
        (await superClient.PostAsJsonAsync($"/api/v1/platform/companies/{companyA.CompanyId}/suspend",
            new { reason = "Overdue invoice" })).StatusCode.Should().Be(HttpStatusCode.NoContent);

        var suspendedWrite = await staffClient.PostAsJsonAsync($"/api/v1/branches/{branchA1.Id}/warehouses",
            new CreateWarehouseRequest("WH-SUSP", "Should Fail"));
        suspendedWrite.StatusCode.Should().Be(HttpStatusCode.Forbidden);

        (await superClient.PostAsync($"/api/v1/platform/companies/{companyA.CompanyId}/reactivate", null))
            .StatusCode.Should().Be(HttpStatusCode.NoContent);

        var reactivatedWrite = await staffClient.PostAsJsonAsync($"/api/v1/branches/{branchA1.Id}/warehouses",
            new CreateWarehouseRequest("WH-B1-B", "Restored Dock"));
        reactivatedWrite.StatusCode.Should().Be(HttpStatusCode.Created);

        // Customer self-registration & portal isolation
        var custEmail = $"cust-{Guid.NewGuid():N}@shipper.example";
        var custRegRes = await anonClient.PostAsJsonAsync("/api/v1/auth/register-customer", new RegisterCustomerRequest(
            companyA.Session.User.CompanyCode!,
            "Retail Shipper",
            custEmail,
            "+15550222",
            "Customer#2026!"));
        custRegRes.StatusCode.Should().Be(HttpStatusCode.Created);

        var custWrongPortal = await anonClient.PostAsJsonAsync("/api/v1/auth/login",
            new LoginRequest(custEmail, "Customer#2026!", "Admin"));
        custWrongPortal.StatusCode.Should().Be(HttpStatusCode.Forbidden);
    }

    private async Task<(Guid CompanyId, AuthTokenResponse Session)> RegisterAndApproveCompanyAsync(
        HttpClient anonClient,
        HttpClient superClient,
        string prefixBase)
    {
        var email = $"owner-{Guid.NewGuid():N}@{prefixBase.ToLowerInvariant()}.example";
        var prefix = $"{prefixBase}{Random.Shared.Next(10, 99)}";

        var regRes = await anonClient.PostAsJsonAsync("/api/v1/auth/register-company", new RegisterCompanyRequest(
            $"{prefix} Freight Corp",
            $"{prefix} Freight",
            prefix,
            email,
            "+15550001",
            "US",
            "USD",
            null,
            "STARTER",
            "MONTHLY",
            $"{prefix} Owner",
            "Owner#2026!",
            $"{prefix} HQ",
            "HQ01",
            "Austin",
            "TX",
            "78701"));
        regRes.EnsureSuccessStatusCode();
        var regJson = await regRes.Content.ReadFromJsonAsync<JsonElement>();
        var companyId = regJson.GetProperty("companyId").GetGuid();

        (await superClient.PostAsync($"/api/v1/platform/companies/{companyId}/approve", null))
            .EnsureSuccessStatusCode();

        var session = await LoginAsync(anonClient, email, "Owner#2026!", "Admin");
        return (companyId, session);
    }

    private async Task<AuthTokenResponse> LoginAsync(HttpClient client, string email, string password, string scope)
    {
        var res = await client.PostAsJsonAsync("/api/v1/auth/login", new LoginRequest(email, password, scope));
        res.StatusCode.Should().Be(HttpStatusCode.OK);
        return (await res.Content.ReadFromJsonAsync<AuthTokenResponse>(JsonOptions))!;
    }

    private HttpClient CreateAuthorizedClient(string jwt)
    {
        var client = _factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", jwt);
        return client;
    }
}
